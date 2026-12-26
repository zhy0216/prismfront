using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    private sealed record Reaction(EffectContext Context, EffectAction[] Actions, Trigger? Ability = null);

    private static bool Ready(Entity source, Trigger trigger) =>
        !source.IsSilenced && source.PassiveCooldown == 0 &&
        (trigger.Limit == 0 || source.PassiveUses < trigger.Limit);

    private IEnumerable<Reaction> Triggers(string name, Strike? hit = null, int? target = null, int? fromSlot = null)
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
                    if (trigger.On != name && !(name == "struck" && trigger.On == "struck_or_damaged")) continue;
                    if (!Ready(unit, trigger)) continue;
                    if (fromSlot is int old && trigger.Actions is [EffectAction.Summon { Placement: "vacated" }]
                        && game.Slots[unit.Owner][old] != null) continue;
                    var context = new EffectContext(id, Hit: hit, EventTarget: target, FromSlot: fromSlot,
                        HitSlot: hit == null ? null : game.Entities[hit.Target].Slot);
                    if (ConditionEvaluator.Matches(game, context, trigger.Filter))
                        yield return new Reaction(context, trigger.Actions, trigger);
                }
                // Capture granted retaliation before deaths strip temporary enchantments.
                // It is independent of the bearer’s own passive cooldown and skill log.
                if (name == "struck" && hit?.Target == id)
                    foreach (var attached in unit.Enchantments)
                        if (attached.Definition.OnStruck is { Length: > 0 } actions)
                            yield return new Reaction(new(id, Hit: hit), actions);
            }
        }
    }

    public void TriggerEvent(string name, int? target = null, int? fromSlot = null) =>
        ResolveTriggers(Triggers(name, target: target, fromSlot: fromSlot));

    private void ResolveTriggers(IEnumerable<Reaction> reactions)
    {
        foreach (var reaction in reactions.ToArray())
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
        if (reaction.Ability is not { } trigger)
        {
            Run(reaction.Context, reaction.Actions);
            return;
        }
        if (trigger.Cooldown > 0) source.PassiveCooldown = trigger.Cooldown;
        if (trigger.Limit > 0) source.PassiveUses++;
        // Match counters power the current hit with the value shown before the trigger.
        Run(reaction.Context, reaction.Actions);
        if (trigger.CountForMatch) source.PassiveUses++;
        // Changing a match counter is visible even when no other effect was logged.
        if (source.IsHero && (trigger.CountForMatch || game.EventLog.Count > start))
            game.EventLog.Insert(start, new JsonObject
            {
                ["name"] = "skill_triggered", ["source"] = source.Id, ["cardId"] = source.CardId
            });
    }

    // Death waves already own the removal loop. Queue the grant here without
    // starting another death resolution, then apply it once after the reset.
    internal void OnHeroDeath(Entity hero)
    {
        hero.Charges = 0;
        foreach (var trigger in hero.Definition!.Triggers)
        {
            if (trigger.On != "self_died" || !Ready(hero, trigger) ||
                trigger.Actions is not [EffectAction.RapidDeploy rapid]) continue;
            hero.PassiveCooldown = trigger.Cooldown;
            hero.DeploymentBuff = rapid.Enchantment;
            game.EventLog.Add(new JsonObject
            {
                ["name"] = "skill_triggered", ["source"] = hero.Id, ["cardId"] = hero.CardId
            });
        }
    }

    internal void OnDeployment(Entity hero)
    {
        if (hero.DeploymentBuff is not string buff) return;
        hero.DeploymentBuff = null;
        Attach(hero.Id, hero, GameMatch.EnchantmentDefinitions[buff]);
    }
}
