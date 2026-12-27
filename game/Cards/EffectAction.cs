namespace Prismfront;

internal enum AmountSource { Literal, Strike, TriggerCount, TargetArmor, SacrificedAttack }

internal readonly record struct EffectAmount(int Literal, AmountSource Source = AmountSource.Literal)
{
    internal int Resolve(GameMatch game, EffectContext context) => Source switch
    {
        AmountSource.Literal => Literal,
        AmountSource.Strike => context.Hit!.Amount,
        AmountSource.TriggerCount => game.Entities[context.Source].PassiveUses,
        AmountSource.TargetArmor => game.Entities[context.Target!.Value].ArmorLeft,
        AmountSource.SacrificedAttack => context.SacrificedAttack!.Value,
        _ => throw new ArgumentOutOfRangeException()
    };
}

internal abstract record EffectAction
{
    internal sealed record SelectTarget(Selector From) : EffectAction;
    internal sealed record Sacrifice(bool Devour) : EffectAction;
    internal sealed record Support(string Color, EffectAction[] Actions) : EffectAction;
    internal sealed record When(Condition Condition, EffectAction[] Then, EffectAction[] Else) : EffectAction;

    internal sealed record Summon(Selector Player, string Card, int Count, string? Placement) : EffectAction;
    internal sealed record CopyHero : EffectAction;
    internal sealed record Drive(int Max, int Amount) : EffectAction;
    internal sealed record RapidDeploy(string Enchantment) : EffectAction;
    internal sealed record Charge(int Max) : EffectAction;
    internal sealed record Draw(Selector Player, int Count) : EffectAction;
    internal sealed record RestoreCrystals(int Amount) : EffectAction;
    internal sealed record Swap(Selector First, Selector Second) : EffectAction;
    internal sealed record Attack(Selector Attacker, Selector Defender, bool Duel) : EffectAction;
    internal sealed record StrikeUnits(Selector Attackers) : EffectAction;

    // Resolve the entire target set before applying the first change.
    internal abstract record Targeted(Selector Target) : EffectAction;
    internal sealed record RefreshSkill(Selector Target, int? Rounds) : Targeted(Target);
    internal sealed record Hit(Selector Target, EffectAmount Amount, bool Piercing) : Targeted(Target);
    internal sealed record MarkSlot(Selector Target, int Amount) : Targeted(Target);
    internal sealed record ChainHit(Selector Target, int Amount) : Targeted(Target);
    internal sealed record Recruit(Selector Target, Selector From) : Targeted(Target);
    internal sealed record RemoveCopy(Selector Target) : Targeted(Target);
    internal sealed record TransferDamage(Selector Target, int Amount) : Targeted(Target);
    internal sealed record Transform(Selector Target, string Card) : Targeted(Target);
    internal sealed record Heal(Selector Target, int Amount) : Targeted(Target);
    internal sealed record Destroy(Selector Target) : Targeted(Target);
    internal sealed record Bounce(Selector Target) : Targeted(Target);
    internal sealed record Buff(Selector Target, string Enchantment, bool IncludeEntering) : Targeted(Target);
    internal sealed record Silence(Selector Target) : Targeted(Target);
    internal sealed record SetFlag(Selector Target, UnitFlag Flag, bool Value) : Targeted(Target);
    internal sealed record SetDirection(Selector Target, int Direction) : Targeted(Target);
    internal sealed record Shift(Selector Target, int Delta) : Targeted(Target);
    internal sealed record MoveToFirstEmpty(Selector Target) : Targeted(Target);
    internal sealed record MoveToSlot(Selector Target) : Targeted(Target);
    internal sealed record MoveOpposite(Selector Target, Selector Of) : Targeted(Target);
}
