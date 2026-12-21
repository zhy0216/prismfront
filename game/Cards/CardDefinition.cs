namespace Prismfront;

// Shared by all matches. A card's printed values and scripts never contain
// choices, cooldowns, damage or other state from an individual match.
internal sealed record CardDefinition(
    string Kind, string[] Colors, int? Cost, bool Quick, UnitStats Stats, UnitFlag[] Flags,
    PlayScript Play, ActiveSkill? Active, Trigger[] Triggers, Aura[] Auras, Interceptor[] Intercepts);

internal sealed record ActiveSkill(int Cost, int Cooldown, bool Quick, PlayScript Play);
internal sealed record PlayScript(Selector? Target, bool IsGroup, EffectAction[] Actions, Branch[] Branches)
{
    internal bool SelectsTarget => Target != null && !IsGroup;
    internal bool SelectsSlot => Actions is [EffectAction.Summon { Placement: "chosen" }, ..];
    internal bool RequiresChoice => SelectsTarget || SelectsSlot || Branches.Length > 0;
}
internal sealed record Branch(string Id, EffectAction[] Actions);
internal sealed record Trigger(string On, TriggerFilter Filter, EffectAction[] Actions, int Cooldown, int Limit, bool CountForMatch);
internal sealed record Interceptor(TriggerFilter Filter, EffectAction[] Then);
internal sealed record Aura(Selector Affects, Modifier Bonus);
internal sealed record Modifier(UnitStats Stats, UnitFlag[] Flags);
internal sealed record Enchantment(string Id, string Duration, Modifier Bonus, bool SetsDirection, bool InheritOnTransform,
    int Retaliation)
{
    internal EffectAction[] OnStruck { get; } = Retaliation > 0
        ? [new EffectAction.Hit(new Selector.Event(EventField.Source), new(Retaliation), Piercing: false)] : [];
    internal bool Harmful => Bonus.Flags.Any(f => f is UnitFlag.Feeble or UnitFlag.Stunned or UnitFlag.Silenced)
        || Bonus.Stats is { Attack: < 0 } or { Health: < 0 } or { Armor: < 0 };
}
