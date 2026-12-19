using System.Text.Json;

namespace Prismfront;

internal enum EventField { Source, Target }
internal enum TargetSide { Friendly, Enemy, Both }

internal abstract record Selector
{
    internal sealed record Self : Selector;
    internal sealed record Controller : Selector;
    internal sealed record Target : Selector;
    internal sealed record Chosen : Selector;
    internal sealed record CombatTarget : Selector;
    internal sealed record Event(EventField Field) : Selector;
    internal sealed record Zones(TargetSide Side, string[] Names) : Selector;
    internal sealed record Minus(Selector From, Selector Exclude) : Selector;
    internal sealed record Adjacent(Selector From) : Selector;
    internal sealed record Opposite(Selector From, bool FallbackBase) : Selector;
    internal sealed record Filter(Selector From, string? Kind, string? Card, int? MaxCost,
        bool? Diagonal, bool? Blocked, bool? Damaged, bool? Copy, UnitFlag? HasFlag, UnitFlag? WithoutFlag) : Selector;
}

internal abstract record Condition
{
    internal sealed record And(Condition[] Parts) : Condition;
    internal sealed record Or(Condition[] Parts) : Condition;
    internal sealed record GreaterThan(EffectAmount Left, EffectAmount Right) : Condition;
    internal sealed record Exists(Selector Of) : Condition;
    internal sealed record HasFlag(Selector Of, UnitFlag Flag) : Condition;
    internal sealed record IsKind(Selector Of, string Kind) : Condition;
}

internal sealed record TriggerFilter((EventField Field, Selector Allowed)[] Fields, Condition? Condition);

internal static partial class CardCompiler
{
    internal static Selector ReadSelector(JsonElement node)
    {
        Selector From() => ReadSelector(node.GetProperty("of"));
        UnitFlag? Flag(string key) => OptionalText(node, key) is string flag ? UnitFlags.Parse(flag) : null;

        return Text(node, "op") switch
        {
            "sel.self" => new Selector.Self(),
            "sel.controller" => new Selector.Controller(),
            "sel.target" => new Selector.Target(),
            "sel.chosen" => new Selector.Chosen(),
            "sel.combat_target" => new Selector.CombatTarget(),
            "sel.event" => new Selector.Event(ReadEventField(Text(node, "field"))),
            "sel.zone" => ReadZones(node),
            "sel.minus" => new Selector.Minus(From(), ReadSelector(node.GetProperty("exclude"))),
            "sel.adjacent" => new Selector.Adjacent(From()),
            "sel.opposite" => new Selector.Opposite(From(), OptionalBool(node, "fallbackBase") ?? false),
            "sel.filter" => new Selector.Filter(From(),
                OptionalText(node, "kind"), OptionalText(node, "card"), OptionalInt(node, "maxCost"),
                OptionalBool(node, "diagonal"), OptionalBool(node, "blocked"), OptionalBool(node, "damaged"),
                OptionalBool(node, "copy"), Flag("hasFlag"), Flag("withoutFlag")),
            var op => throw new InvalidDataException($"Unknown PF1 selector {op}")
        };
    }

    private static Selector.Zones ReadZones(JsonElement node)
    {
        var side = Text(node, "side") switch
        {
            "friendly" => TargetSide.Friendly,
            "enemy" => TargetSide.Enemy,
            "both" => TargetSide.Both,
            var name => throw new InvalidDataException($"Unknown PF1 side {name}")
        };
        var zone = node.GetProperty("zone");
        return new(side, zone.ValueKind == JsonValueKind.Array
            ? zone.EnumerateArray().Select(item => item.GetString()!).ToArray()
            : [zone.GetString()!]);
    }

    internal static Condition ReadCondition(JsonElement node)
    {
        Condition[] Parts() => node.GetProperty("of").EnumerateArray().Select(ReadCondition).ToArray();
        Selector Of() => ReadSelector(node.GetProperty("of"));

        return Text(node, "op") switch
        {
            "cond.and" => new Condition.And(Parts()),
            "cond.or" => new Condition.Or(Parts()),
            "cond.gt" => new Condition.GreaterThan(ReadAmount(node.GetProperty("l")), ReadAmount(node.GetProperty("r"))),
            "cond.exists" => new Condition.Exists(Of()),
            "cond.has_flag" => new Condition.HasFlag(Of(), UnitFlags.Parse(Text(node, "flag"))),
            "cond.is_kind" => new Condition.IsKind(Of(), Text(node, "kind")),
            var op => throw new InvalidDataException($"Unknown PF1 condition {op}")
        };
    }

    internal static TriggerFilter ReadFilter(JsonElement rule) => new(
        rule.TryGetProperty("filter", out var filter)
            ? filter.EnumerateObject().Select(field => (ReadEventField(field.Name), ReadSelector(field.Value))).ToArray()
            : [],
        rule.TryGetProperty("cond", out var condition) ? ReadCondition(condition) : null);

    private static EventField ReadEventField(string name) => name switch
    {
        "source" => EventField.Source,
        "target" => EventField.Target,
        _ => throw new InvalidDataException($"Unknown PF1 event field {name}")
    };
}
