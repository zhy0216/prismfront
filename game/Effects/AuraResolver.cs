using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    // A round spell applies once per entity, even if it changes control or returns to play.
    internal void OnMinionEntered(Entity unit)
    {
        if (game.Players[unit.Owner].RoundBuffs is not { } grants) return;
        foreach (var grant in grants)
            if (grant.Recipients.Add(unit.Id))
                Attach(grant.Source, unit, GameMatch.EnchantmentDefinitions[grant.Enchantment]);
    }

    private void Attach(int source, Entity unit, Enchantment enchantment)
    {
        // A queued reaction cannot grant a fallen attacker a growth bonus.
        if (unit.Slot == null) return;
        // An order replaces any previous one, including a taunt. An empty
        // diagonal still gives a frontal order but needs no diagonal badge.
        if (enchantment.SetsDirection)
        {
            int direction = game.ResolveDirection(unit, enchantment.Bonus.Stats.Direction);
            unit.Order = new(direction, enchantment.Duration);
            if (direction == 0) return;
        }
        else unit.Enchantments.Add(new(enchantment, source));
        if (enchantment.Bonus.Flags.Contains(UnitFlag.Taunt)) game.Taunt(unit);
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "buffed", ["source"] = source, ["target"] = unit.Id, ["ench"] = enchantment.Id
        });
    }

    private void SetFlag(int source, Entity unit, UnitFlag flag, bool value)
    {
        if (!value)
        {
            unit.BaseFlags.Remove(flag);
            unit.Flags.Remove(flag);
            // Consuming a shield also consumes its grant, so a refresh cannot restore it.
            unit.Enchantments.RemoveAll(attached => attached.Definition.Bonus.Flags.Contains(flag));
            return;
        }
        unit.BaseFlags.Add(flag);
        bool newlyApplied = unit.Flags.Add(flag);
        if (newlyApplied && flag == UnitFlag.Stunned)
        {
            game.EventLog.Add(new JsonObject { ["name"] = "stunned", ["source"] = source, ["target"] = unit.Id });
            TriggerEvent("stunned", unit.Id);
        }
    }

    public void RefreshStats()
    {
        // Restore personal effects on every unit before any positional bonus is evaluated.
        foreach (var unit in game.Entities.Values)
        {
            unit.RestoreBaseStats();
            foreach (var attached in unit.Enchantments) unit.Grant(attached.Definition.Bonus);
        }

        foreach (var row in game.Slots)
            foreach (var id in row)
                if (id is int source) ApplyAuras(game.Entities[source]);

        // Losing an armor grant must not consume a future grant in advance.
        foreach (var unit in game.Entities.Values)
            unit.ArmorSpent = Math.Min(unit.ArmorSpent, unit.Armor);
    }

    private void ApplyAuras(Entity source)
    {
        if (source.IsSilenced || source.Definition == null) return;
        foreach (var aura in source.Definition.Auras)
            foreach (int id in Select(new(source.Id), aura.Affects))
                game.Entities[id].Grant(aura.Bonus);
    }

    public void Expire(string duration)
    {
        if (duration == "end_of_round")
            foreach (var player in game.Players) player.RoundBuffs = null;
        foreach (var unit in game.Entities.Values)
        {
            if (duration == "end_of_combat")
            {
                unit.BaseFlags.Remove(UnitFlag.Stunned);
                if (unit.Slot != null) unit.BaseFlags.Remove(UnitFlag.Taunt);
            }
            if (unit.Order?.Duration == duration) unit.Order = null;
            unit.Enchantments.RemoveAll(attached => attached.Definition.Duration == duration);
        }
        RefreshStats();
    }
}
