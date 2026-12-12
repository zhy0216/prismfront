using System.Text.Json.Nodes;

namespace Prismfront;

internal static class ForecastTests
{
    // Compare both seats' actual hovered plays to the public position after
    // submitting, then compare every final forecast directly to combat events.
    public static void Run()
    {
        var covered = new HashSet<string>();
        foreach (var deck in GameMatch.Presets.EnumerateObject())
        for (int seed = 1; seed <= 8; seed++)
        {
            var game = new GameMatch(deck.Name, seed);
            MatchBot[] bots = [new(seed: seed), new(seed: seed + 75)];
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
                    "shift" => GameMatch.Predict(view, (int)action["unit"]!, (int)action["slot"]!),
                    "respond" => GameMatch.Predict(view, choice: action["chosen"]),
                    "pass" when combat => GameMatch.Predict(view),
                    _ => null
                };
                string step = $"{deck.Name} seed {seed} step {game.Seq} {kind}";
                if (!JsonNode.DeepEquals(view, game.View(seat))) throw new InvalidDataException($"Forecast mutated {step}");
                var result = game.Submit(seat, action);
                if (!result.Ok) throw new InvalidDataException(step);
                if (kind == "deploy" || kind == "pass" && !combat) continue;
                if (game.PendingInput != null)
                {
                    if (preview != null) throw new InvalidDataException($"Predicted unresolved {step}");
                    continue;
                }
                if (preview == null) throw new InvalidDataException($"Missing forecast {step}");
                covered.Add(kind);
                if (view["pendingInput"]?["firstTarget"] != null) covered.Add("second");
                if ((string?)view["pendingInput"]?["kind"] == "choose_one") covered.Add("direction");

                var actual = result.Events.OfType<JsonObject>().TakeWhile(e => (string?)e["name"] != "combat_ended").ToArray();
                var fallen = actual.Where(e => (string?)e["name"] is "unit_died" or "hero_died")
                    .Select(e => (int)e["target"]!).ToHashSet();
                int[] loss = game.Players.Select(p => actual
                    .Where(e => (string?)e["name"] == "damaged" && (int)e["target"]! == p.BaseId)
                    .Sum(e => (int)e["amount"]!)).ToArray();
                if (!combat && game.Winner == null)
                {
                    var after = GameMatch.Predict(game.View(1 - seat))!;
                    fallen.UnionWith(after.Fallen);
                    for (int side = 0; side < 2; side++) loss[side] += after.BaseDamage[side];
                    if (!after.Attacks.SequenceEqual(preview.Attacks)) throw new InvalidDataException($"Attack mismatch {step}");
                }
                if (!preview.Fallen.SetEquals(fallen) || !preview.BaseDamage.SequenceEqual(loss))
                    throw new InvalidDataException($"Outcome mismatch {step}");
            }
        }
        if (!covered.IsSupersetOf(["shift", "play_card", "pass", "respond", "direction", "second"]))
            throw new InvalidDataException("Missing forecast cases");
    }
}
