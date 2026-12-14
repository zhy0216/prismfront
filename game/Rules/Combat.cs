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

        Effects.Expire("end_of_combat");
        EventLog.Add(new JsonObject { ["name"] = "combat_ended", ["round"] = Round });
        Phase = "round_end";
        Effects.TriggerEvent("combat_ended");
        if (Winner != null) return;

        Effects.Expire("end_of_round");
        EventLog.Add(new JsonObject { ["name"] = "round_ended", ["round"] = Round });
        Effects.TriggerEvent("round_ended");
    }

    // Both the authoritative match and the preview must include combat-start summons.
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
                if (id == null) continue;
                var attacker = Entities[id.Value];
                if (attacker.CanStrike)
                    strikes.Add(new(attacker.Id, CombatTarget(attacker), attacker.Attack));
            }
        }
        return strikes;
    }

    private int CombatTarget(Entity attacker)
    {
        int opponent = 1 - attacker.Owner;
        int origin = attacker.Slot!.Value;
        var enemies = Slots[opponent];

        // Taunt changes this combat's aim only. Prefer the opposite slot, then left, then right.
        ReadOnlySpan<int> offsets = [0, -1, 1];
        foreach (int offset in offsets)
            if (enemies.ElementAtOrDefault(origin + offset) is int id && Entities[id].HasTaunt)
                return id;

        return enemies.ElementAtOrDefault(origin + attacker.Direction) ?? Players[opponent].BaseId;
    }
}
