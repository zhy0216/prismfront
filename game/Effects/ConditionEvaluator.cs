namespace Prismfront;

internal static class ConditionEvaluator
{
    internal static bool Matches(GameMatch game, EffectContext context, TriggerFilter filter)
    {
        foreach (var (field, allowed) in filter.Fields)
        {
            if (TargetSelector.EventId(context, field) is not int id) return false;
            if (!TargetSelector.Select(game, context, allowed).Contains(id)) return false;
        }
        return filter.Condition == null || Test(game, context, filter.Condition);
    }

    internal static bool Test(GameMatch game, EffectContext context, Condition condition)
    {
        bool Check(Condition part) => Test(game, context, part);

        return condition switch
        {
            Condition.And all => all.Parts.All(Check),
            Condition.Or any => any.Parts.Any(Check),
            Condition.GreaterThan gt => gt.Left.Resolve(game, context) > gt.Right.Resolve(game, context),
            Condition.Exists exists => TargetSelector.Select(game, context, exists.Of).Length > 0,
            Condition.HasFlag flag => AllSelected(flag.Of, unit => unit.Flags.Contains(flag.Flag)),
            Condition.IsKind kind => AllSelected(kind.Of, unit => unit.Definition?.Kind == kind.Kind),
            _ => throw new ArgumentOutOfRangeException(nameof(condition))
        };

        // Unlike Enumerable.All, a condition on an empty selection must fail.
        bool AllSelected(Selector selector, Func<Entity, bool> matches)
        {
            var ids = TargetSelector.Select(game, context, selector);
            return ids.Length > 0 && ids.All(id => matches(game.Entities[id]));
        }
    }
}
