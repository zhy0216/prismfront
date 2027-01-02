using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class EffectExecutor
{
    // Only the choices cross the network. A suspended script and its bindings
    // stay on this match, including the first target of a two-target spell.
    private Action<JsonNode>? _resume;

    public bool HasTargets(int id)
    {
        var card = game.Entities[id];
        if (card.IsSilenced || card.Definition?.Play is not { } play) return true;
        // A minion can still enter a full row even if its extra summon cannot fit.
        if (card.Definition.Kind != "minion" && SummonBlocked(card, play.Actions)) return false;
        if (play.Actions is [EffectAction.TransferDamage]) return true;
        return play.Target == null || Targets(id, play).Length > 0;
    }

    private bool SummonBlocked(Entity source, EffectAction[] actions)
    {
        if (game.Slots[source.Owner].Contains(null)) return false;
        // A full row still permits a howl that empowers existing wolves.
        bool summons = false;
        foreach (var action in actions)
        {
            if (action is EffectAction.Support support && !HasSupport(source, support)) continue;
            if (action is EffectAction.Summon) summons = true;
            else if (action is not EffectAction.Buff buff || Select(new(source.Id), buff.Target).Length > 0)
                return false;
        }
        return summons;
    }

    private int[] Targets(int source, PlayScript play)
    {
        var context = new EffectContext(source);
        var options = Select(context, play.Target!);
        if (play.Actions is [EffectAction.StrikeUnits])
            return options.Where(id => game.PlanStrike(id, allowBase: false) != null).ToArray();
        if (play.Actions.Any(action => action is EffectAction.Attack { Attacker: Selector.Target }))
            options = options.Where(id => game.Entities[id].CanStrike).ToArray();
        if (play.Actions.Any(action => action is EffectAction.Transform or EffectAction.Recruit))
        {
            int owner = game.Entities[source].Owner;
            options = options.Where(id => game.Entities[id] is { IsHero: false, Slot: not null } unit &&
                unit.Owner == owner).ToArray();
        }
        if (play.Actions is [EffectAction.ChainHit, ..])
            options = options.Where(id => game.Entities[id].Slot != null).ToArray();

        // Do not allow a first choice that would leave the second prompt empty.
        if (play.Actions is [EffectAction.SelectTarget next, ..])
            return options.Where(id => Select(context with { Target = id }, next.From).Length > 0).ToArray();
        return options;
    }

    private static JsonArray Choices(int[] ids) => new(ids.Select(id => (JsonNode?)id).ToArray());
    private static JsonArray Branches(PlayScript play) => new(play.Branches.Select(b => (JsonNode?)b.Id).ToArray());
    private static EffectAction[] ChooseBranch(PlayScript play, JsonNode choice) =>
        play.Branches.Single(branch => branch.Id == choice.GetValue<string>()).Actions;

    internal JsonArray? SkillOptions(Entity hero, ActiveSkill skill)
    {
        var play = skill.Play;
        if (play.Branches.Length > 0) return Branches(play);
        if (SummonBlocked(hero, play.Actions)) return [];
        // Compound options are complete legal intents. The client can show the
        // choices in stages without spending mana or exposing an unfinished aim.
        if (play.Actions is [EffectAction.Drive drive])
        {
            var destinations = new JsonArray();
            var row = game.Slots[hero.Owner];
            int start = hero.Slot!.Value;
            foreach (int step in new[] { -1, 1 })
                for (int i = start + step; (uint)i < row.Length && row[i] == null && Math.Abs(i - start) <= drive.Max; i += step)
                    destinations.Add(new JsonObject { ["slot"] = i });
            return destinations;
        }
        if (play.Actions.Any(a => a is EffectAction.MoveToSlot or EffectAction.CopyHero))
        {
            var slots = new JsonArray();
            var row = game.Slots[hero.Owner];
            for (int i = 0; i < row.Length; i++)
                if (row[i] == null) slots.Add(new JsonObject { ["slot"] = i });
            return slots;
        }
        if (play.Target == null) return null;
        var options = Targets(hero.Id, play);
        if (play.Actions is [EffectAction.SelectTarget second, ..])
        {
            var pairs = new JsonArray();
            foreach (int first in options)
                foreach (int next in Select(new(hero.Id, first), second.From))
                    pairs.Add(new JsonObject { ["target"] = first, ["second"] = next });
            return pairs;
        }
        if (hero.Charges > 0 && play.Actions is [EffectAction.ChainHit, ..])
        {
            var paths = new JsonArray();
            foreach (int id in options)
            {
                paths.Add(new JsonObject { ["target"] = id, ["direction"] = -1 });
                paths.Add(new JsonObject { ["target"] = id, ["direction"] = 1 });
            }
            return paths;
        }
        return play.IsGroup && options.Length > 0 ? null : Choices(options);
    }

    internal void UseSkill(Entity hero, ActiveSkill skill, JsonNode? choice)
    {
        var play = skill.Play;
        var actions = play.Branches.Length > 0 ? ChooseBranch(play, choice!) : play.Actions;
        if (choice is JsonObject pick)
        {
            var context = new EffectContext(hero.Id, (int?)pick["target"], (int?)pick["second"],
                Slot: (int?)pick["slot"], Direction: (int?)pick["direction"] ?? 0);
            Run(context, actions, actions[0] is EffectAction.SelectTarget ? 1 : 0);
            return;
        }
        Run(new(hero.Id, play.Target == null ? null : (int?)choice), actions);
    }

    internal void PlayFromHand(Entity card, int slot)
    {
        var definition = card.Definition!;
        int? occupant = definition.Kind == "minion" ? game.Slots[card.Owner][slot] : null;
        Enchantment? growth = null;
        if (occupant is int id)
        {
            var victim = game.Entities[id];
            if (!card.IsSilenced && definition.Play.Devours) growth = Devour(card.Id, victim);
            else if (victim.IsHero) game.Bounce(card.Id, victim);
            else
            {
                // Only regular, replayable minions can be ferried back. A token
                // or a devour must not spend the passive's once-per-round use.
                if (victim.Definition!.Cost != null) TriggerEvent("minion_replacing", victim.Id);
                if (victim.Slot != null) Destroy(card.Id, victim, "replace");
            }
            game.ResolveDeaths();
        }

        game.Move(card.Id, definition.Kind == "spell" ? "graveyard" : "board", slot);
        if (growth != null) Attach(card.Id, card, growth);
        RefreshStats();
        // The occupied lane already supplied and resolved the first (devour) action.
        if (growth != null) ResolvePlay(new(card.Id, occupant, TargetSlot: slot), definition.Play.Actions, start: 1);
        else Play(card.Id);
    }

    public void Play(int id)
    {
        var card = game.Entities[id];
        if (card.IsSilenced || card.Definition?.Play is not { } play) return;
        var context = new EffectContext(id);
        if (play.Branches.Length > 0)
        {
            Ask(context, "choose_one", Branches(play),
                choice => ResolvePlay(context, ChooseBranch(play, choice)));
            return;
        }
        if (play.Actions.Length == 0) return;
        if (play.SelectsSlot)
        {
            var row = game.Slots[card.Owner];
            var slots = Enumerable.Range(0, row.Length).Where(i => row[i] == null).ToArray();
            if (slots.Length > 0)
                Ask(context, "select_slot", Choices(slots),
                    slot => ResolvePlay(context with { Slot = (int)slot }, play.Actions));
            return;
        }
        // A minion can fill the last vacancy. It still enters, without a pointless move prompt.
        if (play.Actions is [EffectAction.MoveToFirstEmpty] && !game.Slots[card.Owner].Contains(null)) return;
        if (play.Target != null)
        {
            var choices = Targets(id, play);
            if (choices.Length == 0) return;
            if (!play.IsGroup)
            {
                if (play.Actions is [EffectAction.TransferDamage transfer])
                {
                    Ask(context, "select_target", Choices(choices), target =>
                    {
                        int max = Math.Min(transfer.Amount, game.Entities[(int)target].Damage);
                        var selected = context with { Target = (int)target };
                        Ask(selected, "select_amount", Choices(Enumerable.Range(1, max).ToArray()),
                            amount => ResolvePlay(selected with { Amount = (int)amount }, play.Actions));
                    }, optional: true);
                }
                else Ask(context, "select_target", Choices(choices),
                    target => ResolvePlay(context with { Target = (int)target, TargetSlot = game.Entities[(int)target].Slot }, play.Actions));
                return;
            }
        }
        ResolvePlay(context, play.Actions);
    }

    private void Ask(EffectContext context, string kind, JsonArray options, Action<JsonNode> resume, bool optional = false)
    {
        _resume = resume;
        game.PendingInput = new JsonObject
        {
            ["player"] = game.Entities[context.Source].Owner,
            ["source"] = context.Source,
            ["firstTarget"] = context.Target,
            ["kind"] = kind,
            ["options"] = options,
            ["optional"] = optional,
            ["deadline"] = null
        };
    }

    public void Respond(JsonNode? chosen)
    {
        // GameMatch validates seat and choice before calling us. Clear the old
        // prompt first because the next action may request a second target.
        var resume = _resume ?? throw new InvalidOperationException("No suspended script");
        _resume = null;
        game.PendingInput = null;
        if (chosen != null) resume(chosen);
    }

    private void ResolvePlay(EffectContext context, EffectAction[] actions, int start = 0)
    {
        Run(context, actions, start);
        // Announce a spell exactly once, after its last choice and action.
        if (game.PendingInput != null || game.Winner != null) return;
        var card = game.Entities[context.Source];
        if (card.Definition?.Kind == "spell")
            TriggerEvent("spell_resolved", game.Players[card.Owner].BaseId);
    }
}
