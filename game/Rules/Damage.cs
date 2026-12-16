using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    internal void DealDamage(int source, int target, int amount, bool piercing = false, int? overflowFrom = null)
    {
        var unit = Entities[target];
        if (unit.IsBase) amount = Math.Min(amount, unit.CurrentHealth);
        if (amount <= 0) return;
        unit.Damage += amount;
        var entry = new JsonObject
        {
            ["name"] = "damaged",
            ["source"] = source == 0 ? null : source,
            ["target"] = target,
            ["amount"] = amount
        };
        if (piercing) entry["piercing"] = true;
        if (overflowFrom != null) entry["overflowFrom"] = overflowFrom;
        EventLog.Add(entry);
    }

    internal void ResolveDeaths()
    {
        if (Winner != null) return;
        // A lost aura can cause additional deaths. Remove one complete wave at a time.
        while (true)
        {
            Effects.RefreshStats();
            var wave = Entities.Values.Where(e => e.Slot.HasValue && e.IsDead).OrderBy(e => e.PlayOrder).ToArray();
            if (wave.Length == 0) break;
            foreach (var unit in wave)
            {
                var entry = new JsonObject { ["name"] = "unit_died", ["target"] = unit.Id, ["slot"] = unit.Slot };
                if (unit.IsHero)
                {
                    Effects.OnHeroDeath(unit);
                    Move(unit.Id, "fountain");
                    unit.RespawnAt = Round + 1 + (unit.DeploymentBuff != null ? 0 : Rules.Heroes.RespawnDelay);
                    entry["name"] = "hero_died";
                    entry["respawnAt"] = unit.RespawnAt;
                }
                else Move(unit.Id, "graveyard");
                EventLog.Add(entry);
            }
        }
        bool down0 = Entities[Players[0].BaseId].IsDead;
        bool down1 = Entities[Players[1].BaseId].IsDead;
        if (down0 || down1) Finish(down0 && down1 ? "draw" : down0 ? 1 : 0);
    }

    private void Finish(object result)
    {
        Winner = result;
        Phase = "over";
        PendingInput = null;
        foreach (var picks in _picks) picks.Clear();
    }
}
