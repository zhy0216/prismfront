namespace Prismfront;

// Card counts can be adjusted in any order. Saves may be short, matches cannot.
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
    public bool Ready => Heroes.Count == GameMatch.HeroesPerDeck && CountError == null;
    public bool Changed => TowerSkill != _originalTowerSkill || CardsChanged;
    private bool CardsChanged => !Heroes.SequenceEqual(_originalHeroes) ||
        Heroes.SelectMany(GameMatch.ExclusiveCards).Any(id => Copies(id) != _initial.GetValueOrDefault(id));

    public DeckDraft(SavedDeck? source = null) : this(source?.Cards ?? [], source?.Heroes ?? [], source?.TowerSkill) { }

    public DeckDraft(string[] cards, string? towerSkill = null) : this(cards, GameMatch.DeckHeroes(cards), towerSkill) { }

    private DeckDraft(string[] cards, string[] heroes, string? towerSkill)
    {
        TowerSkill = _originalTowerSkill = GameMatch.DeckTowerSkill(towerSkill);
        _original = cards;
        _originalHeroes = heroes;
        Heroes.AddRange(_originalHeroes);
        _initial = _original.CountBy(id => id).ToDictionary();
        _copies = new(_initial);
        // Rejoining a previously emptied hero must not restore default cards.
        foreach (string id in heroes.SelectMany(GameMatch.ExclusiveCards)) _copies.TryAdd(id, 0);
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

    public (string Hero, string? Card, int Difference)? CountError
    {
        get
        {
            (string Hero, string? Card, int Difference)? shortage = null;
            foreach (string hero in Heroes)
            {
                int total = 0;
                foreach (string id in GameMatch.ExclusiveCards(hero))
                {
                    int count = Copies(id);
                    if (count > GameMatch.MaxCopies) return (hero, id, count - GameMatch.MaxCopies);
                    total += count;
                }
                int difference = total - GameMatch.CardsPerHero;
                if (difference > 0) return (hero, null, difference);
                if (difference < 0) shortage ??= (hero, null, difference);
            }
            return shortage;
        }
    }

    public bool CanAdjust(string hero, string id, int delta) =>
        Heroes.Contains(hero) && GameMatch.ExclusiveCards(hero).Contains(id) &&
        (delta == 1 || delta == -1 && Copies(id) > 0);

    public void Adjust(string hero, string id, int delta)
    {
        if (CanAdjust(hero, id, delta)) _copies[id] = Copies(id) + delta;
    }

    public bool CanExchange(string hero, string incoming, string outgoing) =>
        incoming != outgoing && CanAdjust(hero, outgoing, -1) && CanAdjust(hero, incoming, 1);

    public void Exchange(string hero, string incoming, string outgoing)
    {
        if (!CanExchange(hero, incoming, outgoing)) return;
        _copies[outgoing]--;
        _copies[incoming] = Copies(incoming) + 1;
    }

    private string[] Cards()
    {
        // An untouched save can have arbitrary interleaving. Preserve its seeded draws.
        if (!CardsChanged) return [.. _original];
        return Heroes.SelectMany(GameMatch.ExclusiveCards)
            .SelectMany(id => Enumerable.Repeat(id, Copies(id))).ToArray();
    }

    public SavedDeck Snapshot(string name)
    {
        if (Ready) return new(name, Build(), TowerSkill);
        if (CountError is { Difference: > 0 }) throw new InvalidDataException("牌组超出张数上限");
        return new(name, Cards(), TowerSkill, [.. Heroes]);
    }

    public string[] Build()
    {
        if (!Ready) throw new InvalidDataException("牌组的英雄人数或卡牌张数不符合构筑规则");
        var cards = Cards();
        GameMatch.ValidateDeck(cards);
        return cards;
    }
}
