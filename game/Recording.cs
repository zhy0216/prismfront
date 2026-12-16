using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed record ReplayFrame(JsonObject View, JsonObject Legal, JsonArray Events, string? Caption = null);

/// <summary>One perspective on a recording. Events describe the transition into that frame.</summary>
public sealed record Recording(string Name, string Scenario, List<ReplayFrame> Frames)
{
    private const string Archive = "res://replays/golden";
    internal (string Preset, int Seed)? Opening { get; init; }

    // Lessons play two rounds of a real preset. The perspective, combat
    // events and forecasts stay in sync with the rules without stored snapshots.
    public static Recording Breakthrough(int seat) => Lesson("breakthrough", seat);
    public static Recording Signature(int seat) => Lesson("signature", seat);
    public static Recording Shadowfire(int seat) => Lesson("shadowfire", seat);
    public static Recording Alliance(int seat) => Lesson("alliance", seat);

    private static Recording Lesson(string name, int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        var lesson = JsonNode.Parse(Godot.FileAccess.GetFileAsString($"res://data/{name}-demo.json"))!;
        string title = (string)lesson["title"]!;
        string preset = (string)lesson["preset"]!;
        int seed = (int)lesson["seed"]!;
        var game = new GameMatch(preset, seed);
        var frames = new List<ReplayFrame>();
        foreach (var step in lesson["steps"]!.AsArray().OfType<JsonObject>())
        {
            var result = game.Submit((int)step["player"]!, step);
            if (!result.Ok) throw new InvalidDataException($"{title} 第 {game.Seq + 1} 步 · {result.Reason}");
            frames.Add(new(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, result.Events), (string)step["caption"]!));
        }
        return new(name, title, frames) { Opening = (preset, seed) };
    }

    public static Recording FromMatch(JsonObject record, int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        var frames = new List<ReplayFrame>();
        var game = Replay(record, (state, _, events) =>
            frames.Add(new(state.View(seat), state.Legal(seat), state.ProjectEvents(seat, events))));
        return new($"match-{record["seed"]}", $"本地战报 · {game.Round} 回合", frames);
    }

    // The CLI can verify a match without materializing the snapshots required by the renderer.
    internal static GameMatch Replay(JsonObject record, Action<GameMatch, JsonObject?, JsonArray>? onStep = null)
    {
        if ((string?)record["bundleId"] != GameMatch.BundleId)
            throw new InvalidDataException("战报与当前卡牌版本不一致");
        if ((int?)record["rulesVersion"] != GameMatch.RulesVersion)
            throw new InvalidDataException("战报与当前对局规则版本不一致");
        int seed = (int)record["seed"]!;
        var opponent = record.TryGetPropertyValue("opponentDeck", out var other) ? CardValidator.ReadDeck(other) : null;
        var deck = record.TryGetPropertyValue("deck", out var cards) ? CardValidator.ReadDeck(cards) : null;
        string preset = (string?)record["preset"] ?? "";
        if (deck == null && !GameMatch.Presets.TryGetProperty(preset, out _))
            throw new InvalidDataException($"战报包含未知预构筑 {preset}");
        var game = new GameMatch(preset, seed, deck: deck, opponentDeck: opponent,
            towerSkill: CardValidator.ReadTowerSkill(record["towerSkill"]),
            opponentTowerSkill: CardValidator.ReadTowerSkill(record["opponentTowerSkill"]));
        onStep?.Invoke(game, null, []);
        foreach (var step in record["intents"]!.AsArray())
        {
            var intent = step!.AsObject();
            var result = game.Submit((int)intent["player"]!, intent);
            if (!result.Ok) throw new InvalidDataException($"seq={game.Seq} {result.Reason}");
            onStep?.Invoke(game, intent, result.Events);
        }
        if (game.Winner == null || !JsonNode.DeepEquals(JsonSerializer.SerializeToNode(game.Winner), record["winner"])
            || game.Seq != (int)record["seq"]! || game.Round != (int)record["round"]!)
            throw new InvalidDataException("重放结果和战报不一致");
        return game;
    }

    public static List<Recording> Load(int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        var recordings = new List<Recording>();
        foreach (var file in Godot.DirAccess.GetFilesAt(Archive).Order(StringComparer.Ordinal))
        {
            if (!file.EndsWith(".json", StringComparison.Ordinal)) continue;
            var text = Godot.FileAccess.GetFileAsString($"{Archive}/{file}");
            recordings.Add(FromArchive(JsonNode.Parse(text)!.AsObject(), seat));
        }
        return recordings;
    }

    // Golden scenarios used synthetic units and predate PF1. Their recorded projections are authoritative.
    private static Recording FromArchive(JsonObject source, int seat)
    {
        string name = (string)source["name"]!;
        var messages = source["messagesPerSeat"]!;
        var other = messages[1 - seat]!.AsArray().OfType<JsonObject>()
            .Where(m => (string?)m["t"] == "snapshot")
            .ToDictionary(m => (int)m["seq"]!, m => (int)m["legal"]!["deploy"]!["required"]! == 0);
        var frames = new List<ReplayFrame>();
        var events = new JsonArray();
        foreach (var message in messages[seat]!.AsArray().OfType<JsonObject>())
        {
            int seq = (int)message["seq"]!;
            switch ((string?)message["t"])
            {
                case "events":
                    if (seq != frames.Count) throw new InvalidDataException($"{name}: event order at {seq}");
                    events = message["events"]!.DeepClone().AsArray();
                    break;
                case "snapshot":
                    if (seq != frames.Count) throw new InvalidDataException($"{name}: snapshot order at {seq}");
                    var legal = message["legal"]!.DeepClone().AsObject();
                    var view = message["view"]!.DeepClone().AsObject();
                    var deployed = new JsonArray(false, false);
                    deployed[seat] = (int)legal["deploy"]!["required"]! == 0;
                    deployed[1 - seat] = other[seq];
                    view["deployed"] = deployed;
                    foreach (var (_, entity) in view["entities"]!.AsObject())
                    {
                        if (entity?["flags"] == null) continue;
                        int mask = (int)entity["flags"]!;
                        var flags = new JsonObject();
                        if ((mask & 1) != 0) flags["divine_shield"] = true;
                        if ((mask & 2) != 0) flags["stunned"] = true;
                        if ((mask & 4) != 0) flags["silenced"] = true;
                        entity["flags"] = flags;
                    }
                    frames.Add(new(view, legal, events));
                    events = [];
                    break;
                case "rejected":
                    // No state change or new snapshot for a rejected intent.
                    frames[seq].Events.Add(new JsonObject { ["name"] = "rejected", ["code"] = (string?)message["code"] });
                    break;
            }
        }
        if (frames.Count == 0 || events.Count != 0) throw new InvalidDataException($"{name}: incomplete recording");
        return new(name, (string)source["scenario"]!, frames);
    }
}
