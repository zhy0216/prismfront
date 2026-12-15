using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    private void Summon(int seat, int source, EffectAction.Summon summon)
    {
        for (int i = 0; i < summon.Count; i++)
        {
            int slot = Array.IndexOf(game.Slots[seat], null);
            if (slot < 0) return;
            var token = game.Create(seat, summon.Card, "board");
            game.Move(token.Id, "board", slot, source);
        }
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
