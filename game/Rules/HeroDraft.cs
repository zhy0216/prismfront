using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private HeroDraft? _draft;
    private sealed record DraftSetup(string[] Heroes, string TowerSkill, bool Confirmed = false);

    private sealed class HeroDraft
    {
        private readonly List<string>[] _pools = ColorPresets.Select(color => HeroColors
            .Where(pair => pair.Value == color).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToList()).ToArray();

        public int Round { get; set; } = 1;

        // Reserve the first three heroes of each color for round openings and
        // the next three for refills, without consuming any extra randomness.
        public string[] Offers => _pools.Select(pool =>
        {
            string opening = pool[Round - 1];
            return Picks.Any(team => team.Contains(opening)) ? pool[HeroesPerDeck + Round - 1] : opening;
        }).ToArray();

        public List<string>[] Picks { get; } = [[], []];
        internal DraftSetup[]? Setups { get; set; }

        public HeroDraft(MatchRandom random)
        {
            foreach (var pool in _pools) random.Shuffle(pool);
        }
    }

    private string? DraftHero(int seat, JsonNode? choice)
    {
        if (_draft == null || Phase != "draft") return "wrong_phase";
        if (seat != Priority) return "wrong_player";
        if (choice is not JsonValue value || !value.TryGetValue<string>(out var hero)
            || !_draft.Offers.Contains(hero)) return "invalid_choice";

        _draft.Picks[seat].Add(hero);
        if (_draft.Picks[1 - seat].Count < _draft.Round)
            Priority = 1 - seat;
        else if (_draft.Round < HeroesPerDeck)
        {
            // A takes the first pick and battle initiative. B opens both later rounds.
            _draft.Round++;
            Priority = 1 - Initiative;
        }
        else
        {
            Phase = "draft_setup";
            _draft.Setups = _draft.Picks.Select(team => new DraftSetup([.. team], DefaultTowerSkill)).ToArray();
        }
        return null;
    }

    private string? ConfirmDraftSetup(int seat, JsonObject intent)
    {
        if (_draft?.Setups is not { } setups) return "wrong_phase";
        if (setups[seat].Confirmed) return "invalid_choice";
        if (intent["heroes"] is not JsonArray { Count: HeroesPerDeck } order) return "invalid_choice";
        var heroes = new string[HeroesPerDeck];
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] is not JsonValue id || !id.TryGetValue<string>(out var hero)
                || !_draft.Picks[seat].Contains(hero) || heroes.Contains(hero)) return "invalid_choice";
            heroes[i] = hero;
        }
        if (intent["towerSkill"] is not JsonValue key || !key.TryGetValue<string>(out var skill)
            || !TowerCosts.ContainsKey(skill)) return "invalid_skill";

        setups[seat] = new(heroes, skill, true);
        // Both seats may submit independently. Priority only schedules local play.
        if (!setups[1 - seat].Confirmed) Priority = 1 - seat;
        else
        {
            // Keep the seeded card pools and opening hands independent of both
            // the submission order and the selected hero order.
            DealDecks(DraftDeck(_draft.Picks[0]), DraftDeck(_draft.Picks[1]));
            _draft = null;
        }
        return null;
    }

    private string[] DraftDeck(List<string> heroes)
    {
        var deck = new List<string>(DeckSize);
        foreach (var hero in heroes)
        {
            var pool = ExclusiveCards(hero).SelectMany(id => Enumerable.Repeat(id, MaxCopies)).ToList();
            _rng.Shuffle(pool);
            deck.AddRange(pool.Take(CardsPerHero));
        }
        return deck.ToArray();
    }
}
