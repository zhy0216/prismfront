using System.Text.Json;

namespace Prismfront.Bot.Training;

internal static class DeckSearch
{
    private static readonly string[] Heroes = GameMatch.HeroColors.Keys.Order(StringComparer.Ordinal).ToArray();
    private static readonly string[] Towers = GameMatch.TowerCosts.Keys.Order(StringComparer.Ordinal).ToArray();
    private static readonly string[][] Presets = GameMatch.PresetNames
        .Select(name => GameMatch.Presets.GetProperty(name).Deserialize<string[]>()!).ToArray();

    public static BotDeck Preset(Random rng) => Preset(rng.Next(Presets.Length));
    public static BotDeck Preset(int index) => new(Presets[index % Presets.Length], GameMatch.DefaultTowerSkill);

    private static string[] Package(string hero, Random rng)
    {
        var pool = GameMatch.ExclusiveCards(hero).SelectMany(id => Enumerable.Repeat(id, GameMatch.MaxCopies)).ToArray();
        rng.Shuffle(pool);
        return pool[..GameMatch.CardsPerHero];
    }

    public static BotDeck RandomDeck(Random rng)
    {
        string[] heroes = [.. Heroes];
        rng.Shuffle(heroes);
        var cards = heroes.Take(GameMatch.HeroesPerDeck).SelectMany(id => Package(id, rng)).ToArray();
        return new(cards, Towers[rng.Next(Towers.Length)]);
    }

    public static string Roster(BotDeck deck) => string.Join('/', GameMatch.DeckHeroes(deck.Cards).Order(StringComparer.Ordinal));

    public static string Key(BotDeck deck) => string.Join('/', deck.Cards.Append(deck.TowerSkill));

    private static readonly int MinHeroes = Lineups.Originals().SelectMany(d => GameMatch.DeckHeroes(d.Cards)).Distinct().Count();

    // Keep the other four lineups fixed. A new roster may not crowd out
    // the rest of the hero pool or copy another lineup.
    public static Func<BotDeck, bool> Replacement(BotDeck[] pool, int index)
    {
        var fixedDecks = pool.Where((_, i) => i != index).ToArray();
        var rosters = fixedDecks.Select(Roster).ToHashSet();
        var counts = fixedDecks.SelectMany(d => GameMatch.DeckHeroes(d.Cards)).CountBy(id => id).ToDictionary();
        return deck =>
        {
            var heroes = GameMatch.DeckHeroes(deck.Cards);
            return heroes.All(id => counts.GetValueOrDefault(id) < Lineups.MaxLineupsPerHero)
                && counts.Count + heroes.Count(id => !counts.ContainsKey(id)) >= MinHeroes
                && !rosters.Contains(Roster(deck));
        };
    }

    // The strongest individual decks can all revolve around one hero. Pick
    // the highest-scoring five-deck pool with distinct rosters, retaining
    // at least the original pool's hero variety. The original rosters make
    // this feasible even after many generations of specialisation.
    public static int[] SelectPool(BotDeck[] candidates, Results[] playoff)
    {
        int size = Lineups.Count;
        var originals = Lineups.Originals().Select(Roster).ToHashSet();
        var shortlist = Enumerable.Range(0, candidates.Length)
            .OrderByDescending(i => playoff[i].Score)
            .DistinctBy(i => Roster(candidates[i]))
            .Where((i, rank) => rank < size * 3 || originals.Contains(Roster(candidates[i])))
            .Select(i => (Index: i, Heroes: GameMatch.DeckHeroes(candidates[i].Cards))).ToArray();
        var counts = new Dictionary<string, int>();
        int[] picks = new int[size], best = [];
        double high = -1;
        void Search(int start, int count, double total)
        {
            if (count == size)
            {
                if (total > high && counts.Values.Count(n => n > 0) >= MinHeroes)
                {
                    best = [.. picks];
                    high = total;
                }
                return;
            }
            for (int i = start; i <= shortlist.Length - (size - count); ++i)
            {
                var (index, heroes) = shortlist[i];
                if (total + playoff[index].Score * (size - count) <= high) break;
                if (heroes.Any(id => counts.GetValueOrDefault(id) >= Lineups.MaxLineupsPerHero)) continue;
                picks[count] = index;
                foreach (string id in heroes) counts[id] = counts.GetValueOrDefault(id) + 1;
                Search(i + 1, count + 1, total + playoff[index].Score);
                foreach (string id in heroes) counts[id]--;
            }
        }
        Search(0, 0, 0);
        return best.Length == size ? best : throw new InvalidDataException("No diverse pool in the playoff.");
    }

