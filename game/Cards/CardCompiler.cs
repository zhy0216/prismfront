using System.Text.Json;

namespace Prismfront;

/// <summary>Translate the verified PF1 bundle once, before any matches start.</summary>
internal static partial class CardCompiler
{
    private static string Text(JsonElement node, string key) => node.GetProperty(key).GetString()!;
    private static string? OptionalText(JsonElement node, string key) =>
        node.TryGetProperty(key, out var value) ? value.GetString() : null;
    private static int? OptionalInt(JsonElement node, string key) =>
        node.TryGetProperty(key, out var value) ? value.GetInt32() : null;
    private static bool? OptionalBool(JsonElement node, string key) =>
        node.TryGetProperty(key, out var value) ? value.GetBoolean() : null;

    private static T[] ReadList<T>(JsonElement node, string key, Func<JsonElement, T> read) =>
        node.TryGetProperty(key, out var list) ? list.EnumerateArray().Select(read).ToArray() : [];

    private static UnitFlag[] ReadFlags(JsonElement node) =>
        ReadList(node, "flags", item => UnitFlags.Parse(item.GetString()!));

    private static UnitStats ReadStats(JsonElement node, string key)
    {
        if (!node.TryGetProperty(key, out var stats)) return default;
        return new(OptionalInt(stats, "atk") ?? 0, OptionalInt(stats, "health") ?? 0,
            OptionalInt(stats, "armor") ?? 0, OptionalInt(stats, "direction") ?? 0);
    }

    private static Modifier ReadModifier(JsonElement node) => new(ReadStats(node, "mods"), ReadFlags(node));

    internal static Enchantment ReadEnchantment(JsonElement node) =>
        new(Text(node, "id"), Text(node, "duration"), ReadModifier(node),
            node.TryGetProperty("mods", out var mods) && mods.TryGetProperty("direction", out _),
            OptionalBool(node, "inheritOnTransform") ?? false, OptionalInt(node, "retaliation") ?? 0);

    internal static CardDefinition ReadCard(JsonElement card)
    {
        var data = card.GetProperty("data");
        var script = card.GetProperty("script");
        // Heroes contribute only their passive while on the board.
        var inPlay = script.TryGetProperty("passive", out var passive) ? passive : script;
        return new(
            Kind: Text(data, "kind"),
            Colors: ReadList(data, "colors", color => color.GetString()!),
            Cost: OptionalInt(data, "cost"),
            Quick: OptionalBool(data, "quick") ?? false,
            Stats: ReadStats(data, "tags"),
            Flags: ReadFlags(data),
            Play: ReadPlay(script),
            Active: script.TryGetProperty("active", out var skill) ? ReadSkill(skill) : null,
            Triggers: ReadList(inPlay, "triggers", rule =>
                new Trigger(Text(rule, "on"), ReadFilter(rule), ReadActions(rule, "do"),
                    OptionalInt(rule, "cooldown") ?? 0, OptionalInt(rule, "limit") ?? 0,
                    OptionalText(rule, "counter") == "match" ? OptionalInt(rule, "counterStart") ?? 0 : null)),
            Auras: ReadList(inPlay, "auras", rule =>
                new Aura(ReadSelector(rule.GetProperty("affects")), ReadModifier(rule))),
            Intercepts: ReadList(inPlay, "intercepts", ReadInterceptor));
    }

    private static Interceptor ReadInterceptor(JsonElement rule)
    {
        if (Text(rule, "intercept") != "act.hit" || Text(rule.GetProperty("effect"), "kind") != "cancel")
            throw new InvalidDataException($"Unknown PF1 interceptor {rule}");
        return new(ReadFilter(rule), ReadActions(rule, "then"));
    }

    private static ActiveSkill ReadSkill(JsonElement skill) =>
        new(skill.GetProperty("cost").GetInt32(), skill.GetProperty("cooldown").GetInt32(),
            OptionalBool(skill, "quick") ?? false, ReadPlay(skill));

    private static PlayScript ReadPlay(JsonElement script)
    {
        // A group spell repeats the entire selector as its first action's target.
        // Compare the raw expressions before compiling their nested arrays.
        bool targeted = script.TryGetProperty("target", out var target);
        bool group = targeted && script.GetProperty("play")[0].TryGetProperty("target", out var first)
            && JsonElement.DeepEquals(first, target);
        return new(targeted ? ReadSelector(target) : null, group, ReadActions(script, "play"),
            ReadList(script, "chooseOne", option => new Branch(Text(option, "id"), ReadActions(option, "play"))));
    }

