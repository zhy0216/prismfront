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
    internal int? PositionCard { get; init; }

    // Lessons use a real preset. The perspective, combat
    // events and forecasts stay in sync with the rules without stored snapshots.
    public static Recording Breakthrough(int seat) => Lesson("breakthrough", seat);
    public static Recording Alliance(int seat) => Lesson("alliance", seat);

    // The deployment and the opponent's first response are part of the question.
    // Keep them independent of the live bot. The chosen lane is resolved by the match.
    internal static Recording Positioning(int? lane = null)
    {
        var game = new GameMatch("concentrated", 1643154, "gale");
        JsonArray Submit(int side, JsonObject move)
        {
            var result = game.Submit(side, move);
            if (!result.Ok) throw new InvalidDataException($"疾袭站位练习 · {result.Reason}");
            return game.ProjectEvents(0, result.Events);
        }
        int Card(int side, string card)
        {
            int id = game.Zones[$"p{side}:hand"].FirstOrDefault(i => game.Entities[i].CardId == card);
            return id > 0 ? id : throw new InvalidDataException($"疾袭站位练习 · 缺少 {card}");
        }
        for (int side = 0; side < 2; side++)
        {
            var order = game.Legal(side)["deploy"]!["heroes"]!;
            Submit(side, new()
            {
                ["t"] = "deploy", ["picks"] = new JsonArray(
                    new JsonObject { ["hero"] = (int)order[0]!, ["slot"] = side == 0 ? 3 : 6 },
                    new JsonObject { ["hero"] = (int)order[1]!, ["slot"] = 0 })
            });
        }
        Submit(0, new() { ["t"] = "pass" });
        Submit(1, new() { ["t"] = "play_card", ["card"] = Card(1, "PF1_G17"), ["slot"] = 0 });
        int rider = Card(0, "PF1_R26");
        var lesson = new Recording("positioning", "疾袭站位练习", []) { PositionCard = rider };
        lesson.Frames.Add(new(game.View(0), game.Legal(0), [], "点击己方空格试放赤鬃烈驹。击杀一只幼狼，让烈驹满血存活。"));
        if (lane == null) return lesson;

        var play = Submit(0, new() { ["t"] = "play_card", ["card"] = rider, ["slot"] = lane.Value });
        lesson.Frames.Add(new(game.View(0), game.Legal(0), play, "绿援让烈驹获得 +1/+1。接下来双方让过，进入战斗。"));
        Submit(0, new() { ["t"] = "pass" });
        var combat = Submit(1, new() { ["t"] = "pass" });
        var horse = game.Entities[rider];
        int wolves = game.Zones["p1:board"].Count(id => game.Entities[id].CardId == "PF1_WOLF");
        int restored = combat.Where(e => (string?)e!["name"] == "healed" && (int?)e["target"] == rider)
            .Sum(e => (int)e!["amount"]!);
        string result = horse.Slot == null ? "烈驹挡住了英雄，却没能存活。试试正对幼狼的空格。" :
            wolves == 2 ? "烈驹直攻了基地，两只幼狼都还在。试试挡住其中一只。" :
            horse.Damage > 0 ? $"击杀了幼狼，烈驹还剩 {horse.CurrentHealth} 血。试试靠近翠冠驭灵者。" :
            $"目标达成。烈驹击杀幼狼后，身旁的翠冠驭灵者用「同根」为它恢复了 {restored} 血。";
        lesson.Frames.Add(new(game.View(0), game.Legal(0), combat, result));
        return lesson;
    }

    // The gallery needs a wounded ally, an opposing line, a bud and open
    // lanes so every hero has a legal cast. This board never enters a session.
    internal static GameMatch SkillBoard(string hero)
    {
        var deck = GameMatch.BuildDeck(hero, hero == "PF1_HERO_STAR" ? "PF1_HERO_GREEN" : "PF1_HERO_STAR",
            hero == "PF1_HERO_RED" ? "PF1_HERO_GREEN" : "PF1_HERO_RED");
        var game = new GameMatch(deck: deck, opponentDeck: GameMatch.BuildDeck(
            "PF1_HERO_GREEN", "PF1_HERO_STAR", "PF1_HERO_BREACH"));
        for (int side = 0; side < 2; side++)
        {
            var order = game.Zones[$"p{side}:fountain"];
            var result = game.Submit(side, new()
            {
                ["t"] = "deploy", ["picks"] = new JsonArray(
                    new JsonObject { ["hero"] = order[0], ["slot"] = 4 },
                    new JsonObject { ["hero"] = order[1], ["slot"] = side == 0 ? 6 : 5 })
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
        // Leave a clear three-slot run past the opposing line for Long Drive.
        Place("PF1_G02", 0, hero == "PF1_HERO_CHARIOT" ? 5 : 3).Damage = 1;
        if (hero == "PF1_HERO_CHARIOT") Place("PF1_G02", 1, 1);
        Place("PF1_G51", 1, 2);
        Place("PF1_G02", 1, 3);
        // Provide a wolf to rally or a bud to transform.
        Place(hero == "PF1_HERO_MOON" ? "PF1_WOLF" : "PF1_BUD", 0, 0);
        game.Entities[game.Slots[0][4]!.Value].SkillCooldown = 0;
        game.EventLog.Clear();
        return game;
    }

    internal static Recording PreviewSkill(string hero, string title, int seat)
    {
        var game = SkillBoard(hero);
        int caster = game.Slots[0][4]!.Value;
        var partner = game.Entities[game.Slots[0][6]!.Value];
        switch (hero)
        {
            case "PF1_HERO_CLOCK": partner.SkillCooldown = 2; break;
            case "PF1_HERO_STAR": game.Players[0].Crystals = 3; break;
            case "PF1_HERO_SPRING": partner.Damage = 3; break;
            case "PF1_HERO_HERBALIST": game.Entities[game.Slots[0][3]!.Value].Damage = 2; break;
        }
        var before = new ReplayFrame(game.View(seat), game.Legal(seat), []);
        var legal = seat == 0 ? before.Legal : game.Legal(0);
        var choices = legal["actions"]!.AsArray().Where(a => (string?)a!["t"] == "use_skill")
            .Select(a => a!["intent"]!.AsObject()).Where(a => (int?)a["hero"] == caster);
        // Pick a target that shows the whole effect.
        var action = hero switch
        {
            "PF1_HERO_HERBALIST" or "PF1_HERO_BRIAR" or "PF1_HERO_SHELL"
                => choices.First(a => (int?)a["chosen"] == game.Slots[0][3]),
            "PF1_HERO_SPRING" => choices.First(a => (int?)a["chosen"] == partner.Id),
            "PF1_HERO_BLUE" or "PF1_HERO_MIRROR" => choices.First(a => (int?)a["chosen"]?["slot"] == 5),
            "PF1_HERO_CHARIOT" => choices.First(a => (int?)a["chosen"]?["slot"] == 1),
            "PF1_HERO_ORACLE" => choices.First(a => (int?)a["chosen"] == game.Slots[1][4]),
            _ => choices.First()
        };
        var cast = game.Submit(0, action);
        if (!cast.Ok) throw new InvalidDataException($"{hero} · {cast.Reason}");
        var after = new ReplayFrame(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, cast.Events));
        var preview = new Recording(hero, title, [before, after]) { IsSkillPreview = true };
        if (hero == "PF1_HERO_ORACLE")
        {
            // Trade the marked hero for a minion, then show who takes the hit.
            var swap = game.Submit(1, new() { ["t"] = "shift", ["unit"] = game.Slots[1][4], ["slot"] = 3 });
            if (!swap.Ok) throw new InvalidDataException(swap.Reason);
            preview.Frames.Add(new(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, swap.Events)));
            var pass = game.Submit(0, new() { ["t"] = "pass" });
            var combat = game.Submit(1, new() { ["t"] = "pass" });
            if (!pass.Ok || !combat.Ok) throw new InvalidDataException($"{hero} · {pass.Reason} {combat.Reason}");
            preview.Frames.Add(new(game.View(seat), game.Legal(seat), game.ProjectEvents(seat, combat.Events)));
        }
        return preview;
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
        if ((string?)record["reason"] == "clock_timeout") frames[^1].View["endReason"] = "clock_timeout";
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
        bool draft = (bool?)record["draft"] == true;
        if (!draft && deck == null && !GameMatch.Presets.TryGetProperty(preset, out _))
            throw new InvalidDataException($"战报包含未知预构筑 {preset}");
        var game = new GameMatch(preset, seed, deck: deck, opponentDeck: opponent,
            towerSkill: CardValidator.ReadTowerSkill(record["towerSkill"]),
            opponentTowerSkill: CardValidator.ReadTowerSkill(record["opponentTowerSkill"]), draft: draft);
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
