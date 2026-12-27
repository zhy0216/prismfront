using System.Text.Json.Nodes;

namespace Prismfront;

internal static class ForecastTests
{
    private static void PositionLesson()
    {
        var start = Recording.Positioning();
        int horse = start.PositionCard!.Value;
        var view = start.Frames[0].View;
        foreach (var (lane, hp, loss, dealt) in new[] { (1, 3, 6, 5), (2, 1, 6, 5), (4, 3, 8, 8), (5, 3, 8, 8), (6, 0, 4, 5) })
        {
            var preview = GameMatch.Predict(view, horse, lane)!;
            var frames = Recording.Positioning(lane).Frames;
            var end = frames[^1].View;
            if (!JsonNode.DeepEquals(view, frames[0].View) || !preview.BaseDamage.SequenceEqual([loss, dealt]) ||
                preview.SurvivorHealth.GetValueOrDefault(horse) != hp || preview.Fallen.Contains(horse) != (hp == 0))
                throw new InvalidDataException($"Unexpected placement outcome in lane {lane}");
            int restored = preview.CombatEffects.Where(e => (string?)e["name"] == "healed" && (int?)e["target"] == horse)
                .Sum(e => (int)e["amount"]!);
            if (restored != (lane == 1 ? 2 : 0) || frames[^1].Caption!.Contains("目标达成") != (lane == 1))
                throw new InvalidDataException($"Unexpected post-combat healing in lane {lane}");
            var survivors = end["slots"]!.AsArray().SelectMany(row => row!.AsArray())
                .Where(id => id != null).Select(id => (int)id!).ToArray();
            if (survivors.Length != preview.SurvivorHealth.Count)
                throw new InvalidDataException("Forecast included a missing unit");
            foreach (var id in survivors)
            {
                var unit = end["entities"]![id.ToString()]!;
                if (preview.SurvivorHealth[id] != (int)unit["tags"]!["health"]! - (int)unit["damage"]!)
                    throw new InvalidDataException($"Forecast differs from practice result for unit {id}");
            }
        }
    }

