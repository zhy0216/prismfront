using System.Text.Json.Nodes;

namespace Prismfront;

internal readonly record struct EffectContext(int Source, int? Target = null, int? Chosen = null,
    Strike? Hit = null, int? HitSlot = null, int? EventTarget = null);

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

    private void Support(EffectContext context, EffectAction.Support support)
    {
        var card = game.Entities[context.Source];
        if (!game.HasHeroColor(card.Owner, support.Color)) return;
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
        switch (action)
        {
            case EffectAction.Summon summon:
                var player = Select(context, summon.Player).Single();
                Summon(game.Entities[player].Owner, context.Source, summon);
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
            case EffectAction.Targeted targeted:
                foreach (int id in Select(context, targeted.Target))
                    ApplyToUnit(context.Source, game.Entities[id], targeted);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void ApplyToUnit(int source, Entity unit, EffectAction.Targeted action)
    {
        // A bound target may already have died or returned to hand during this script.
        if (unit.Slot == null && !unit.IsBase) return;
        switch (action)
        {
            case EffectAction.RefreshSkill refresh:
                RefreshSkill(source, unit, refresh.Rounds);
                break;
            case EffectAction.Hit hit:
                ApplyHit(new Strike(source, unit.Id, hit.Amount), piercing: hit.Piercing);
                break;
            case EffectAction.Heal heal:
                Heal(source, unit, heal.Amount);
                break;
            case EffectAction.Destroy:
                unit.Damage = Math.Max(unit.Damage, unit.MaxHealth);
                game.EventLog.Add(new JsonObject { ["name"] = "destroyed", ["source"] = source, ["target"] = unit.Id });
                break;
            case EffectAction.Bounce:
                game.Bounce(source, unit);
                break;
            case EffectAction.Buff buff:
                Attach(source, unit, GameMatch.EnchantmentDefinitions[buff.Enchantment]);
                break;
            case EffectAction.Silence:
                unit.Enchantments.Clear();
                unit.BaseStats = unit.BaseStats with { Direction = 0 };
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
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void RefreshSkill(int source, Entity hero, int? rounds)
    {
        if (hero.Slot == null || hero.SkillCooldown == 0) return;
        int reduction = Math.Min(rounds ?? hero.SkillCooldown, hero.SkillCooldown);
        hero.SkillCooldown -= reduction;
        if (hero.SkillCooldown == 0) hero.SkillUsed = false;
        game.EventLog.Add(new JsonObject
        {
            ["name"] = hero.SkillCooldown == 0 ? "skill_refreshed" : "skill_cooled",
            ["source"] = source, ["target"] = hero.Id, ["cardId"] = hero.CardId, ["amount"] = reduction
        });
    }
}
