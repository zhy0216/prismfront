namespace Prismfront;

internal sealed record SavedDeck(string Name, string[] Cards, string TowerSkill = GameMatch.DefaultTowerSkill)
{
    public const int MaxNameLength = 16;

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.Any(char.IsControl)
            || name.EnumerateRunes().Count() > MaxNameLength)
            throw new InvalidDataException("牌组名称无效");
    }

    public SavedDeck Validated()
    {
        ValidateName(Name);
        GameMatch.ValidateDeck(Cards);
        return this with { TowerSkill = GameMatch.DeckTowerSkill(TowerSkill) };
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
        && Deck.TowerSkill == other.Deck.TowerSkill && Deck.Cards.SequenceEqual(other.Deck.Cards);
}

internal sealed record DeckSyncPage(long Cursor, DeckRevision[] Revisions, bool More);
