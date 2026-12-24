namespace Prismfront;

public sealed record MatchSettings(int BaseHp, int InitialBankSeconds, int RoundBonusSeconds,
    int ActionSeconds, int PreparationSeconds, int Slots = 9)
{
    public static readonly MatchSettings Standard = new(40, 150, 30, 60, 30);
}

// Serialized with the same property names as the PF1 rules block in a player view.
public sealed class MatchRules(string initiative = MatchRules.ActionOrder, MatchSettings? settings = null)
{
    private readonly MatchSettings _settings = settings ?? MatchSettings.Standard;
    public const string ActionOrder = "action_order";
    public BoardRules Board { get; } = new((settings ?? MatchSettings.Standard).Slots);
    public CrystalRules Crystals { get; } = new(Initial: 5, Growth: 1, CapMax: 10);
    public PassRules Pass { get; } = new(CombatAfterConsecutivePasses: 2);
    public string Initiative { get; } = initiative;
    public int BaseHp => _settings.BaseHp;
    public DeckRules Deck { get; } = new(GameMatch.DeckSize, GameMatch.MaxCopies,
        StartingHand: 3, DrawPerRound: 2, Fatigue: true);
    public IReadOnlyList<string> PlayerActions { get; } = ["play_card", "shift", "tower_skill", "use_skill"];
    public int PreparationSeconds => _settings.PreparationSeconds;
    public int ActionSeconds => _settings.ActionSeconds;
    public int InitialBankSeconds => _settings.InitialBankSeconds;
    public int RoundBonusSeconds => _settings.RoundBonusSeconds;
    public int ActionGraceSeconds => 5;
    public int ShortActionSeconds => 10;
    public int ReconnectSeconds => 90;
    public HeroRules Heroes { get; } = new(GameMatch.HeroesPerDeck, DeploySchedule: [2, 1], RespawnDelay: 1,
        AllowDuplicates: false, CardsPerHero: GameMatch.CardsPerHero,
        MinKindsPerHero: GameMatch.MinKindsPerHero, MaxKindsPerHero: GameMatch.MaxKindsPerHero);
}

public sealed record BoardRules(int Slots);
public sealed record CrystalRules(int Initial, int Growth, int CapMax)
{
    public int Capacity(int round) => Math.Min(CapMax, Initial + (round - 1) * Growth);
}
public sealed record PassRules(int CombatAfterConsecutivePasses);
public sealed record DeckRules(int Size, int MaxCopies, int StartingHand, int DrawPerRound, bool Fatigue);
public sealed record HeroRules(int PerDeck, IReadOnlyList<int> DeploySchedule, int RespawnDelay,
    bool AllowDuplicates, int CardsPerHero, int MinKindsPerHero, int MaxKindsPerHero);
