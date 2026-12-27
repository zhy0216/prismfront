using System.Text.Json.Nodes;

namespace Prismfront;

// A cast binds to a public lane, independent of the caster and the original occupant.
internal sealed record StarMark(int Source, int Owner, int Slot, int Amount);

public sealed partial class GameMatch
{
    private List<StarMark>? _stars;

    internal void MarkSlot(int source, Entity target, int amount)
    {
        var mark = new StarMark(source, Entities[source].Owner, target.Slot!.Value, amount);
        (_stars ??= []).Add(mark);
        EventLog.Add(new JsonObject
        {
            ["name"] = "star_marked", ["source"] = source, ["target"] = target.Id,
            ["slot"] = mark.Slot, ["amount"] = amount
        });
    }

    private void ResolveStars()
    {
        if (_stars == null) return;
        var pending = _stars;
        _stars = null;
        // Cast order matters: the previous star may already have cleared this lane.
        foreach (var star in pending)
        {
            int? target = Slots[1 - star.Owner][star.Slot];
            EventLog.Add(new JsonObject
            {
                ["name"] = "star_fell", ["source"] = star.Source, ["target"] = target,
                ["owner"] = star.Owner, ["slot"] = star.Slot, ["amount"] = star.Amount
            });
            if (target is int unit) Effects.StarHit(star.Source, unit, star.Amount);
            else Draw(star.Owner);
            if (Winner != null) return;
        }
    }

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
        ResolveStars();
        // In play a second pass has already handed priority back. Planning
        // resolves directly, with either zero or one pass already on record.
        int closer = ConsecutivePasses == 1 ? Priority : 1 - Priority;
        if (Winner == null) Effects.TriggerEvent("combat_began", Players[closer].BaseId);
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
