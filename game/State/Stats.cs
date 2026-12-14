namespace Prismfront;

// The same four numbers describe a printed unit and a modifier. Only the
// effective total includes enchantments and positional auras.
public readonly record struct UnitStats(int Attack, int Health, int Armor, int Direction)
{
    public static UnitStats operator +(UnitStats stats, UnitStats bonus) => new(
        stats.Attack + bonus.Attack, stats.Health + bonus.Health,
        stats.Armor + bonus.Armor, stats.Direction + bonus.Direction);
}

public enum UnitFlag { Stunned, Silenced, DivineShield, Taunt, Feeble }

// These names belong to both the PF1 card format and the public match protocol.
internal static class UnitFlags
{
    internal static UnitFlag Parse(string name) => name switch
    {
        "stunned" => UnitFlag.Stunned,
        "silenced" => UnitFlag.Silenced,
        "divine_shield" => UnitFlag.DivineShield,
        "taunt" => UnitFlag.Taunt,
        "feeble" => UnitFlag.Feeble,
        _ => throw new InvalidDataException($"Unknown PF1 flag {name}")
    };

    internal static string Name(this UnitFlag flag) => flag switch
    {
        UnitFlag.Stunned => "stunned",
        UnitFlag.Silenced => "silenced",
        UnitFlag.DivineShield => "divine_shield",
        UnitFlag.Taunt => "taunt",
        UnitFlag.Feeble => "feeble",
        _ => throw new ArgumentOutOfRangeException(nameof(flag))
    };
}
