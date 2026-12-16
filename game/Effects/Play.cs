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
        if (SummonBlocked(card, play.Actions)) return false;
        return play.Target == null || Targets(id, play).Length > 0;
    }

    private bool SummonBlocked(Entity source, EffectAction[] actions)
    {
        if (game.Slots[source.Owner].Contains(null)) return false;
        // A full row still permits a howl that empowers existing wolves.
        bool summons = false;
        foreach (var action in actions)
        {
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
        if (play.Actions.Any(action => action is EffectAction.Attack { Attacker: Selector.Target }))
            options = options.Where(id => game.Entities[id].CanStrike).ToArray();
        if (play.Actions.Any(action => action is EffectAction.Transform or EffectAction.Recruit))
        {
            int owner = game.Entities[source].Owner;
            bool recruit = play.Actions.Any(action => action is EffectAction.Recruit);
            options = options.Where(id => game.Entities[id] is { IsHero: false, Slot: int slot } unit &&
                unit.Owner == owner && (!recruit || game.Slots[1 - owner][slot] is int enemy &&
                    game.Entities[enemy].Definition?.Cost != null)).ToArray();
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

    // The UI highlights the same group the action will affect.
    internal JsonArray? GroupChoices(int id) => game.Entities[id].Definition?.Play is { IsGroup: true } play
        ? Choices(Targets(id, play)) : null;

    internal JsonArray? SkillOptions(Entity hero, ActiveSkill skill)
    {
        var play = skill.Play;
        if (play.Branches.Length > 0) return Branches(play);
        if (SummonBlocked(hero, play.Actions)) return [];
        // Compound options are complete legal intents. The client can show the
        // choices in stages without spending mana or exposing an unfinished aim.
        if (play.Actions.Any(a => a is EffectAction.MoveToSlot))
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
        if (play.Target != null)
        {
            var choices = Targets(id, play);
            if (choices.Length == 0) return;
            if (!play.IsGroup)
            {
                Ask(context, "select_target", Choices(choices),
                    target => ResolvePlay(context with { Target = (int)target }, play.Actions));
                return;
            }
        }
        ResolvePlay(context, play.Actions);
    }

    private void Ask(EffectContext context, string kind, JsonArray options, Action<JsonNode> resume)
    {
        _resume = resume;
        game.PendingInput = new JsonObject
        {
            ["player"] = game.Entities[context.Source].Owner,
            ["source"] = context.Source,
            ["firstTarget"] = context.Target,
            ["kind"] = kind,
            ["options"] = options,
            ["optional"] = false,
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
        resume(chosen!);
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
