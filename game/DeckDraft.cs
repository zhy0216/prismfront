namespace Prismfront;

// A hero may be temporarily short of ten cards while editing. Only complete
// drafts can cross the boundary into saves, matches and recordings.
internal sealed class DeckDraft
{
    private readonly string[] _original, _originalHeroes;
    private readonly string _originalTowerSkill;
    private readonly Dictionary<string, int> _initial, _copies;
    public string TowerSkill { get; set; }
    public List<string> Heroes { get; } = [];
    public int Copies(string id) => _copies.GetValueOrDefault(id);
    public int SuggestedCopies(string hero, string id) => GameMatch.ExclusiveCards(hero).Any(_copies.ContainsKey)
        ? Copies(id) : GameMatch.DefaultHeroCards(hero).Count(key => key == id);
    public int Total(string hero) => GameMatch.ExclusiveCards(hero).Sum(Copies);
    public bool Ready => Heroes.Count == GameMatch.HeroesPerDeck && Heroes.All(h => Total(h) == GameMatch.CardsPerHero);
    public bool Changed => TowerSkill != _originalTowerSkill || CardsChanged;
    private bool CardsChanged => !Heroes.SequenceEqual(_originalHeroes) ||
        Heroes.SelectMany(GameMatch.ExclusiveCards).Any(id => Copies(id) != _initial.GetValueOrDefault(id));

    public DeckDraft(string[]? source = null, string? towerSkill = null)
    {
        TowerSkill = _originalTowerSkill = GameMatch.DeckTowerSkill(towerSkill);
        _original = source ?? [];
        _originalHeroes = source == null ? [] : GameMatch.DeckHeroes(source);
        Heroes.AddRange(_originalHeroes);
        _initial = _original.CountBy(id => id).ToDictionary();
        _copies = new(_initial);
    }

    public bool ChangeHero(int index, string? hero)
    {
        if (index < 0 || index > Heroes.Count || index >= GameMatch.HeroesPerDeck) return false;
        if (hero == null)
        {
            if (index == Heroes.Count) return false;
            Heroes.RemoveAt(index);
        }
        else
        {
            if (!GameMatch.HeroColors.ContainsKey(hero)) return false;
            int from = Heroes.IndexOf(hero);
            if (from >= 0)
            {
                if (index == from || index == Heroes.Count) return false;
                (Heroes[index], Heroes[from]) = (Heroes[from], Heroes[index]);
                return true;
            }
            if (index == Heroes.Count) Heroes.Add(hero);
            else Heroes[index] = hero;
            // Remember the player's edits if they try another hero and switch back.
            if (!GameMatch.ExclusiveCards(hero).Any(_copies.ContainsKey)) Reset(hero);
        }
        return true;
    }

    public void Reset(string hero)
    {
        foreach (var id in GameMatch.ExclusiveCards(hero)) _copies[id] = 0;
        foreach (var id in GameMatch.DefaultHeroCards(hero)) _copies[id]++;
    }

    public bool CanAdjust(string hero, string id, int delta) =>
        Heroes.Contains(hero) && GameMatch.ExclusiveCards(hero).Contains(id) && delta switch
        {
            -1 => Copies(id) > 0,
            1 => Copies(id) < GameMatch.MaxCopies && Total(hero) < GameMatch.CardsPerHero,
            _ => false
        };

    public void Adjust(string hero, string id, int delta)
    {
        if (CanAdjust(hero, id, delta)) _copies[id] = Copies(id) + delta;
    }

    public bool CanExchange(string hero, string incoming, string outgoing) =>
        incoming != outgoing && CanAdjust(hero, outgoing, -1) &&
        GameMatch.ExclusiveCards(hero).Contains(incoming) && Copies(incoming) < GameMatch.MaxCopies;

    public void Exchange(string hero, string incoming, string outgoing)
    {
        if (!CanExchange(hero, incoming, outgoing)) return;
        _copies[outgoing]--;
        _copies[incoming] = Copies(incoming) + 1;
    }

    public string[] Build()
    {
        if (!Ready) throw new InvalidDataException("请为每位英雄配满专属卡");
        // An untouched save can have arbitrary interleaving. Preserve its seeded draws.
        if (!CardsChanged) return [.. _original];
        var cards = Heroes.SelectMany(GameMatch.ExclusiveCards)
            .SelectMany(id => Enumerable.Repeat(id, Copies(id))).ToArray();
        GameMatch.ValidateDeck(cards);
        return cards;
    }
}
