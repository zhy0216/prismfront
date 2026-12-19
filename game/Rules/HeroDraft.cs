using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private HeroDraft? _draft;

    // Only the current offer and completed picks are public. The three shuffled
    // pools keep even unclaimed heroes from coming back in a later round.
    private sealed class HeroDraft
    {
        private readonly List<string>[] _pools = ColorPresets.Select(color => HeroColors
            .Where(pair => pair.Value == color).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToList()).ToArray();

        public int Round { get; set; } = 1;
        public string[] Offers => _pools.Select(pool => pool[Round - 1]).ToArray();
        public List<string>[] Picks { get; } = [[], []];
        internal IEnumerable<string> Available => Offers.Where(id => Picks.All(team => !team.Contains(id)));

        public HeroDraft(MatchRandom random)
        {
            foreach (var pool in _pools) random.Shuffle(pool);
        }
    }

    private string? DraftHero(int seat, JsonNode? choice)
    {
        if (_draft == null) return "wrong_phase";
        if (seat != Priority) return "wrong_player";
        if (choice is not JsonValue value || !value.TryGetValue<string>(out var hero)
            || !_draft.Available.Contains(hero)) return "invalid_choice";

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
