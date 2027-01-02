using System.Text.Json.Serialization;

namespace Prismfront;

// Only unfinished decks need an explicit roster. A hero can have no cards yet.
// Omitting it for complete decks also keeps the legacy file hashes stable.
internal sealed record SavedDeck(string Name, string[] Cards, string TowerSkill = GameMatch.DefaultTowerSkill,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? DraftHeroes = null)
{
    public const int MaxNameLength = 16;
    [JsonIgnore] public bool Playable => DraftHeroes == null && Cards is { Length: GameMatch.DeckSize };
    [JsonIgnore] public string[] Heroes => DraftHeroes ?? GameMatch.DeckHeroes(Cards);

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.Any(char.IsControl)
            || name.EnumerateRunes().Count() > MaxNameLength)
            throw new InvalidDataException("牌组名称无效");
    }

    public SavedDeck Validated()
    {
        ValidateName(Name);
        if (DraftHeroes == null) GameMatch.ValidateDeck(Cards);
        else ValidateDraft(DraftHeroes);
        return this with { TowerSkill = GameMatch.DeckTowerSkill(TowerSkill) };
    }

    private void ValidateDraft(string[] heroes)
    {
        if (heroes.Length > GameMatch.HeroesPerDeck || heroes.Distinct().Count() != heroes.Length ||
            heroes.Any(id => string.IsNullOrWhiteSpace(id) || !GameMatch.HeroColors.ContainsKey(id)))
            throw new InvalidDataException("草稿中的英雄无效");
        if (Cards == null || Cards.Length >= GameMatch.DeckSize || Cards.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("草稿中的卡牌无效");
        var copies = Cards.CountBy(id => id).ToDictionary();
        var totals = heroes.Select(hero => GameMatch.ExclusiveCards(hero).Sum(copies.GetValueOrDefault)).ToArray();
        if (totals.Sum() != Cards.Length || totals.Any(n => n > GameMatch.CardsPerHero) ||
            copies.Values.Any(n => n > GameMatch.MaxCopies))
            throw new InvalidDataException("草稿包含不属于所选英雄的卡牌或超出张数上限");
    }
}

// The ID belongs to one save, including when retrying an interrupted upload.
internal sealed record DeckRevision(string Id, long SavedAt, SavedDeck Deck)
{
    public void ValidateMetadata()
    {
        if (!Guid.TryParseExact(Id, "N", out var id) || id == Guid.Empty || id.ToString("N") != Id
            || SavedAt <= 0 || SavedAt > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds() || Deck == null)
            throw new InvalidDataException("牌组版本无效");
    }

    public DeckRevision Validated()
    {
        ValidateMetadata();
        return this with { Deck = Deck.Validated() };
    }

    public bool SameContents(DeckRevision other) => SavedAt == other.SavedAt && Deck.Name == other.Deck.Name
        && Deck.TowerSkill == other.Deck.TowerSkill && Deck.Cards.SequenceEqual(other.Deck.Cards)
        && Deck.DraftHeroes.AsSpan().SequenceEqual(other.Deck.DraftHeroes);
}

internal sealed record DeckSyncPage(long Cursor, DeckRevision[] Revisions, bool More);