    // Compare both seats' actual hovered plays to the public position after
    // submitting, then compare every final forecast directly to combat events.
    public static void Run()
    {
        PositionLesson();
        var covered = new HashSet<string>();
        var skills = GameMatch.TowerCosts.Keys.ToArray();
        foreach (var deck in GameMatch.Presets.EnumerateObject())
        for (int seed = 1; seed <= 8; seed++)
        {
            var game = new GameMatch(deck.Name, seed, towerSkill: skills[(seed - 1) % skills.Length],
                opponentTowerSkill: skills[seed % skills.Length]);
            MatchBot[] bots = [new(seed: seed), new(seed: seed + 75)];
            JsonObject? beforePlay = null;
            int[] entryDeaths = [];
            int slot = 0;
            while (game.Winner == null && game.Seq < 512)
            {
                int seat = MatchBot.Actor(game);
                var view = game.View(seat);
                var action = bots[seat].Choose(view, game.Legal(seat));
                string kind = (string)action["t"]!;
                bool combat = kind == "pass" && game.ConsecutivePasses == 1;
                Forecast? preview = kind switch
                {
                    "play_card" => GameMatch.Predict(view, (int)action["card"]!, (int)action["slot"]!),
                    "shift" or "tower_skill" => GameMatch.Predict(view, tower: action),
                    "use_skill" => GameMatch.Predict(view, skill: (int)action["hero"]!, choice: action["chosen"]),
                    "respond" => GameMatch.Predict(view, choice: action["chosen"]),
                    "pass" when combat => GameMatch.Predict(view),
                    _ => null
                };
                string step = $"{deck.Name} seed {seed} step {game.Seq} {kind}";
                if (kind == "play_card")
                {
                    beforePlay = view;
                    slot = (int)action["slot"]!;
                }
                if (kind == "respond")
                {
                    // Hovering the final target with the card still in hand must
                    // agree with the same choice on the authority's pending play.
                    var prompt = view["pendingInput"]!;
                    var planned = GameMatch.Predict(beforePlay!, (int)prompt["source"]!, slot, action["chosen"],
                        firstTarget: prompt["firstTarget"]);
                    if ((planned == null) != (preview == null) || planned != null &&
                        (!planned.Attacks.SequenceEqual(preview!.Attacks) || !planned.Fallen.SetEquals(preview.Fallen.Concat(entryDeaths)) ||
                        !planned.BaseDamage.SequenceEqual(preview.BaseDamage) || !planned.Resources.SequenceEqual(preview.Resources) ||
                        !planned.GroupTargets.SequenceEqual(preview.GroupTargets)))
                        throw new InvalidDataException($"Local choice mismatch {step}");
                }
                if (!JsonNode.DeepEquals(view, game.View(seat))) throw new InvalidDataException($"Forecast mutated {step}");
                var result = game.Submit(seat, action);
                if (!result.Ok) throw new InvalidDataException(step);
                if (kind == "deploy" || kind == "pass" && !combat) continue;
                if (kind == "respond" && action["chosen"] == null && (bool?)view["pendingInput"]?["optional"] == true)
                {
                    // Declining a transfer has no target to preview and only closes the prompt.
                    view["pendingInput"] = null;
                    view["seq"] = (int)view["seq"]! + 1;
                    if (preview != null || result.Events.Count != 0 || !JsonNode.DeepEquals(view, game.View(seat)))
                        throw new InvalidDataException($"Unexpected effect of declined choice {step}");
                    // With the prompt closed, forecast combat with the minion still in play.
                    preview = GameMatch.Predict(view);
                }
                if (game.PendingInput != null)
                {
                    // A replaced minion is already dead when choosing the entry effect's target.
                    if (kind == "play_card")
                        entryDeaths = result.Events.OfType<JsonObject>().Where(e => (string?)e["name"] is "unit_died" or "hero_died")
                            .Select(e => (int)e["target"]!).ToArray();
                    if (preview != null) throw new InvalidDataException($"Predicted unresolved {step}");
                    continue;
                }
                if (preview == null) throw new InvalidDataException($"Missing forecast {step}");
                covered.Add(kind);
                if (preview.BeforeCombat.Any(e => (string?)e["name"] == "skill_triggered" &&
                    (string?)e["cardId"] == "PF1_HERO_TEMPEST")) covered.Add("lightning");
                if (view["pendingInput"]?["firstTarget"] != null) covered.Add("second");
                if ((string?)view["pendingInput"]?["kind"] == "choose_one")
                    covered.Add("spell branch");

                var actual = result.Events.OfType<JsonObject>().TakeWhile(e => (string?)e["name"] != "combat_ended").ToArray();
                if (!combat)
                {
                    int player = game.Players[seat].BaseId;
                    int drawn = actual.Count(e => (string?)e["name"] == "card_drawn" && (int?)e["player"] == player);
                    int restored = actual.Where(e => (string?)e["name"] == "crystal_gained" && (int?)e["player"] == player)
                        .Sum(e => (int)e["amount"]!);
                    if (preview.Resources[seat] != new ResourcePreview(drawn, restored, game.Players[seat].Crystals))
                        throw new InvalidDataException($"Draw or crystal forecast mismatch {step}");
                }
                var summons = actual.Where(e => (string?)e["name"] == "unit_summoned" && e["source"] != null)
                    .ToDictionary(e => (int)e["target"]!, e => (int)e["slot"]!);
                if (combat)
                {
                    // The authority logs the pass before combat and may already
                    // draw the next hand. Compare only the damage and recovery
                    // between target lock and round cleanup, including passives.
                    static IEnumerable<string> HealthEvents(IEnumerable<JsonObject> events) => events
                        .Where(e => (string?)e["name"] is "damaged" or "healed" or "armor_absorbed" or "shield_broken")
                        .Select(e => $"{e["name"]}/{e["source"]}/{e["target"]}/{e["amount"]}");
                    var resolved = result.Events.OfType<JsonObject>().Skip(1 + preview.BeforeCombat.Length)
                        .TakeWhile(e => (string?)e["name"] != "round_ended");
                    if (!HealthEvents(resolved).SequenceEqual(HealthEvents(preview.CombatEffects)))
                        throw new InvalidDataException($"Combat health effects mismatch {step}");
                    int overflow = actual.Where(e => e["overflowFrom"] != null).Sum(e => (int)e["amount"]!);
                    if (overflow != preview.Attacks.Sum(a => a.Overflow)) throw new InvalidDataException($"Overflow mismatch {step}");
                    if (overflow > 0) covered.Add("overflow");
                }
                var fallen = actual.Where(e => (string?)e["name"] is "unit_died" or "hero_died")
                    .Select(e => (int)e["target"]!).ToHashSet();
                int[] loss = game.Players.Select(p => actual
                    .Where(e => (string?)e["name"] == "damaged" && (int)e["target"]! == p.BaseId)
                    .Sum(e => (int)e["amount"]!)).ToArray();
                if (!combat && game.Winner == null)
                {
                    var after = GameMatch.Predict(game.View(1 - seat))!;
                    foreach (var (id, token) in after.Summons) summons.Add(id, token.Slot);
                    fallen.UnionWith(after.Fallen);
                    for (int side = 0; side < 2; side++) loss[side] += after.BaseDamage[side];
                    if (!after.Attacks.SequenceEqual(preview.Attacks)) throw new InvalidDataException($"Attack mismatch {step}");
                    if (!after.SurvivorHealth.OrderBy(p => p.Key).SequenceEqual(preview.SurvivorHealth.OrderBy(p => p.Key)))
                        throw new InvalidDataException($"Survivor health mismatch {step}");
                }
                if (summons.Count > 0) covered.Add("summon");
                if (summons.Count != preview.Summons.Count ||
                    summons.Any(p => !preview.Summons.TryGetValue(p.Key, out var token) || token.Slot != p.Value))
                    throw new InvalidDataException($"Summon mismatch {step}");
                if (!preview.Fallen.SetEquals(fallen) || !preview.BaseDamage.SequenceEqual(loss))
                    throw new InvalidDataException($"Outcome mismatch {step}");
            }
            if (game.Winner == null) throw new InvalidDataException($"Unfinished forecast game {deck.Name} seed {seed}");
        }
        string[] required = ["shift", "tower_skill", "play_card", "use_skill", "pass", "respond", "lightning", "second", "spell branch", "summon", "overflow"];
        if (!covered.IsSupersetOf(required))
            throw new InvalidDataException("Missing forecast cases " + string.Join(", ", required.Except(covered)));
    }
}
