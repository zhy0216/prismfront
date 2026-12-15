using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    public const string DefaultTowerSkill = "shift";
    internal static readonly IReadOnlyDictionary<string, int> TowerCosts = new Dictionary<string, int>
    {
        ["shift"] = 1, ["purify"] = 1, ["bounce"] = 2, ["recall"] = 5, ["initiative"] = 2, ["draw"] = 2
    };

    internal static string DeckTowerSkill(string? skill) => string.IsNullOrEmpty(skill) ? DefaultTowerSkill :
        TowerCosts.ContainsKey(skill) ? skill : throw new InvalidDataException("牌组包含未知塔技能");

    private int TowerCost(int seat) => TowerCosts[Players[seat].TowerSkill] + Players[seat].TowerUses;

    private static string TowerActionKind(string skill) => skill == "shift" ? "shift" : "tower_skill";

    private static bool UntargetedTowerSkill(string skill) => skill is "initiative" or "draw";

    private string? TowerSkillError(int seat, string skill, int cost)
    {
        if (Players[seat].Crystals < cost) return "not_enough_crystals";
        if (skill == "draw" && (ProjectedDeckCounts?[seat] ?? Zones[$"p{seat}:deck"].Count) == 0) return "empty_deck";
        return null;
    }

    // A tower action is atomic. Even a two-step choice (hero, destination) stays local
    // until the authority can validate both halves against the same board.
    private string? TowerTargetError(int seat, string skill, Entity? unit, int slot)
    {
        if (UntargetedTowerSkill(skill)) return null;
        if (unit == null) return "unknown_entity";
        if (skill == "recall")
        {
            if (!unit.IsHero || unit.Zone != $"p{seat}:fountain" || FutureDebut(unit))
                return "wrong_zone";
            if (slot < 0 || slot >= Slots[seat].Length) return "invalid_slot";
            return CanDeployAt(seat, slot) ? null : "slot_occupied";
        }
        if (unit.Slot == null || unit.IsDead) return "wrong_zone";
        if (skill == "purify") return CanPurify(unit, seat == unit.Owner) ? null : "no_target";
        if (unit.Owner != seat) return "wrong_zone";
        if (skill == "bounce") return null;
        if (unit.IsStunned) return "stunned";
        return slot < 0 || slot >= Slots[seat].Length || slot == unit.Slot ? "invalid_slot" : null;
    }

    private string? UseTowerSkill(int seat, JsonObject intent)
    {
        string kind = (string)intent["t"]!;
        string skill = Players[seat].TowerSkill;
        if (kind != TowerActionKind(skill)) return "invalid_skill";
        if (kind == "tower_skill" && (intent["skill"] is not JsonValue key ||
            !key.TryGetValue<string>(out var name) || name != skill)) return "invalid_skill";
        if (UntargetedTowerSkill(skill) && intent.ContainsKey("unit") ||
            skill is not ("shift" or "recall") && intent.ContainsKey("slot")) return "invalid_choice";
        int cost = TowerCost(seat);
        if (TowerSkillError(seat, skill, cost) is string error) return error;
        var target = ReadEntity(intent["unit"]);
        int slot = Number(intent["slot"]) ?? -1;
        if (TowerTargetError(seat, skill, target, slot) is string reason) return reason;

        TakeAction(seat, kind, cost, quick: skill == "initiative", towerSkill: skill);
        if (skill == "draw") Draw(seat);
        if (target == null) return null;
        int source = Players[seat].BaseId;
        switch (skill)
        {
            case "shift":
                if (Slots[seat][slot] is int other) Effects.Swap(target, Entities[other]);
                else Move(target.Id, "board", slot);
                break;
            case "purify":
                Purify(target, seat == target.Owner);
                EventLog.Add(new JsonObject { ["name"] = "purified", ["source"] = source, ["target"] = target.Id });
                break;
            case "bounce":
                Bounce(source, target);
                break;
            case "recall":
                DeployHero(target, slot);
                break;
        }
        ResolveDeaths();
        if (skill == "recall") Effects.TriggerEvent("hero_deployed");
        return null;
    }

    // Printed traits and continuously applied auras are not attached effects.
    private static bool Harmful(Attached effect)
    {
        var bonus = effect.Definition.Bonus;
        return bonus.Flags.Any(f => f is UnitFlag.Feeble or UnitFlag.Stunned or UnitFlag.Silenced)
            || bonus.Stats is { Attack: < 0 } or { Health: < 0 } or { Armor: < 0 };
    }

    private static bool CanPurify(Entity unit, bool friendly) =>
        friendly && (unit.BaseFlags.Contains(UnitFlag.Stunned) || unit.BaseFlags.Contains(UnitFlag.Silenced))
        || unit.Order is { } order && order.Forced == friendly && order.Direction != unit.BaseStats.Direction
        || unit.Enchantments.Any(effect => Harmful(effect) == friendly);

    private static void Purify(Entity unit, bool friendly)
    {
        unit.Enchantments.RemoveAll(effect => Harmful(effect) == friendly);
        if (unit.Order?.Forced == friendly) unit.Order = null;
        if (!friendly) return;
        unit.BaseFlags.Remove(UnitFlag.Stunned);
        if (unit.BaseFlags.Remove(UnitFlag.Silenced) && unit.Definition!.Flags.Contains(UnitFlag.Feeble))
            unit.BaseFlags.Add(UnitFlag.Feeble);
    }
}
