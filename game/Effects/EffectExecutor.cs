using System.Text.Json.Nodes;

namespace Prismfront;

internal readonly record struct EffectContext(int Source, int? Target = null, int? Chosen = null,
    Strike? Hit = null, int? HitSlot = null, int? EventTarget = null, int? FromSlot = null,
    int? Slot = null, int Direction = 0, int? TargetSlot = null, int Amount = 0, int? SacrificedAttack = null);

/// <summary>Runs compiled card actions against one authoritative match or planning copy.</summary>
public sealed partial class EffectExecutor(GameMatch game)
{
    private int[] Select(EffectContext context, Selector selector) => TargetSelector.Select(game, context, selector);

    private void Run(EffectContext context, EffectAction[] actions, int start = 0, bool deferDeaths = false)
    {
        for (int i = start; i < actions.Length; i++)
        {
            switch (actions[i])
            {
                case EffectAction.Sacrifice sacrifice:
                    var victim = game.Entities[context.Target!.Value];
                    var caster = game.Entities[context.Source];
                    if (victim.Slot == null || victim.Owner != caster.Owner || victim == caster) return;
                    context = context with { SacrificedAttack = victim.Attack };
                    if (sacrifice.Devour) Attach(caster.Id, caster, Devour(caster.Id, victim));
                    else Destroy(caster.Id, victim, "sacrifice");
                    break;
                case EffectAction.SelectTarget prompt:
                    var options = Select(context, prompt.From);
                    if (options.Length == 0) continue;
                    int next = i + 1;
                    Ask(context, "select_target", Choices(options),
                        choice => ResolvePlay(context with { Chosen = (int)choice }, actions, next));
                    return;
                case EffectAction.Support support:
                    Support(context, support);
                    break;
                case EffectAction.When branch:
                    var matches = ConditionEvaluator.Test(game, context, branch.Condition);
                    Run(context, matches ? branch.Then : branch.Else, deferDeaths: deferDeaths);
                    break;
                default:
                    Apply(context, actions[i]);
                    break;
            }
            if (deferDeaths) continue;
            game.ResolveDeaths();
            if (game.Winner != null) return;
        }
    }

    private bool HasSupport(Entity card, EffectAction.Support support) =>
        game.HasHeroColor(card.Owner, support.Color, allowStunned: true);

