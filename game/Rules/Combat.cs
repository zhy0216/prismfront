using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    internal void ResolveRound()
    {
        var strikes = BeginCombat();
        if (Winner != null) return;

        Effects.ResolveStrikes(strikes);
        if (Winner != null) return;

        EndCombat();
        if (Winner != null) return;

        Phase = "round_end";
        Effects.Expire("end_of_round");
        EventLog.Add(new JsonObject { ["name"] = "round_ended", ["round"] = Round });
        Effects.TriggerEvent("round_ended");
    }

    // Also used by public forecasts. Stop before round-end cleanup and the next draw.
    private void EndCombat()
    {
        // Lifespan is intrinsic. A silenced echo still vanishes before the
        // post-combat abilities choose where to grow new units.
        foreach (var row in Slots)
            foreach (var id in row)
                if (id is int token && Entities[token].Definition!.Flags.Contains(UnitFlag.Fleeting))
                    Bounce(token, Entities[token]);
        Effects.Expire("end_of_combat");
        EventLog.Add(new JsonObject { ["name"] = "combat_ended", ["round"] = Round });
        Effects.TriggerEvent("combat_ended");
    }

    // Both the authoritative match and the preview resolve combat triggers before targeting.
    private List<Strike> BeginCombat()
    {
        Phase = "combat";
        EventLog.Add(new JsonObject { ["name"] = "combat_began", ["round"] = Round });
        Effects.TriggerEvent("combat_began");
        return Winner == null ? PlanStrikes() : [];
    }

    private List<Strike> PlanStrikes()
    {
        // Freeze targets and attack values before any hits, including lethal ones.
        var strikes = new List<Strike>();
        ReadOnlySpan<int> seats = [Initiative, 1 - Initiative];
        foreach (int seat in seats)
        {
            foreach (int? id in Slots[seat])
            {
                if (id is int unit && PlanStrike(unit, allowBase: true) is { } strike)
                    strikes.Add(strike);
            }
        }
        return strikes;
    }

    internal Strike? PlanStrike(int id, bool allowBase)
    {
        var attacker = Entities[id];
        if (attacker.Slot == null || !attacker.CanStrike) return null;
        var defender = Entities[CombatTarget(attacker)];
        if (defender.IsBase && !allowBase) return null;
        return new(id, defender.Id, attacker.StrikePower(defender));
    }

    internal int CombatTarget(Entity attacker)
    {
        int opponent = 1 - attacker.Owner;
        int origin = attacker.Slot!.Value;
        var enemies = Slots[opponent];

        return enemies.ElementAtOrDefault(origin + attacker.Direction)
            ?? enemies[origin] ?? Players[opponent].BaseId;
    }

    internal int ResolveDirection(Entity attacker, int direction) =>
        direction is -1 or 1 && attacker.Slot is int slot &&
        Slots[1 - attacker.Owner].ElementAtOrDefault(slot + direction) != null ? direction : 0;

    // Taunt issues one order to each current opponent. The flag remains available
    // to card effects, but never selects targets again when the board changes.
    internal void Taunt(Entity defender)
    {
        int slot = defender.Slot!.Value;
        var enemies = Slots[1 - defender.Owner];
        for (int i = Math.Max(0, slot - 1); i <= Math.Min(slot + 1, enemies.Length - 1); i++)
            if (enemies[i] is int id) Entities[id].Order = new(slot - i, "end_of_combat", Forced: true);
    }
}
