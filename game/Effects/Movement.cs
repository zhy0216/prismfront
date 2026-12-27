using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    private void CopyHero(Entity source, int slot)
    {
        // Snapshot numerical bonuses once. Wounds and spent armor are separate
        // so healing and round-start armor recovery work like any other hero.
        var stats = new UnitStats(source.Attack, source.MaxHealth, source.Armor, 0);
        var copy = game.Create(source.Owner, source.CardId, "board", new(++source.CopiesCreated, stats));
        copy.Damage = source.Damage;
        copy.ArmorSpent = source.ArmorSpent;
        game.Move(copy.Id, "board", slot, source.Id);
        TriggerEvent("hero_deployed");
    }

    private void Spawn(int seat, int source, string card, int slot, IEnumerable<Attached>? inherited = null)
    {
        var token = game.Create(seat, card, "board");
        if (inherited != null) token.Enchantments.AddRange(inherited);
        game.Move(token.Id, "board", slot, source);
    }

    private void Summon(int seat, EffectContext context, EffectAction.Summon summon)
    {
        var row = game.Slots[seat];
        for (int i = 0; i < summon.Count; i++)
        {
            int slot = summon.Placement switch
            {
                "vacated" => context.FromSlot ?? -1,
                "target_slot" => context.TargetSlot ?? -1,
                "chosen" => context.Slot ?? -1,
                "nearest" when game.Entities[context.Source].Slot is int at =>
                    Enumerable.Range(0, row.Length).Where(p => row[p] == null)
                        .OrderBy(p => Math.Abs(p - at)).FirstOrDefault(-1),
                _ => Array.IndexOf(row, null)
            };
            if (slot < 0 || row[slot] != null) return;
            Spawn(seat, context.Source, summon.Card, slot);
        }
    }

    // One movement, one wave of hits, including the destination but never the starting slot.
    private void Drive(Entity hero, int destination, int amount)
    {
        int start = hero.Slot!.Value;
        int step = Math.Sign(destination - start);
        if (step == 0 || !game.Move(hero.Id, "board", destination)) return;
        RefreshStats();
        List<Reaction>? reactions = null;
        for (int i = start; i != destination;)
        {
            i += step;
            if (game.Slots[1 - hero.Owner][i] is int enemy)
                ApplyDirectHit(new(hero.Id, enemy, amount), false, ref reactions);
        }
        if (reactions != null) ResolveHitReactions(reactions);
    }

    private void SetDirection(Entity unit, int direction)
    {
        direction = game.ResolveDirection(unit, direction);
        int previous = unit.Direction;
        unit.Order = null;
        unit.BaseStats = unit.BaseStats with { Direction = direction };
        if (previous == direction) return;
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "direction_changed", ["target"] = unit.Id,
            ["from"] = previous, ["to"] = direction
        });
    }

    private void Shift(Entity unit, int delta)
    {
        if (unit.Slot is not int index) return;
        var row = game.Slots[unit.Owner];
        for (int i = 0; i < Math.Abs(delta); i++)
        {
            int destination = index + Math.Sign(delta);
            if (destination < 0 || destination >= row.Length || row[destination] != null) break;
            index = destination;
        }
        if (index != unit.Slot) game.Move(unit.Id, "board", index);
    }

    internal void Swap(Entity a, Entity b)
    {
        if (a.Id == b.Id || a.Owner != b.Owner || a.Slot is not int fromA || b.Slot is not int fromB) return;
        // Both slots must change before either move fires. Preserve play order.
        game.LeaveSlot(a, fromA);
        game.LeaveSlot(b, fromB);
        game.Slots[a.Owner][fromB] = a.Id;
        game.Slots[b.Owner][fromA] = b.Id;
        a.Slot = fromB;
        b.Slot = fromA;
        game.Moved(a, fromA);
        game.Moved(b, fromB);
    }
}
