using System.Text.Json.Nodes;

namespace Prismfront;

public sealed record Strike(int Attacker, int Target, int Amount);

public sealed partial class EffectExecutor
{
    internal void StarHit(int source, int target, int amount)
    {
        List<Reaction>? reactions = null;
        ApplyDirectHit(new(source, target, amount), false, ref reactions);
        if (reactions == null) game.ResolveDeaths();
        else ResolveHitReactions(reactions);
    }

    private void Attack(Entity attacker, Entity defender, bool duel)
    {
        if (attacker.Slot == null || !attacker.CanStrike || defender.Slot == null && !defender.IsBase) return;
        List<Strike> attacks = [new(attacker.Id, defender.Id, attacker.StrikePower(defender))];
        if (duel && defender.CanStrike) attacks.Add(new(defender.Id, attacker.Id, defender.StrikePower(attacker)));
        ResolveStrikes(attacks);
        if (!duel || game.Winner != null) return;

        // A duel ends after both strike waves and retaliation. Only these two
        // units fought, and round-wide orders and statuses stay in effect.
        game.EventLog.Add(new JsonObject { ["name"] = "duel_ended", ["source"] = attacker.Id, ["target"] = defender.Id });
        ResolveTriggers(Triggers("combat_ended").Where(reaction =>
            reaction.Context.Source == attacker.Id || reaction.Context.Source == defender.Id));
    }

    public List<Strike> ResolveStrikes(List<Strike> plan)
    {
        // Freeze speed at lock-in, just like arrows and damage. Two quickstrikers
        // still trade. A survivor never redirects an attack to a newly empty lane.
        bool Fast(Strike hit) => game.Entities[hit.Attacker].HasQuickstrike &&
            !game.Entities[hit.Target].HasQuickstrike && !game.Entities[hit.Target].IsBase;
        if (!plan.Exists(Fast))
        {
            ResolveWave(plan);
            return plan;
        }
        var first = plan.FindAll(Fast);
        var normal = plan.FindAll(hit => !Fast(hit));
        ResolveWave(first, quick: true);
        if (game.Winner != null) return first;
        normal.RemoveAll(hit => game.Entities[hit.Attacker].Slot == null ||
            game.Entities[hit.Target] is { IsBase: false, Slot: null });
        ResolveWave(normal);
        first.AddRange(normal);
        return first;
    }

    private void ResolveWave(List<Strike> plan, bool quick = false)
    {
        if (plan.Count == 0) return;
        var reactions = new List<Reaction>();
        foreach (var strike in plan)
        {
            var entry = new JsonObject
            {
                ["name"] = "struck", ["source"] = strike.Attacker,
                ["target"] = strike.Target, ["amount"] = strike.Amount
            };
            if (quick) entry["quickstrike"] = true;
            game.EventLog.Add(entry);
            // Each strike sees earlier shield breaks, but no unit leaves mid-wave.
            reactions.AddRange(Triggers("struck", strike));
            ApplyHit(strike, isStrike: true);
        }
        ResolveHitReactions(reactions);
    }

    private void ResolveHitReactions(List<Reaction> reactions)
    {
        game.ResolveDeaths();
        // Reactions already earned still fire if their owner died in this wave.
        foreach (var reaction in reactions)
        {
            if (game.Winner != null) break;
            React(reaction);
        }
    }

    private void ApplyDirectHit(Strike hit, bool piercing, ref List<Reaction>? reactions)
    {
        int damage = ApplyHit(hit, piercing: piercing);
        if (damage > 0)
            CollectDamageReactions(damage == hit.Amount ? hit : hit with { Amount = damage }, ref reactions);
    }

    // Attacks earn their reactions before armor. Other hits must actually wound
    // a unit, and the whole area or chain resolves before any reaction fires.
    private void CollectDamageReactions(Strike hit, ref List<Reaction>? reactions)
    {
        if (hit.Amount <= 0 || game.Entities[hit.Target].IsBase) return;
        foreach (var reaction in Triggers("struck_or_damaged", hit))
            (reactions ??= []).Add(reaction);
    }

    private int ApplyHit(Strike hit, bool isStrike = false, bool piercing = false)
    {
        var target = game.Entities[hit.Target];
        if (Intercept(target, hit)) return 0;
        int blocked = piercing ? 0 : AbsorbArmor(target, hit);
        int amount = hit.Amount - blocked;

        // Multiple attackers share the defender's remaining life, even after a lethal hit.
        int overflow = isStrike && target.IsFeeble
            ? Math.Max(0, amount - Math.Max(0, target.CurrentHealth)) : 0;
        game.DealDamage(hit.Attacker, hit.Target, amount - overflow, piercing);
        if (overflow > 0)
            game.DealDamage(hit.Attacker, game.Players[target.Owner].BaseId, overflow, overflowFrom: target.Id);
        return amount - overflow;
    }

    private bool Intercept(Entity target, Strike hit)
    {
        if (target.IsSilenced || target.Definition == null) return false;
        foreach (var rule in target.Definition.Intercepts)
        {
            var context = new EffectContext(target.Id, Hit: hit, HitSlot: target.Slot);
            if (!ConditionEvaluator.Matches(game, context, rule.Filter)) continue;
            game.EventLog.Add(new JsonObject
            {
                ["name"] = "shield_broken", ["source"] = hit.Attacker, ["target"] = target.Id
            });
            Run(context, rule.Then, deferDeaths: true);
            return true;
        }
        return false;
    }

    private int AbsorbArmor(Entity target, Strike hit)
    {
        int blocked = Math.Min(target.ArmorLeft, hit.Amount);
        if (blocked <= 0) return 0;
        target.SpendArmor(blocked);
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "armor_absorbed", ["source"] = hit.Attacker,
            ["target"] = target.Id, ["amount"] = blocked
        });
        return blocked;
    }

    private void Heal(int source, Entity unit, int amount)
    {
        int healed = Math.Min(unit.Damage, amount);
        if (healed <= 0) return;
        unit.Damage -= healed;
        game.EventLog.Add(new JsonObject
        {
            ["name"] = "healed", ["source"] = source, ["target"] = unit.Id, ["amount"] = healed
        });
    }
}