    // Rebuild packages in hero debut order, even for imports with interleaved cards.
    // Never mutate arrays still used by a parent or by another match.
    private static string[] CardsOf(BotDeck deck, string hero) =>
        deck.Cards.Where(id => GameMatch.ExclusiveCards(hero).Contains(id)).ToArray();

    // A strong draft pick suggests a package worth trying. Keep only a
    // fraction of proposals guided, and never bias the benchmark opponents.
    private static BotDeck FromDraft(Random rng, BotProfile prior)
    {
        var heroes = prior.Selection?.Propose(rng) ?? Heroes.OrderByDescending(id => prior.Draft![id] + 1.6 * rng.NextDouble())
            .Take(GameMatch.HeroesPerDeck).ToArray();
        if (prior.Selection == null) rng.Shuffle(heroes);
        string[] Group(string hero)
        {
            var known = prior.Decks.Where(d => GameMatch.DeckHeroes(d.Cards).Contains(hero)).ToArray();
            return known.Length > 0 && rng.Next(2) == 0 ? CardsOf(known[rng.Next(known.Length)], hero) : Package(hero, rng);
        }
        return new(heroes.SelectMany(Group).ToArray(),
            prior.Selection?.TowerSkill ?? prior.Decks[rng.Next(prior.Decks.Length)].TowerSkill);
    }

    private static BotDeck Child(Random rng, BotDeck parent, BotDeck donor)
    {
        var heroes = GameMatch.DeckHeroes(parent.Cards);
        var groups = heroes.Select(hero => CardsOf(parent, hero)).ToArray();
        int index = rng.Next(groups.Length);
        int mutation = rng.Next(100);
        if (mutation < 42)
        {
            // Recombine entire hero packages or introduce a hero outside the pool.
            var options = GameMatch.DeckHeroes(donor.Cards).Except(heroes).ToArray();
            bool inherit = options.Length != 0 && rng.Next(2) == 0;
            if (!inherit) options = Heroes.Except(heroes).ToArray();
            string hero = options[rng.Next(options.Length)];
            heroes[index] = hero;
            groups[index] = inherit ? CardsOf(donor, hero) : Package(hero, rng);
        }
        else if (mutation < 60)
        {
            // Change which two heroes open and which one arrives next round.
            int reserve = groups.Length - 1;
            int first = rng.Next(reserve);
            (groups[first], groups[reserve]) = (groups[reserve], groups[first]);
            (heroes[first], heroes[reserve]) = (heroes[reserve], heroes[first]);
        }

        int swaps = mutation < 60 ? rng.Next(3) : rng.Next(1, 7);
        for (int i = 0; i < swaps; i++)
        {
            int h = rng.Next(groups.Length);
            var group = groups[h];
            int card = rng.Next(group.Length);
            var pool = GameMatch.ExclusiveCards(heroes[h])
                .Where(id => id != group[card] && group.Count(copy => copy == id) < GameMatch.MaxCopies).ToArray();
            group[card] = pool[rng.Next(pool.Length)];
        }
        string tower = rng.Next(4) == 0 ? Towers[rng.Next(Towers.Length)] : parent.TowerSkill;
        string[] cards = groups.SelectMany(group => group).ToArray();
        GameMatch.ValidateDeck(cards);
        return new(cards, tower);
    }

    public static BotDeck[] Breed(Random rng, BotDeck[] elites, int count, Func<BotDeck, bool>? eligible = null,
        BotProfile? prior = null)
    {
        var pool = elites.ToList();
        var seen = elites.Select(Key).ToHashSet(StringComparer.Ordinal);
        for (int tries = 0; tries < count * 64 && pool.Count < elites.Length + count; ++tries)
        {
            var child = (prior?.Draft != null || prior?.Selection != null) && rng.Next(4) == 0 ? FromDraft(rng, prior) :
                rng.Next(10) < (eligible == null ? 1 : 3) ? RandomDeck(rng) :
                Child(rng, elites[rng.Next(elites.Length)], elites[rng.Next(elites.Length)]);
            if ((eligible == null || eligible(child)) && seen.Add(Key(child))) pool.Add(child);
        }
        return pool.ToArray();
    }
}
