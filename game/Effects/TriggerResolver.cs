using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    private sealed record Reaction(EffectContext Context, EffectAction[] Actions);

    private IEnumerable<Reaction> Triggers(string name, Strike? hit = null, int? target = null)
    {
        int active = game.Phase == "actions" ? game.Priority : game.Initiative;
        foreach (int side in new[] { active, 1 - active })
        {
            // The board zone retains play order even after a unit changes slots.
            foreach (int id in game.Zones[$"p{side}:board"])
            {
                var unit = game.Entities[id];
                if (unit.IsSilenced || unit.Definition == null) continue;
                foreach (var trigger in unit.Definition.Triggers)
                {
                    if (trigger.On != name) continue;
                    var context = new EffectContext(id, Hit: hit, EventTarget: target,
                        HitSlot: hit == null ? null : game.Entities[hit.Target].Slot);
                    if (ConditionEvaluator.Matches(game, context, trigger.Filter))
                        yield return new Reaction(context, trigger.Actions);
                }
            }
        }
    }

    public void TriggerEvent(string name, int? target = null)
    {
        foreach (var reaction in Triggers(name, target: target).ToArray())
        {
            // A faster combat-start effect can remove a later trigger's source.
            if (game.Entities[reaction.Context.Source].Slot == null) continue;
            React(reaction);
            if (game.Winner != null) return;
        }
    }

    private void React(Reaction reaction)
    {
        var source = game.Entities[reaction.Context.Source];
        int start = game.EventLog.Count;
        Run(reaction.Context, reaction.Actions);
        // Do not announce a passive when there was nothing to heal, buff or draw.
        if (source.IsHero && game.EventLog.Count > start)
            game.EventLog.Insert(start, new JsonObject
            {
                ["name"] = "skill_triggered", ["source"] = source.Id, ["cardId"] = source.CardId
            });
    }
}
