using System.Text.Json;

namespace Prismfront.Bot.Training;

internal static class TrainerChecks
{
    public static void Run()
    {
        static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
        }
        static BotProfile RoundTrip(BotProfile model)
        {
            using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(model, BotProfile.Json));
            return BotProfile.Read(stream);
        }
        static void Reject(BotProfile bad)
        {
            try { RoundTrip(bad); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Accepted an invalid profile.");
        }

        var original = BotProfile.Original;
        var baseline = original.Fingerprint();
        var current = BotProfile.Current;
        Check(RoundTrip(current).Fingerprint() == RankedBot.ProfileId, "Packaged profile round trip");
        Reject(current with { Bundle = "other" });
        Reject(current with { Rules = current.Rules + 1 });
        Reject(current with { Schema = -1 });
        Reject(current with { Weights = current.Weights with { Response = 1.01 } });
        Reject(current with { Decks = [] });
        var heroes = GameMatch.HeroColors.Keys.ToArray();
        Reject(current with { Decks = heroes.Skip(2).Take(Lineups.Count).Select(id =>
            new BotDeck(GameMatch.BuildDeck(heroes[0], heroes[1], id), GameMatch.DefaultTowerSkill)).ToArray() });
        var first = current.Decks[0];
        foreach (var bad in new[] { first with { TowerSkill = "unknown" }, first with { Cards = [.. first.Cards.Skip(1)] },
            first with { Cards = Enumerable.Repeat(first.Cards[0], GameMatch.DeckSize).ToArray() }, current.Decks[1] })
            Reject(current with { Decks = [bad, .. current.Decks.Skip(1)] });
        var selected = Lineups.Pick(new Random(42));
        selected.Cards[0] = "mutated";
        Check(current.Fingerprint() == RankedBot.ProfileId, "A caller cannot change the running deck pool");

        var decks = DeckSearch.Breed(new Random(7), original.Decks, 128);
        var repeated = DeckSearch.Breed(new Random(7), original.Decks, 128);
        Check(decks.Select(DeckSearch.Key).SequenceEqual(repeated.Select(DeckSearch.Key)), "Deterministic deck generation");
        Check(decks.Select(DeckSearch.Key).Distinct().Count() == decks.Length, "No duplicate candidates");
        foreach (var deck in decks)
        {
            GameMatch.ValidateDeck(deck.Cards);
            GameMatch.DeckTowerSkill(deck.TowerSkill);
        }
        Check(original.Fingerprint() == baseline, "Mutation must not change parents");
        var favoured = GameMatch.DeckHeroes(decks[0].Cards)[0];
        var scores = decks.Select(d => new Results(0, 0, 0,
            GameMatch.DeckHeroes(d.Cards).Contains(favoured) ? .9 : .4, 0)).ToArray();
        var pool = DeckSearch.SelectPool(decks, scores).Select(i => decks[i]).ToArray();
        (original with { Decks = pool }).Validate();
        Check(pool.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).GroupBy(x => x).Max(g => g.Count()) <= 3,
            "the strongest hero cannot appear in every lineup");
        Check(pool.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).Distinct().Count() >= 10,
            "the pool retains the original lineups' hero variety");
        var candidates = StrategySearch.Breed(new Random(42), [original.Weights], 10, 0);
        foreach (var w in candidates) w.Validate();
        Check(candidates.Distinct().Count() == 10, "Distinct policies");
        var filtered = StrategySearch.Breed(new Random(42), [original.Weights], 2, 0, w => w != candidates[0]);
        Check(filtered.SequenceEqual(candidates.Skip(1).Take(2)), "Rejected candidates are replaced before scoring");
        var none = StrategySearch.Breed(new Random(42), [original.Weights], 2, 0, _ => false);
        Check(none.SequenceEqual([original.Weights]), "Parents survive if no eligible mutation can be found");
        var w0 = original.Weights;
        var challenges = new Duel[] {
            new(1403, w0, w0, decks[1], decks[2]),
            new(1404, w0, w0, null, null),
            new(1405, candidates[0], w0, decks[0], decks[0])
        };
        var a = new Arena(1, default).Play([challenges])[0];
        var b = new Arena(2, default).Play([challenges])[0];
        Check(a.SequenceEqual(b) && a[1].Score == .5, "Scheduling and first-player fairness");
        Check(Results.Count([new(2, 2)]).Passed == false, "A tiny trial cannot be promoted");
        Check(!Results.Count(Enumerable.Repeat(new Pair(2, 0), 100).ToArray()).Passed, "Ties keep the incumbent");
        Check(Results.Count(Enumerable.Repeat(new Pair(2, 1), 100).ToArray()).Passed, "Clear improvement is eligible");
    }
}
