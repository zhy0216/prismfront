using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class RulesTests
{
    private static void HeroDraft()
    {
        static JsonObject Pick(string id) => new() { ["t"] = "draft", ["hero"] = id };
        static string[] Ids(JsonNode? node) => node!.AsArray().Select(id => (string)id!).ToArray();

        var stopped = new GameMatch(draft: true);
        var opening = stopped.View(0)["draft"];
        Apply(stopped, 1, new() { ["t"] = "concede" });
        Check(stopped.Winner is 0 && stopped.Phase == "over" && stopped.Entities.Count == 2
            && JsonNode.DeepEquals(opening, stopped.View(0)["draft"]) && Ids(stopped.Legal(0)["draft"]).Length == 0,
            "concession during draft ends the game without dealing decks");

        foreach (int first in new[] { 0, 1 })
        {
            var game = new GameMatch(firstPlayer: first, draft: true, deck: [], towerSkill: "bounce");
            var replay = new GameMatch(firstPlayer: first, draft: true);
            int other = 1 - first;
            int[] order = [first, other, other, first, other, first];
            List<string>[] teams = [[], []];
            HashSet<string> seen = [];
            for (int round = 1; round <= 3; round++)
            {
                var offers = Ids(game.View(first)["draft"]!["offers"]);
                Check(offers.Select(id => GameMatch.HeroColors[id]).SequenceEqual(GameMatch.ColorPresets)
                    && offers.All(seen.Add), "three new heroes, one per color");
                for (int i = 0; i < 2; i++)
                {
                    int actor = order[game.Seq];
                    var view = game.View(actor);
                    var state = view["draft"]!;
                    Check(game.Phase == "draft" && game.Round == 0 && game.Priority == actor
                        && game.Initiative == first && (int)state["round"]! == round
                        && view["deckLists"]!.AsArray().Count == 0 && game.Entities.Count == 2,
                        "only the scheduled player can draft before battle");
                    Check(JsonNode.DeepEquals(state, game.View(1 - actor)["draft"])
                        && Ids(state["offers"]).SequenceEqual(offers)
                        && Ids(state["picks"]![0]).SequenceEqual(teams[0])
                        && Ids(state["picks"]![1]).SequenceEqual(teams[1]), "both seats see all picks and current offers");
                    var available = Ids(game.Legal(actor)["draft"]);
                    Check(available.SequenceEqual(offers.Skip(i)) && Ids(game.Legal(1 - actor)["draft"]).Length == 0,
                        "only unclaimed heroes are available");
                    var choice = Pick(available[0]);
                    Reject(game, 1 - actor, choice, "wrong_player");
                    Reject(game, actor, Pick(i == 1 ? offers[0] : "unknown"), "invalid_choice");
                    Reject(game, actor, new() { ["t"] = "draft", ["hero"] = 3 }, "invalid_choice");
                    Reject(game, actor, Deploy(), "wrong_phase");
                    Apply(game, actor, choice);
                    Apply(replay, actor, choice);
                    teams[actor].Add(available[0]);
                }
            }

            Check(game.Seq == 6 && game.Round == 1 && game.Phase == "deploy" && game.View(0)["draft"] == null
                && game.Legal(0)["draft"] == null && game.Players.All(p => p.TowerSkill == GameMatch.DefaultTowerSkill),
                "six picks lead directly to deployment with default towers");
            Reject(game, first, Pick(teams[first][0]), "wrong_phase");
            for (int seat = 0; seat < 2; seat++)
            {
                Check(JsonNode.DeepEquals(game.View(seat), replay.View(seat)), "same seed and picks reproduce the deal");
                var hand = game.Zones[$"p{seat}:hand"];
                var deck = game.Zones[$"p{seat}:deck"].Concat(hand).Order().Select(id => game.Entities[id].CardId).ToArray();
                var lineup = game.Zones[$"p{seat}:fountain"].Select(id => game.Entities[id].CardId);
                Check(hand.Count == 5 && GameMatch.DeckHeroes(deck).SequenceEqual(teams[seat])
                    && lineup.SequenceEqual(teams[seat]), "legal exclusive cards and deployment in pick order");
                Check(!deck.Order().SequenceEqual(GameMatch.BuildDeck(teams[seat].ToArray()).Order()),
                    "drafted decks have randomized card counts");
            }
            Start(game);
            Check(game.Phase == "actions" && game.Priority == first, "the opening picker acts first");
            Check(game.Entities.Values.Where(e => e.IsHero).All(hero =>
                hero.SkillCooldown == (hero.Definition!.Active?.Cooldown ?? 0) && !hero.SkillUsed),
                "draft rounds do not reduce the initial cooldown");
        }

        // Compare the same hero across seeds so different hero offers alone cannot pass.
        var allocations = new Dictionary<string, HashSet<string>>();
        for (int seed = 1; seed <= 16; seed++)
        {
            var game = new GameMatch(seedValue: seed, draft: true);
            while (game.Phase == "draft")
            {
                var options = Ids(game.Legal(game.Priority)["draft"]);
                Apply(game, game.Priority, Pick(options[seed % options.Length]));
            }
            foreach (var list in game.View(0)["deckLists"]!.AsArray())
            foreach (string hero in Ids(list!["heroes"]))
            {
                var counts = GameMatch.ExclusiveCards(hero).Select(id => (int?)list["cards"]![id]?["total"] ?? 0).ToArray();
                Check(counts.Sum() == GameMatch.CardsPerHero && counts.Max() <= GameMatch.MaxCopies,
                    "each randomly dealt hero contributes ten cards with at most three of a kind");
                if (!allocations.TryGetValue(hero, out var variants)) allocations[hero] = variants = [];
                variants.Add(string.Join(",", counts));
            }
        }
        foreach (string color in GameMatch.ColorPresets)
            Check(allocations.Any(pair => GameMatch.HeroColors[pair.Key] == color && pair.Value.Count > 1),
                $"the same {color} hero can bring different cards");
    }
}
