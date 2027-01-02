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
    internal bool OnBoardOrInReserve => Slot != null || Zone.EndsWith(":hand", StringComparison.Ordinal) ||
        Zone.EndsWith(":fountain", StringComparison.Ordinal);
    public int PlayOrder { get; set; }
    public int? RespawnAt { get; set; }
    public int SkillCooldown { get; set; }
    // A partial cooldown reduction can leave a skill used this round on 1.
    public bool SkillUsed { get; internal set; }
    public int PassiveCooldown { get; internal set; }
    // Refreshing a cooldown preserves both per-round limits and match counters.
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
    // Only active auras contribute to ArmorSpent. Keep each source's usage
    // even while out of range so stepping back cannot recharge it.
    private Dictionary<int, int>? _armorAuras;
    private int _activeAuraSpent;
    internal int PersonalArmorSpent => ArmorSpent - _activeAuraSpent;
    internal Dictionary<int, int>? SpentAuraArmor { get; set; }

    internal HashSet<UnitFlag> BaseFlags { get; private set; } = [];
    internal HashSet<UnitFlag> Flags { get; private set; } = [];
    internal List<Attached> Enchantments { get; private set; } = [];
    public bool IsStunned => Flags.Contains(UnitFlag.Stunned);
    public bool IsSilenced => Flags.Contains(UnitFlag.Silenced);
    public bool HasTaunt => Flags.Contains(UnitFlag.Taunt);
    public bool HasDivineShield => Flags.Contains(UnitFlag.DivineShield);
    public bool IsFeeble => Flags.Contains(UnitFlag.Feeble);
    public bool HasQuickstrike => Flags.Contains(UnitFlag.Quickstrike);
    internal int StrikePower(Entity target) => target.IsHero && Flags.Contains(UnitFlag.HeroCrit) ? Attack * 2 : Attack;
    internal bool CanStrike => Attack > 0 && !IsStunned;

    // Printed definitions are shared. Damage, spent auras, dispels and
    // temporary flags in one simulated line must not affect its siblings.
    internal Entity ForPreview()
    {
        var copy = (Entity)MemberwiseClone();
        copy.BaseFlags = new(BaseFlags);
        copy.Flags = new(Flags);
        copy.Enchantments = [.. Enchantments];
        if (_armorAuras != null) copy._armorAuras = new(_armorAuras);
        if (SpentAuraArmor != null) copy.SpentAuraArmor = new(SpentAuraArmor);
        return copy;
    }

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
        if (Definition?.Triggers is [{ MatchCounterStart: int start }]) PassiveUses = start;
        if (Definition != null) BaseFlags.UnionWith(Definition.Flags);
        RestorePersonalStats();
    }

    internal void PrepareForDeployment()
    {
        RespawnAt = null;
        // Only death grants a fresh life. Recall can bring a bounced hero
        // straight back with the same wounds and effects in the same round.
        if (!IsDead) return;
        Damage = Charges = 0;
        RefillArmor();
        Order = null;
        Enchantments.RemoveAll(effect => effect.Definition.Duration != "permanent");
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
        ArmorSpent = Math.Min(PersonalArmorSpent, Armor);
        _activeAuraSpent = 0;
        _armorAuras?.Clear();
    }

    internal void GrantAura(int source, Modifier bonus)
    {
        Grant(bonus);
        int armor = bonus.Stats.Armor;
        if (armor <= 0) return;
        _armorAuras ??= [];
        int previous = _armorAuras.GetValueOrDefault(source);
        _armorAuras[source] = previous + armor;
        int spent = Math.Clamp((SpentAuraArmor?.GetValueOrDefault(source) ?? 0) - previous, 0, armor);
        ArmorSpent += spent;
        _activeAuraSpent += spent;
    }

    internal void SpendArmor(int amount)
    {
        ArmorSpent += amount;
        if (_armorAuras is not { Count: > 0 }) return;
        // Use printed and enchanted armor first, then auras in board order.
        int personalLimit = Armor - _armorAuras.Values.Sum();
        int remaining = PersonalArmorSpent - personalLimit;
        if (remaining <= 0) return;
        SpentAuraArmor ??= [];
        foreach (var (source, armor) in _armorAuras)
        {
            int spent = SpentAuraArmor.GetValueOrDefault(source);
            if (spent >= armor) continue;
            int blocked = Math.Min(remaining, armor - spent);
            SpentAuraArmor[source] = spent + blocked;
            _activeAuraSpent += blocked;
            remaining -= blocked;
            if (remaining == 0) break;
        }
    }

    internal void RefillArmor()
    {
        ArmorSpent = _activeAuraSpent = 0;
        SpentAuraArmor = null;
    }

    internal void EndSilence()
    {
        // Feeble is intrinsic. Taunt, consumed shields and dispelled grants stay gone.
        if (BaseFlags.Remove(UnitFlag.Silenced) && Definition!.Flags.Contains(UnitFlag.Feeble))
            BaseFlags.Add(UnitFlag.Feeble);
    }

    private void Grant(Modifier bonus)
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