    private void Support(EffectContext context, EffectAction.Support support)
    {
        var card = game.Entities[context.Source];
        if (!HasSupport(card, support)) return;
        // Preserve the chosen target even if the bonus hits its neighbors first.
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "support_activated", ["source"] = card.Id, ["target"] = context.Target,
            ["cardId"] = card.CardId, ["color"] = support.Color
        });
        Run(context, support.Actions);
    }

    private void Apply(EffectContext context, EffectAction action)
    {
        List<Reaction>? reactions = null;
        switch (action)
        {
            case EffectAction.Drive drive:
                Drive(game.Entities[context.Source], context.Slot!.Value, drive.Amount);
                break;
            case EffectAction.CopyHero:
                CopyHero(game.Entities[context.Source], context.Slot!.Value);
                break;
            case EffectAction.Summon summon:
                var player = Select(context, summon.Player).Single();
                Summon(game.Entities[player].Owner, context, summon);
                break;
            case EffectAction.Charge charge:
                ChangeCharges(game.Entities[context.Source], 1, charge.Max);
                break;
            case EffectAction.Draw draw:
                foreach (int id in Select(context, draw.Player))
                    for (int i = 0; i < draw.Count; i++)
                        if (!game.Draw(game.Entities[id].Owner)) break;
                break;
            case EffectAction.RestoreCrystals restore:
                game.RestoreCrystals(game.Entities[context.Source].Owner, restore.Amount, context.Source);
                break;
            case EffectAction.Swap swap:
                if (Select(context, swap.First) is [var a] && Select(context, swap.Second) is [var b])
                    Swap(game.Entities[a], game.Entities[b]);
                break;
            case EffectAction.Attack attack:
                if (Select(context, attack.Attacker) is [var from] && Select(context, attack.Defender) is [var to])
                    Attack(game.Entities[from], game.Entities[to], attack.Duel);
                break;
            case EffectAction.StrikeUnits assault:
                // Lock the whole wave so heroes focusing the same defender share its remaining life.
                var plan = Select(context, assault.Attackers).Select(id => game.PlanStrike(id, allowBase: false))
                    .OfType<Strike>().ToList();
                var fired = ResolveStrikes(plan);
                if (game.ProjectedGroup is { } group && group.Source == context.Source)
                    foreach (var strike in fired) group.Units.Add(strike.Attacker);
                break;
            case EffectAction.Buff { IncludeEntering: true } buff:
                int seat = game.Entities[context.Source].Owner;
                var grant = new RoundBuff(context.Source, buff.Enchantment, []);
                (game.Players[seat].RoundBuffs ??= []).Add(grant);
                foreach (int id in Select(context, buff.Target))
                {
                    grant.Recipients.Add(id);
                    ApplyToUnit(context, game.Entities[id], buff, ref reactions);
                }
                break;
            case EffectAction.Targeted targeted:
                foreach (int id in Select(context, targeted.Target))
                    ApplyToUnit(context, game.Entities[id], targeted, ref reactions);
                if (reactions != null) ResolveHitReactions(reactions);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private Enchantment Devour(int source, Entity victim)
    {
        // Death removes positional bonuses. Capture the live stats before vacating the lane.
        var growth = Enchantment.Devoured(victim.Attack, victim.CurrentHealth);
        Destroy(source, victim, "devour");
        return growth;
    }

    private void Destroy(int source, Entity unit, string? reason = null)
    {
        unit.Damage = Math.Max(unit.Damage, unit.MaxHealth);
        var entry = new JsonObject { ["name"] = "destroyed", ["source"] = source, ["target"] = unit.Id };
        if (reason != null) entry["reason"] = reason;
        game.EventLog.Add(entry);
    }

    private void ApplyToUnit(EffectContext context, Entity unit, EffectAction.Targeted action, ref List<Reaction>? reactions)
    {
        // A bound target may already have died or returned to hand during this script.
        if (unit.Slot == null && !unit.IsBase) return;
        int source = context.Source;
        // In previews, count each recipient once, at the instant its effect
        // runs. An earlier step can summon, kill or bounce members of a group.
        if (game.ProjectedGroup is { } group && group.Source == source && !unit.IsBase)
            group.Units.Add(unit.Id);
        switch (action)
        {
            case EffectAction.RefreshSkill refresh:
                RefreshSkill(source, unit, refresh.Rounds);
                break;
            case EffectAction.Hit hit:
                int damage = hit.Amount.Resolve(game, context);
                if (damage > 0) ApplyDirectHit(new Strike(source, unit.Id, damage), hit.Piercing, ref reactions);
                break;
            case EffectAction.MarkSlot mark:
                game.MarkSlot(source, unit, mark.Amount);
                break;
            case EffectAction.ChainHit chain:
                ChainHit(game.Entities[source], unit, context.Direction, chain.Amount, ref reactions);
                break;
            case EffectAction.Recruit recruit:
                if (Select(context, recruit.From) is [var enemy])
                    game.Recruit(game.Entities[source], unit, game.Entities[enemy]);
                break;
            case EffectAction.RemoveCopy:
                // The spell's selector specifies whether the original is eligible too.
                if (!unit.IsHero || unit.Owner != game.Entities[source].Owner) break;
                game.EventLog.Add(new JsonObject
                {
                    ["name"] = "unit_removed", ["source"] = source, ["target"] = unit.Id, ["slot"] = unit.Slot
                });
                game.Move(unit.Id, "graveyard");
                break;
            case EffectAction.TransferDamage transfer:
                int amount = Math.Min(unit.Damage, Math.Min(context.Amount, transfer.Amount));
                Heal(source, unit, amount);
                game.DealDamage(source, source, amount);
                CollectDamageReactions(new Strike(source, source, amount), ref reactions);
                break;
            case EffectAction.Transform transform:
                if (unit.Slot is not int at || unit.IsHero || unit.Owner != game.Entities[source].Owner) break;
                game.Move(unit.Id, "graveyard");
                game.EventLog.Add(new JsonObject
                {
                    ["name"] = "unit_transformed", ["source"] = source, ["target"] = unit.Id,
                    ["slot"] = at, ["cardId"] = transform.Card
                });
                var inherited = unit.Enchantments.Where(a => a.Definition.InheritOnTransform)
                    .DistinctBy(a => a.Definition.Id);
                Spawn(unit.Owner, source, transform.Card, at, inherited);
                break;
            case EffectAction.Heal heal:
                Heal(source, unit, heal.Amount);
                break;
            case EffectAction.Destroy:
                Destroy(source, unit);
                break;
            case EffectAction.Bounce:
                game.Bounce(source, unit);
                break;
            case EffectAction.Buff buff:
                Attach(source, unit, GameMatch.EnchantmentDefinitions[buff.Enchantment]);
                break;
            case EffectAction.Silence:
                unit.Enchantments.Clear();
                unit.ClearAim();
                unit.BaseFlags.Clear();
                unit.BaseFlags.Add(UnitFlag.Silenced);
                game.EventLog.Add(new JsonObject { ["name"] = "silenced", ["source"] = source, ["target"] = unit.Id });
                break;
            case EffectAction.SetFlag flag:
                SetFlag(source, unit, flag.Flag, flag.Value);
                break;
            case EffectAction.SetDirection aim:
                SetDirection(unit, aim.Direction);
                break;
            case EffectAction.Shift shift:
                Shift(unit, shift.Delta);
                break;
            case EffectAction.MoveToFirstEmpty:
                int index = Array.IndexOf(game.Slots[unit.Owner], null);
                if (index >= 0) game.Move(unit.Id, "board", index);
                break;
            case EffectAction.MoveToSlot:
                if (context.Slot is int destination) game.Move(unit.Id, "board", destination);
                break;
            case EffectAction.MoveOpposite move:
                if (Select(context, move.Of) is [var target] && game.Entities[target].Slot is int opposite)
                    game.Move(unit.Id, "board", opposite);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void ChangeCharges(Entity hero, int delta, int max)
    {
        int next = Math.Clamp(hero.Charges + delta, 0, max);
        if (next == hero.Charges) return;
        hero.Charges = next;
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "charges_changed", ["target"] = hero.Id, ["amount"] = next
        });
    }

    private void ChainHit(Entity hero, Entity target, int direction, int damage, ref List<Reaction>? reactions)
    {
        if (target.Slot is not int slot) return;
        int charges = hero.Charges;
        ChangeCharges(hero, -charges, charges);
        var row = game.Slots[target.Owner];
        // One wave, even if the first hit is lethal. An empty space ends the chain.
        for (int i = 0; i <= charges && row.ElementAtOrDefault(slot) is int id; i++, slot += direction)
            ApplyDirectHit(new Strike(hero.Id, id, damage), false, ref reactions);
    }

    private void RefreshSkill(int source, Entity hero, int? rounds)
    {
        if (!hero.IsHero || hero.Slot == null) return;

        // Each skill gets the full reduction and can become ready independently.
        int Reduce(int cooldown, bool passive)
        {
            int reduction = Math.Min(rounds ?? cooldown, cooldown);
            int remaining = cooldown - reduction;
            game.EventLog.Add(new JsonObject
            {
                ["name"] = remaining == 0 ? "skill_refreshed" : "skill_cooled",
                ["source"] = source, ["target"] = hero.Id, ["cardId"] = hero.CardId,
                ["passive"] = passive, ["amount"] = reduction
            });
            return remaining;
        }

        if (hero.SkillCooldown > 0)
        {
            hero.SkillCooldown = Reduce(hero.SkillCooldown, passive: false);
            if (hero.SkillCooldown == 0) hero.SkillUsed = false;
        }
        if (hero.PassiveCooldown > 0)
            hero.PassiveCooldown = Reduce(hero.PassiveCooldown, passive: true);
    }
}
