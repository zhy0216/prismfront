using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed record ReplayFrame(JsonObject View, JsonObject Legal, JsonArray Events, string? Caption = null);

/// <summary>One perspective on a recording. Events describe the transition into that frame.</summary>
public sealed record Recording(string Name, string Scenario, List<ReplayFrame> Frames)
{
    private const string Archive = "res://replays/golden";
    internal (string Preset, int Seed)? Opening { get; init; }
    internal bool IsSkillPreview { get; init; }

    // Lessons play two rounds of a real preset. The perspective, combat
    // events and forecasts stay in sync with the rules without stored snapshots.
    public static Recording Breakthrough(int seat) => Lesson("breakthrough", seat);
    public static Recording Signature(int seat) => Lesson("signature", seat);
    public static Recording Shadowfire(int seat) => Lesson("shadowfire", seat);
    public static Recording Alliance(int seat) => Lesson("alliance", seat);

    // The gallery needs a wounded ally, an opposing line, a bud and open
    // lanes so every hero has a legal cast. This board never enters a session.
    internal static GameMatch SkillBoard(string hero)
    {
        var deck = GameMatch.BuildDeck(hero, hero == "PF1_HERO_STAR" ? "PF1_HERO_GREEN" : "PF1_HERO_STAR",
            hero == "PF1_HERO_RED" ? "PF1_HERO_GREEN" : "PF1_HERO_RED");
        var game = new GameMatch(deck: deck, opponentDeck: GameMatch.BuildDeck(
            "PF1_HERO_GREEN", "PF1_HERO_STAR", "PF1_HERO_FALCON"));
        for (int side = 0; side < 2; side++)
        {
            var order = game.Zones[$"p{side}:fountain"];
            var result = game.Submit(side, new()
            {
                ["t"] = "deploy", ["picks"] = new JsonArray(
                    new JsonObject { ["hero"] = order[0], ["slot"] = 4 },
                    new JsonObject { ["hero"] = order[1], ["slot"] = side == 0 ? 8 : 7 })
            });
            if (!result.Ok) throw new InvalidDataException($"{hero} · {result.Reason}");
        }
        Entity Place(string card, int side, int lane)
        {
            var unit = game.Create(side, card, "hand");
            if (!game.Move(unit.Id, "board", lane)) throw new InvalidDataException($"{hero} · {card}");
            game.Effects.RefreshStats();
            game.Effects.Play(unit.Id);
            return unit;
        }
        Place("PF1_G02", 0, 3).Damage = 1;
        Place("PF1_G51", 1, 2);
        Place("PF1_G02", 1, 3);
        // Have a wolf to rally, or a mobile attacker able to hurt its target.
        Place(hero switch
        {
            "PF1_HERO_MOON" => "PF1_WOLF",
            "PF1_HERO_PANTHER" => "PF1_G02",
            _ => "PF1_BUD"
        }, 0, 0);
        game.EventLog.Clear();
        return game;
    }

    internal static Recording PreviewSkill(string hero, string title, int seat)
    {
        var game = SkillBoard(hero);
        int caster = game.Slots[0][4]!.Value;
        var partner = game.Entities[game.Slots[0][8]!.Value];
        switch (hero)
        {
            case "PF1_HERO_TEMPEST": game.Entities[caster].Charges = 3; break;
            case "PF1_HERO_CLOCK": partner.SkillCooldown = 2; break;
            case "PF1_HERO_STAR": game.Players[0].Crystals = 3; break;
            case "PF1_HERO_SPRING": partner.Damage = 3; break;
            case "PF1_HERO_HERBALIST": game.Entities[game.Slots[0][3]!.Value].Damage = 2; break;
        }
        var before = new ReplayFrame(game.View(seat), game.Legal(seat), []);
        var legal = seat == 0 ? before.Legal : game.Legal(0);
        var choices = legal["actions"]!.AsArray().Where(a => (string?)a!["t"] == "use_skill")
            .Select(a => a!["intent"]!.AsObject()).Where(a => (int?)a["hero"] == caster);
        // Pick the target that shows the whole effect, such as a swap
        // followed by a duel or a lightning chain ending at the first gap.
        var action = hero switch
        {
            "PF1_HERO_RIDER" or "PF1_HERO_HERBALIST" or "PF1_HERO_HERON" or "PF1_HERO_BRIAR" or "PF1_HERO_SHELL"
                => choices.First(a => (int?)a["chosen"] == game.Slots[0][3]),
            "PF1_HERO_SPRING" => choices.First(a => (int?)a["chosen"] == partner.Id),
            "PF1_HERO_PANTHER" => choices.First(a => (int?)a["chosen"]?["second"] == game.Slots[1][7]),
            "PF1_HERO_BLUE" => choices.First(a => (int?)a["chosen"]?["slot"] == 7),
            "PF1_HERO_TEMPEST" => choices.First(a => (int?)a["chosen"]?["target"] == game.Slots[1][4] &&
                (int?)a["chosen"]?["direction"] == -1),
            _ => choices.First()
        };
        var cast = game.Submit(0, action);
        if (!cast.Ok) throw new InvalidDataException($"{hero} · {cast.Reason}");
        var after = new ReplayFrame(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, cast.Events));
        return new(hero, title, [before, after]) { IsSkillPreview = true };
    }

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