    private static EffectAmount ReadAmount(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Number) return new(node.GetInt32());
        return Text(node, "op") switch
        {
            "num.field" when Text(node, "field") == "amount" => new(0, AmountSource.Strike),
            "num.trigger_count" => new(0, AmountSource.TriggerCount),
            "num.target_armor" => new(0, AmountSource.TargetArmor),
            "num.sacrificed_attack" => new(0, AmountSource.SacrificedAttack),
            _ => throw new InvalidDataException($"Unknown PF1 number {node}")
        };
    }

    private static EffectAction[] ReadActions(JsonElement node, string key) => ReadList(node, key, ReadAction);

    private static EffectAction ReadAction(JsonElement node)
    {
        Selector Subject(string key = "target") => ReadSelector(node.GetProperty(key));
        int Number(string key) => node.GetProperty(key).GetInt32();

        return Text(node, "op") switch
        {
            "act.select_target" => new EffectAction.SelectTarget(Subject("from")),
            "act.sacrifice" => new EffectAction.Sacrifice(Devour: false),
            "act.devour" => new EffectAction.Sacrifice(Devour: true),
            "act.support" => new EffectAction.Support(Text(node, "color"), ReadActions(node, "do")),
            "act.when" => new EffectAction.When(ReadCondition(node.GetProperty("cond")),
                ReadActions(node, "then"), ReadActions(node, "else")),
            "act.summon" => new EffectAction.Summon(Subject("player"), Text(node, "card"), Number("count"),
                OptionalText(node, "placement")),
            "act.copy_hero" => new EffectAction.CopyHero(),
            "act.drive" => new EffectAction.Drive(Number("max"), Number("amount")),
            "act.mark_slot" => new EffectAction.MarkSlot(Subject(), Number("amount")),
            "act.rapid_deploy" => new EffectAction.RapidDeploy(Text(node, "ench")),
            "act.charge" => new EffectAction.Charge(Number("max")),
            "act.chain_hit" => new EffectAction.ChainHit(Subject(), Number("amount")),
            "act.recruit" => new EffectAction.Recruit(Subject(), Subject("from")),
            "act.remove_copy" => new EffectAction.RemoveCopy(Subject()),
            "act.transfer_damage" => new EffectAction.TransferDamage(Subject(), Number("amount")),
            "act.transform" => new EffectAction.Transform(Subject(), Text(node, "card")),
            "act.draw" => new EffectAction.Draw(Subject("player"), OptionalInt(node, "count") ?? 1),
            "act.restore_crystals" => new EffectAction.RestoreCrystals(Number("amount")),
            "act.swap" => new EffectAction.Swap(Subject("a"), Subject("b")),
            "act.strike" => new EffectAction.Attack(Subject("attacker"), Subject(), Duel: false),
            "act.strike_units" => new EffectAction.StrikeUnits(Subject()),
            "act.duel" => new EffectAction.Attack(Subject("attacker"), Subject(), Duel: true),
            "act.refresh_skill" => new EffectAction.RefreshSkill(Subject(), OptionalInt(node, "amount")),
            "act.hit" => new EffectAction.Hit(Subject(), ReadAmount(node.GetProperty("amount")),
                OptionalBool(node, "piercing") ?? false),
            "act.heal" => new EffectAction.Heal(Subject(), Number("amount")),
            "act.destroy" => new EffectAction.Destroy(Subject()),
            "act.bounce" => new EffectAction.Bounce(Subject()),
            "act.buff" => new EffectAction.Buff(Subject(), Text(node, "ench"), OptionalBool(node, "includeEntering") ?? false),
            "act.silence" => new EffectAction.Silence(Subject()),
            "act.set_flag" => new EffectAction.SetFlag(Subject(), UnitFlags.Parse(Text(node, "flag")),
                node.GetProperty("value").GetBoolean()),
            "act.set_tag" when Text(node, "tag") == "direction" => new EffectAction.SetDirection(Subject(), Number("value")),
            "act.shift" => new EffectAction.Shift(Subject(), Number("delta")),
            "act.move_to" when Text(node.GetProperty("to"), "op") == "slot.first_empty" =>
                new EffectAction.MoveToFirstEmpty(Subject()),
            "act.move_to" when Text(node.GetProperty("to"), "op") == "slot.chosen" =>
                new EffectAction.MoveToSlot(Subject()),
            "act.move_to" when Text(node.GetProperty("to"), "op") == "slot.opposite" =>
                new EffectAction.MoveOpposite(Subject(), ReadSelector(node.GetProperty("to").GetProperty("of"))),
            var op => throw new InvalidDataException($"Unknown PF1 action {op}")
        };
    }
}
