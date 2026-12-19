namespace Prismfront;

internal static class TargetSelector
{
    // Take a snapshot. An action may move or remove targets while resolving.
    internal static int[] Select(GameMatch game, EffectContext context, Selector selector)
    {
        int[] Resolve(Selector input) => Select(game, context, input);

        return selector switch
        {
            Selector.Self => [context.Source],
            Selector.Controller => [game.Players[game.Entities[context.Source].Owner].BaseId],
            Selector.Target => Single(context.Target),
            Selector.Chosen => Single(context.Chosen),
            Selector.CombatTarget => game.Entities[context.Source] is { Slot: not null } source
                ? [game.CombatTarget(source)] : [],
            Selector.Event e => Single(EventId(context, e.Field)),
            Selector.Zones zones => InZones(game, game.Entities[context.Source].Owner, zones),
            Selector.Minus minus => Resolve(minus.From).Except(Resolve(minus.Exclude)).ToArray(),
            Selector.Filter filter => Resolve(filter.From).Where(id => Matches(game, game.Entities[id], filter)).ToArray(),
            Selector.Adjacent adjacent => Neighbors(game, context, Resolve(adjacent.From), opposite: false),
            Selector.Opposite opposite => Neighbors(game, context, Resolve(opposite.From), opposite: true, fallbackBase: opposite.FallbackBase),
            _ => throw new ArgumentOutOfRangeException(nameof(selector))
        };
    }

    private static int[] Single(int? id) => id is int value ? [value] : [];

    internal static int? EventId(EffectContext context, EventField field) =>
        field == EventField.Source ? context.Hit?.Attacker : context.Hit?.Target ?? context.EventTarget;

    private static int[] InZones(GameMatch game, int owner, Selector.Zones zones)
    {
        // Friendly before enemy. Board order follows slots, independent of play order.
        var ids = new List<int>();
        if (zones.Side != TargetSide.Enemy) AddSide(owner);
        if (zones.Side != TargetSide.Friendly) AddSide(1 - owner);
        return ids.Distinct().ToArray();

        void AddSide(int seat)
        {
            foreach (string name in zones.Names)
            {
                if (name == "board") ids.AddRange(game.Slots[seat].OfType<int>());
                else ids.AddRange(game.Zones[$"p{seat}:{name}"]);
            }
        }
    }

    private static int[] Neighbors(GameMatch game, EffectContext context, int[] origins, bool opposite, bool fallbackBase = false)
    {
        var ids = new List<int>();
        foreach (int id in origins)
        {
            var unit = game.Entities[id];
            // A lethal hit vacates the target's slot before a queued cleave resolves.
            var position = id == context.Hit?.Target ? context.HitSlot : unit.Slot;
            // A returned unit can still identify the lane it just vacated.
            if (opposite && id == context.Target) position ??= context.TargetSlot;
            if (position is not int slot) continue;
            if (opposite)
            {
                if (game.Slots[1 - unit.Owner][slot] is int facing) ids.Add(facing);
                else if (fallbackBase) ids.Add(game.Players[1 - unit.Owner].BaseId);
                continue;
            }
            var row = game.Slots[unit.Owner];
            if (slot > 0 && row[slot - 1] is int left) ids.Add(left);
            if (slot + 1 < row.Length && row[slot + 1] is int right) ids.Add(right);
        }
        // Each open lane deals a separate hit, even though the base id repeats.
        return fallbackBase ? ids.ToArray() : ids.Distinct().ToArray();
    }

    private static bool Matches(GameMatch game, Entity unit, Selector.Filter filter)
    {
        if (unit.Definition is not { } card) return false;
        if (filter.Kind is { } kind && card.Kind != kind) return false;
        if (filter.Card is { } key && unit.CardId != key) return false;
        if (filter.Copy is bool copy && (unit.Copy != null) != copy) return false;
        if (filter.MaxCost is int max && (card.Cost is not int cost || cost > max)) return false;
        if (filter.Diagonal is bool diagonal && (unit.Direction != 0) != diagonal) return false;
        if (filter.Damaged is bool damaged && (unit.Damage > 0) != damaged) return false;
        if (filter.Blocked is bool blocked)
        {
            bool hasOpponent = unit.Slot is int slot && game.Slots[1 - unit.Owner][slot] != null;
            if (hasOpponent != blocked) return false;
        }
        if (filter.HasFlag is { } required && !unit.Flags.Contains(required)) return false;
        if (filter.WithoutFlag is { } excluded && unit.Flags.Contains(excluded)) return false;
        return true;
    }
}
