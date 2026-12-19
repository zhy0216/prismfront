namespace Prismfront;

internal sealed record Attached(Enchantment Definition, int Source);
internal sealed record HeroCopy(int Number, UnitStats Stats);
internal readonly record struct AttackOrder(int Direction, string Duration, bool Forced = false);

public sealed class Entity
{
    public int Id { get; }
    public int Owner { get; internal set; }
    public string CardId { get; }
    internal CardDefinition? Definition { get; }
    internal HeroCopy? Copy { get; }
    internal int CopiesCreated { get; set; }
    public bool IsBase => Definition == null;
    public bool IsHero => Definition?.Kind == "hero";
    public int Cost => Definition?.Cost ?? 0;
    public string Zone { get; set; }
    public int? Slot { get; set; }
    public int PlayOrder { get; set; }
    public int? RespawnAt { get; set; }
    public int SkillCooldown { get; set; }
    // A partial cooldown reduction can leave a skill used this round on 1.
    public bool SkillUsed { get; internal set; }
    // These clocks belong to the hero, independent of active-skill refreshes.
    public int PassiveCooldown { get; internal set; }
    public int PassiveUses { get; internal set; }
    public int Charges { get; internal set; }
    internal string? DeploymentBuff { get; set; }

    public UnitStats BaseStats { get; internal set; }
    private UnitStats _effective;
    public int Attack => _effective.Attack;
    // All temporary orders share one slot. Even a frontal order overrides a printed diagonal.
    internal AttackOrder? Order { get; set; }
    public int Direction => Order?.Direction ?? BaseStats.Direction;
    public int MaxHealth => _effective.Health;
    public int Damage { get; set; }
    public int CurrentHealth => MaxHealth - Damage;
    public bool IsDead => CurrentHealth <= 0;
    public int Armor => _effective.Armor;
    public int ArmorSpent { get; set; }
    public int ArmorLeft => Math.Max(0, Armor - ArmorSpent);

    internal HashSet<UnitFlag> BaseFlags { get; } = [];
    internal HashSet<UnitFlag> Flags { get; } = [];
    internal List<Attached> Enchantments { get; } = [];
    public bool IsStunned => Flags.Contains(UnitFlag.Stunned);
    public bool IsSilenced => Flags.Contains(UnitFlag.Silenced);
    public bool HasTaunt => Flags.Contains(UnitFlag.Taunt);
    public bool HasDivineShield => Flags.Contains(UnitFlag.DivineShield);
    public bool IsFeeble => Flags.Contains(UnitFlag.Feeble);
    public bool HasQuickstrike => Flags.Contains(UnitFlag.Quickstrike);
    internal int StrikePower(Entity target) => target.IsHero && Flags.Contains(UnitFlag.HeroCrit) ? Attack * 2 : Attack;
    internal bool CanStrike => Attack > 0 && !IsStunned;

    internal Entity(int id, string cardId, int owner, string zone, int baseHp, HeroCopy? copy = null)
    {
        Id = id;
        CardId = cardId;
        Owner = owner;
        Zone = zone;
        Definition = cardId == "__base" ? null : GameMatch.Definitions[cardId];
        Copy = copy;
        // The copied numbers are this hero's printed stats, including on redeployment.
        // Keep the original card ID for color and targeting, without inheriting skills.
        if (copy != null)
            Definition = Definition! with
            {
                Stats = copy.Stats, Flags = [], Active = null, Triggers = [], Auras = [], Intercepts = []
            };
        BaseStats = Definition?.Stats ?? new UnitStats(0, baseHp, 0, 0);
        if (Definition != null) BaseFlags.UnionWith(Definition.Flags);
        RestorePersonalStats();
    }

    internal void ResetForReturn()
    {
        // The hero's skill clock continues through both death and bounce.
        RespawnAt = null;
        Damage = ArmorSpent = Charges = 0;
        Order = null;
        if (IsHero) Enchantments.RemoveAll(effect => effect.Definition.Duration != "permanent");
        else Enchantments.Clear();
        BaseStats = Definition!.Stats;
        BaseFlags.Clear();
        BaseFlags.UnionWith(Definition.Flags);
        RestorePersonalStats();
    }

    internal void RestorePersonalStats()
    {
        _effective = BaseStats;
        Flags.Clear();
        Flags.UnionWith(BaseFlags);
        foreach (var attached in Enchantments) Grant(attached.Definition.Bonus);
    }

    internal void EndSilence()
    {
        // Feeble is intrinsic. Taunt, consumed shields and dispelled grants stay gone.
        if (BaseFlags.Remove(UnitFlag.Silenced) && Definition!.Flags.Contains(UnitFlag.Feeble))
            BaseFlags.Add(UnitFlag.Feeble);
    }

    internal void Grant(Modifier bonus)
    {
        _effective += bonus.Stats;
        Flags.UnionWith(bonus.Flags);
    }

    // Invalidate even an order temporarily covered by a taunt. A replacement in
    // the same slot must not become the target when the taunt expires.
    internal void ClearAim(int? direction = null)
    {
        if (direction == null || BaseStats.Direction == direction)
            BaseStats = BaseStats with { Direction = 0 };
        if (direction == null) Order = null;
        else if (Order is { } order && order.Direction == direction)
            Order = order with { Direction = 0 };
    }
}
