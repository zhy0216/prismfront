using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class RulesTests
{
    private static void HeroDraft()
    {
        static JsonObject Pick(string id) => new() { ["t"] = "draft", ["hero"] = id };
        static JsonObject Setup(string[] order, string tower) => new()
        {
            ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(order), ["towerSkill"] = tower
        };
        static string[] Ids(JsonNode? node) => node!.AsArray().Select(id => (string)id!).ToArray();

        var stopped = new GameMatch(draft: true);
        var opening = stopped.View(0)["draft"];
        Reject(stopped, 0, Setup([], "shift"), "wrong_phase");
        Apply(stopped, 1, new() { ["t"] = "concede" });
        Check(stopped.Winner is 0 && stopped.Phase == "over" && stopped.Entities.Count == 2
            && JsonNode.DeepEquals(opening, stopped.View(0)["draft"]) && Ids(stopped.Legal(0)["draft"]).Length == 0,
            "concession during draft ends the game without dealing decks");

        foreach (int first in new[] { 0, 1 })
        {
            var game = new GameMatch(firstPlayer: first, draft: true, deck: [], towerSkill: "bounce");
            var replay = new GameMatch(firstPlayer: first, draft: true);
            var defaults = new GameMatch(firstPlayer: first, draft: true);
            int other = 1 - first;
            int[] order = [first, other, other, first, other, first];
            List<string>[] teams = [[], []];
            HashSet<string> seen = [];
            for (int round = 1; round <= 3; round++)
            {
                int column = round - 1;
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
                    if (i == 1)
                    {
                        string replacement = (string)state["offers"]![column]!;
                        Check(seen.Add(replacement) && GameMatch.HeroColors[replacement] == GameMatch.HeroColors[offers[column]],
                            "the first pick is replaced in place by a new hero of the same color");
                        offers[column] = replacement;
                    }
                    Check(JsonNode.DeepEquals(state, game.View(1 - actor)["draft"])
                        && Ids(state["offers"]).SequenceEqual(offers)
                        && Ids(state["picks"]![0]).SequenceEqual(teams[0])
                        && Ids(state["picks"]![1]).SequenceEqual(teams[1]), "both seats see all picks and current offers");
                    var available = Ids(game.Legal(actor)["draft"]);
                    Check(available.SequenceEqual(offers) && Ids(game.Legal(1 - actor)["draft"]).Length == 0,
                        "only the active player can choose from all three offers");
                    var choice = Pick(available[column]);
                    Reject(game, 1 - actor, choice, "wrong_player");
                    Reject(game, actor, Pick(i == 1 ? teams[1 - actor][^1] : "unknown"), "invalid_choice");
                    Reject(game, actor, new() { ["t"] = "draft", ["hero"] = 3 }, "invalid_choice");
                    Reject(game, actor, Deploy(), "wrong_phase");
                    Apply(game, actor, choice);
                    Apply(replay, actor, choice);
                    Apply(defaults, actor, choice);
                    teams[actor].Add(available[column]);
                }
            }

            Check(game.Seq == 6 && game.Round == 0 && game.Phase == "draft_setup" && game.Entities.Count == 2
                && game.Initiative == first && game.View(0)["deckLists"]!.AsArray().Count == 0,
                "six picks open private setup before dealing cards");
            string[][] lineups = [[teams[0][2], teams[0][0], teams[0][1]], [teams[1][1], teams[1][2], teams[1][0]]];
            string[] skills = ["draw", "purify"];
            for (int seat = 0; seat < 2; seat++)
            {
                var state = game.View(seat)["draft"]!;
                var setup = state["setup"]!;
                Check(Ids(setup["heroes"]).SequenceEqual(teams[seat]) && (string?)setup["towerSkill"] == "shift"
                    && !(bool)setup["confirmed"]! && state["offers"] == null
                    && Ids(game.Legal(seat)["draft"]).Length == 0
                    && Ids(game.Legal(seat)["draftSetup"]).SequenceEqual(GameMatch.TowerCosts.Keys),
                    "both players can rearrange their own picks and choose any tower");
                Apply(defaults, seat, MatchBot.Fallback(defaults.View(seat), defaults.Legal(seat)));
            }
            Reject(game, first, Pick(teams[first][0]), "wrong_phase");
            Reject(game, first, Deploy(), "wrong_phase");
            var own = lineups[first];
            Reject(game, first, Setup(own[..2], "shift"), "invalid_choice");
            Reject(game, first, Setup([.. own, own[0]], "shift"), "invalid_choice");
            Reject(game, first, Setup([own[0], own[0], own[2]], "shift"), "invalid_choice");
            Reject(game, first, Setup([own[0], own[1], teams[other][0]], "shift"), "invalid_choice");
            Reject(game, first, new() { ["t"] = "draft_setup", ["heroes"] = new JsonArray(own[0], 4, own[2]) },
                "invalid_choice");
            Reject(game, first, Setup(own, ""), "invalid_skill");
            Reject(game, first, Setup(own, "unknown"), "invalid_skill");
            Reject(game, first, new() { ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(own) },
                "invalid_skill");

            var before = game.View(first)["draft"];
            var choiceB = Setup(lineups[other], skills[other]);
            Apply(game, other, choiceB);
            var committed = game.View(other)["draft"]!["setup"]!;
            Check((bool)committed["confirmed"]! && Ids(committed["heroes"]).SequenceEqual(lineups[other])
                && (string?)committed["towerSkill"] == skills[other] && game.Legal(other)["draftSetup"] == null
                && JsonNode.DeepEquals(before, game.View(first)["draft"]) && game.Entities.Count == 2
                && (string?)game.View(first)["players"]![other]!["towerSkill"] == "shift",
                "only the submitter sees the locked setup before both confirm");
            Reject(game, other, Setup([.. teams[other]], "shift"), "invalid_choice");
            var choiceA = Setup(own, skills[first]);
            Apply(game, first, choiceA);
            Apply(replay, first, choiceA);
            Apply(replay, other, choiceB);
            Check(game.Seq == 8 && game.Round == 1 && game.Phase == "deploy" && game.View(0)["draft"] == null
                && game.Legal(0)["draft"] == null && game.Legal(1)["draftSetup"] == null,
                "only two confirmed setups start the opening deployment");
            Reject(game, first, choiceA, "wrong_phase");
            for (int seat = 0; seat < 2; seat++)
            {
                Check(JsonNode.DeepEquals(game.View(seat), replay.View(seat)), "setup submission order does not affect the deal");
                var hand = game.Zones[$"p{seat}:hand"];
                var cards = game.Zones[$"p{seat}:deck"].Concat(hand).Order().ToArray();
                var deck = cards.Select(id => game.Entities[id].CardId).ToArray();
                var lineup = game.Zones[$"p{seat}:fountain"].Select(id => game.Entities[id].CardId);
                Check(hand.Count == 5 && GameMatch.DeckHeroes(deck).SequenceEqual(teams[seat]) &&
                    hand.SequenceEqual(defaults.Zones[$"p{seat}:hand"]) &&
                    deck.SequenceEqual(cards.Select(id => defaults.Entities[id].CardId)),
                    "reordering does not reroll cards or opening hands");
                Check(lineup.SequenceEqual(lineups[seat]) &&
                    Ids(game.View(seat)["deckLists"]![seat]!["heroes"]).SequenceEqual(lineups[seat]) &&
                    game.Legal(seat)["deploy"]!["heroes"]!.AsArray().Select(id => game.Entities[(int)id!].CardId)
                        .SequenceEqual(lineups[seat].Take(2)) &&
                    game.Players[seat].TowerSkill == skills[seat] &&
                    (string?)game.Legal(seat)["towerSkills"]![0]!["skill"] == skills[seat],
                    "the chosen order and tower apply to the tracker, starters and actions");
                Check(!deck.Order().SequenceEqual(GameMatch.BuildDeck(teams[seat].ToArray()).Order()),
                    "drafted decks have randomized card counts");
            }
            Start(game);
            Check(game.Phase == "actions" && game.Priority == first, "the opening picker acts first");
            Check(game.Entities.Values.Where(e => e.IsHero).All(hero =>
                hero.SkillCooldown == (hero.Definition!.Active?.Cooldown - 1 ?? 0) && !hero.SkillUsed),
                "only the first battle round ticks cooldowns after the draft");
            Pass(game);
            Pass(game);
            for (int seat = 0; seat < 2; seat++)
                Check(game.Round == 2 && game.Entities[(int)game.Legal(seat)["deploy"]!["heroes"]![0]!].CardId == lineups[seat][2],
                    "the chosen reserve arrives in round two");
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
            for (int seat = 0; seat < 2; seat++)
            {
                var action = MatchBot.Fallback(game.View(seat), game.Legal(seat));
                action["towerSkill"] = GameMatch.TowerCosts.Keys.ElementAt((seed + seat) % GameMatch.TowerCosts.Count);
                Apply(game, seat, action);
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
