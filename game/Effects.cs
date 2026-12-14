using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>
/// Executes the PF1 script vocabulary in data/cards.json. Scripts and continuation
/// bindings stay in the authoritative match. Views see only the requested choices.
/// </summary>
public sealed class Effects
{
    private readonly record struct Context(int Source, int? Target = null, int? Chosen = null,
        Strike? Hit = null, int? HitSlot = null, int? EventTarget = null);
    private readonly record struct Reaction(Context Context, JsonElement Actions);
    private enum Input { Target, Chosen, Branch }
    private sealed record Continuation(Context Context, Input Binding, JsonElement Actions, int Next);
    private Continuation? _waiting;

    private static string Text(JsonElement node, string field) => node.GetProperty(field).GetString()!;

    // Combat, bot trials and hover previews repeatedly query these same scripts.
    // A deployed hero contributes its passive, never its paid play effect.
    private static readonly IReadOnlyDictionary<string, JsonElement> InPlayScripts =
        GameMatch.Cards.EnumerateObject().ToDictionary(card => card.Name, card =>
        {
            var script = card.Value.GetProperty("script");
            return script.TryGetProperty("passive", out var passive) ? passive : script;
        });

    private static bool HasScript(Entity unit, string key, out JsonElement value)
    {
        value = default;
        return !unit.Flags.Contains("silenced") && InPlayScripts.TryGetValue(unit.CardId, out var script)
            && script.TryGetProperty(key, out value);
    }

    private static int? EventId(Context ctx, string field) => field switch
    {
        "source" => ctx.Hit?.Attacker,
        "target" => ctx.Hit?.Target ?? ctx.EventTarget,
        _ => throw new InvalidDataException($"Unknown PF1 event field {field}")
    };

    private static bool MatchesUnit(GameMatch game, Entity unit, JsonElement filter)
    {
        if (!GameMatch.Cards.TryGetProperty(unit.CardId, out var card)) return false;
        var data = card.GetProperty("data");
        return (!filter.TryGetProperty("kind", out var kind) || kind.ValueEquals(Text(data, "kind")))
            && (!filter.TryGetProperty("card", out var key) || key.ValueEquals(unit.CardId))
            && (!filter.TryGetProperty("maxCost", out var max) ||
                data.TryGetProperty("cost", out var cost) && cost.GetInt32() <= max.GetInt32())
            && (!filter.TryGetProperty("diagonal", out var diagonal) || (unit.Tags["direction"] != 0) == diagonal.GetBoolean())
            && (!filter.TryGetProperty("blocked", out var blocked) ||
                (unit.Slot is int pos && game.Slots[1 - unit.Owner][pos] != null) == blocked.GetBoolean())
            && (!filter.TryGetProperty("damaged", out var damaged) || (unit.Damage > 0) == damaged.GetBoolean())
            && (!filter.TryGetProperty("hasFlag", out var present) || unit.Flags.Contains(present.GetString()!))
            && (!filter.TryGetProperty("withoutFlag", out var absent) || !unit.Flags.Contains(absent.GetString()!));
    }

    private static int[] Select(GameMatch game, Context ctx, JsonElement selector)
    {
        var owner = game.Entities[ctx.Source].Owner;
        var ids = new List<int>();
        var op = Text(selector, "op");
        switch (op)
        {
            case "sel.self":
                return [ctx.Source];
            case "sel.controller":
                return [game.Players[owner].BaseId];
            case "sel.target":
                return ctx.Target is int target ? [target] : [];
            case "sel.chosen":
                return ctx.Chosen is int chosen ? [chosen] : [];
            case "sel.event":
                return EventId(ctx, Text(selector, "field")) is int id ? [id] : [];
            case "sel.zone":
                // Friendly before enemy. A board's order is physical, independent of summon time.
                var side = Text(selector, "side");
                var zone = selector.GetProperty("zone");
                JsonElement[] zones = zone.ValueKind == JsonValueKind.Array ? zone.EnumerateArray().ToArray() : [zone];
                foreach (var seat in new[] { owner, 1 - owner })
                {
                    if (side == "friendly" && seat != owner || side == "enemy" && seat == owner)
                        continue;
                    foreach (var name in zones)
                    {
                        if (name.ValueEquals("board"))
                            ids.AddRange(game.Slots[seat].OfType<int>());
                        else
                            ids.AddRange(game.Zones[$"p{seat}:{name.GetString()}"]);
                    }
                }
                break;
            case "sel.minus":
                return Select(game, ctx, selector.GetProperty("of"))
                    .Except(Select(game, ctx, selector.GetProperty("exclude"))).ToArray();
            case "sel.filter":
                return Select(game, ctx, selector.GetProperty("of"))
                    .Where(id => MatchesUnit(game, game.Entities[id], selector)).ToArray();
            case "sel.adjacent":
            case "sel.opposite":
                foreach (var origin in Select(game, ctx, selector.GetProperty("of")))
                {
                    var unit = game.Entities[origin];
                    // A lethal hit vacates the target's slot before a queued cleave resolves.
                    var position = origin == ctx.Hit?.Target ? ctx.HitSlot : unit.Slot;
                    if (position is not int slot) continue;
                    if (op == "sel.opposite")
                    {
                        if (game.Slots[1 - unit.Owner][slot] is int facing) ids.Add(facing);
                        continue;
                    }
                    var row = game.Slots[unit.Owner];
                    if (slot > 0 && row[slot - 1] is int left) ids.Add(left);
                    if (slot + 1 < row.Length && row[slot + 1] is int right) ids.Add(right);
                }
                break;
            default:
                throw new InvalidDataException($"Unknown PF1 selector {op}");
        }
        return ids.Distinct().ToArray();
    }

    private static int Number(Context ctx, JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Number) return node.GetInt32();
        if (Text(node, "op") == "num.field" && Text(node, "field") == "amount")
            return ctx.Hit?.Amount ?? 0;
        throw new InvalidDataException($"Unknown PF1 number {node}");
    }

    private static bool Condition(GameMatch game, Context ctx, JsonElement condition)
    {
        var op = Text(condition, "op");
        switch (op)
        {
            case "cond.and":
                return condition.GetProperty("of").EnumerateArray().All(part => Condition(game, ctx, part));
            case "cond.or":
                return condition.GetProperty("of").EnumerateArray().Any(part => Condition(game, ctx, part));
            case "cond.gt":
                return Number(ctx, condition.GetProperty("l")) > Number(ctx, condition.GetProperty("r"));
            case "cond.exists":
                return Select(game, ctx, condition.GetProperty("of")).Length != 0;
            case "cond.has_flag":
            case "cond.is_kind":
                var selected = Select(game, ctx, condition.GetProperty("of"));
                if (selected.Length == 0) return false;
                if (op == "cond.has_flag")
                    return selected.All(id => game.Entities[id].Flags.Contains(Text(condition, "flag")));
                return selected.All(id => GameMatch.Cards.TryGetProperty(game.Entities[id].CardId, out var card)
                    && Text(card.GetProperty("data"), "kind") == Text(condition, "kind"));
            default:
                throw new InvalidDataException($"Unknown PF1 condition {op}");
        }
    }

    private static bool Matches(GameMatch game, Context ctx, JsonElement rule)
    {
        if (rule.TryGetProperty("filter", out var filter))
            foreach (var field in filter.EnumerateObject())
                if (EventId(ctx, field.Name) is not int id || !Select(game, ctx, field.Value).Contains(id))
                    return false;
        return !rule.TryGetProperty("cond", out var condition) || Condition(game, ctx, condition);
    }

    private static int[] Targets(GameMatch game, Context ctx, JsonElement target, JsonElement actions)
    {
        var options = Select(game, ctx, target);
        // Orders and duels use the same eligibility as a normal combat strike.
        if (actions.EnumerateArray().Any(a => Text(a, "op") is "act.strike" or "act.duel" &&
            Text(a.GetProperty("attacker"), "op") == "sel.target"))
            options = options.Where(id => game.Entities[id].CanStrike).ToArray();
        // For two-target spells offer only choices with a legal follow-up.
        if (actions.GetArrayLength() > 0 && Text(actions[0], "op") == "act.select_target")
        {
            var next = actions[0].GetProperty("from");
            return options.Where(id => Select(game, ctx with { Target = id }, next).Length > 0).ToArray();
        }
        return options;
    }

    public bool HasTargets(GameMatch game, int id)
    {
        var unit = game.Entities[id];
        if (!HasScript(unit, "play", out var actions)) return true;
        if (SummonBlocked(game, unit, actions)) return false;
        return !HasScript(unit, "target", out var target) || Targets(game, new Context(id), target, actions).Length > 0;
    }

    private static bool SummonBlocked(GameMatch game, Entity unit, JsonElement actions)
    {
        if (game.Slots[unit.Owner].Contains(null)) return false;
        // A full row still permits howling for existing wolves or healing an
        // ally. Reject only if every remaining effect has an empty domain.
        bool summons = false;
        foreach (var action in actions.EnumerateArray())
        {
            if (Text(action, "op") == "act.summon") summons = true;
            else if (Text(action, "op") != "act.buff" ||
                Select(game, new Context(unit.Id), action.GetProperty("target")).Length != 0) return false;
        }
        return summons;
    }

    // A group hit declares its entire domain directly as its action target.
    private static bool GroupTarget(JsonElement actions, JsonElement target) =>
        actions[0].TryGetProperty("target", out var group) && JsonElement.DeepEquals(group, target);

    // The UI highlights the same filtered group as the script, before it resolves.
    internal static JsonArray? GroupChoices(GameMatch game, int id)
    {
        var script = InPlayScripts[game.Entities[id].CardId];
        if (!script.TryGetProperty("target", out var target)) return null;
        var actions = script.GetProperty("play");
        return GroupTarget(actions, target) ? Choices(Targets(game, new Context(id), target, actions)) : null;
    }

    private static JsonArray Branches(JsonElement branches) =>
        new(branches.EnumerateArray().Select(branch => (JsonNode?)Text(branch, "id")).ToArray());

    internal static JsonArray? SkillOptions(GameMatch game, Entity hero, JsonElement skill)
    {
        if (skill.TryGetProperty("chooseOne", out var branches)) return Branches(branches);
        var actions = skill.GetProperty("play");
        if (SummonBlocked(game, hero, actions)) return [];
        if (!skill.TryGetProperty("target", out var target)) return null;
        var choices = Targets(game, new Context(hero.Id), target, actions);
        return choices.Length > 0 && GroupTarget(actions, target) ? null : Choices(choices);
    }

    internal void UseSkill(GameMatch game, Entity hero, JsonElement skill, JsonNode? choice)
    {
        if (skill.TryGetProperty("chooseOne", out var branches))
            skill = branches.EnumerateArray().Single(b => Text(b, "id") == choice!.GetValue<string>());
        Run(game, new Context(hero.Id, skill.TryGetProperty("target", out _) ? (int?)choice : null), skill.GetProperty("play"));
    }

    private void Ask(GameMatch game, Continuation state, JsonArray options)
    {
        _waiting = state;
        game.PendingInput = new JsonObject
        {
            ["player"] = game.Entities[state.Context.Source].Owner,
            ["source"] = state.Context.Source,
            ["firstTarget"] = state.Context.Target,
            ["kind"] = state.Binding == Input.Branch ? "choose_one" : "select_target",
            ["options"] = options,
            ["optional"] = false,
            ["deadline"] = null,
        };
    }

    private static JsonArray Choices(int[] options) => new(options.Select(id => (JsonNode?)id).ToArray());

    public void Play(GameMatch game, int id)
    {
        var unit = game.Entities[id];
        var ctx = new Context(id);
        if (HasScript(unit, "chooseOne", out var branches))
        {
            Ask(game, new(ctx, Input.Branch, branches, 0), Branches(branches));
            return;
        }
        if (!HasScript(unit, "play", out var actions)) return;
        if (HasScript(unit, "target", out var target))
        {
            var choices = Targets(game, ctx, target, actions);
            if (choices.Length == 0) return;
            if (!GroupTarget(actions, target))
            {
                Ask(game, new(ctx, Input.Target, actions, 0), Choices(choices));
                return;
            }
        }
        ResolvePlay(game, ctx, actions);
    }

    public void Respond(GameMatch game, JsonNode? chosen)
    {
        // GameMatch validates seat and choice before calling us.
        var state = _waiting ?? throw new InvalidOperationException("No suspended script");
        _waiting = null;
        game.PendingInput = null;
        if (state.Binding == Input.Branch)
        {
            var branch = state.Actions.EnumerateArray().Single(b => Text(b, "id") == chosen!.GetValue<string>());
            ResolvePlay(game, state.Context, branch.GetProperty("play"));
            return;
        }
        var id = chosen!.GetValue<int>();
        var ctx = state.Binding == Input.Target ? state.Context with { Target = id } : state.Context with { Chosen = id };
        ResolvePlay(game, ctx, state.Actions, state.Next);
    }

    // All spell paths converge here, including the last step of a suspended
    // two-target spell. Never announce a cast on payment or on the first pick.
    private void ResolvePlay(GameMatch game, Context ctx, JsonElement actions, int start = 0)
    {
        Run(game, ctx, actions, start);
        if (game.PendingInput != null || game.Winner != null) return;
        var card = game.Entities[ctx.Source];
        if (GameMatch.Cards.GetProperty(card.CardId).GetProperty("data").GetProperty("kind").ValueEquals("spell"))
            Event(game, "spell_resolved", game.Players[card.Owner].BaseId);
    }

    private void Run(GameMatch game, Context ctx, JsonElement actions, int start = 0, bool deferDeaths = false)
    {
        for (var i = start; i < actions.GetArrayLength(); i++)
        {
            var action = actions[i];
            switch (Text(action, "op"))
            {
                case "act.select_target":
                    var options = Select(game, ctx, action.GetProperty("from"));
                    if (options.Length == 0) continue;
                    Ask(game, new(ctx, Input.Chosen, actions, i + 1), Choices(options));
                    return;
                case "act.support":
                    var card = game.Entities[ctx.Source];
                    var color = Text(action, "color");
                    if (!game.HasHeroColor(card.Owner, color)) break;
                    // Keep the selected target in the public record even when
                    // the bonus hits its neighbors first.
                    game.EventLog.Add(new JsonObject
                    {
                        ["name"] = "support_activated", ["source"] = card.Id, ["target"] = ctx.Target,
                        ["cardId"] = card.CardId, ["color"] = color
                    });
                    Run(game, ctx, action.GetProperty("do"));
                    break;
                case "act.when":
                    if (Condition(game, ctx, action.GetProperty("cond")))
                        Run(game, ctx, action.GetProperty("then"), deferDeaths: deferDeaths);
                    else if (action.TryGetProperty("else", out var otherwise))
                        Run(game, ctx, otherwise, deferDeaths: deferDeaths);
                    break;
                default:
                    Apply(game, ctx, action);
                    break;
            }
            if (deferDeaths) continue;
            game.Deaths();
            if (game.Winner != null) return;
        }
    }

    private void Apply(GameMatch game, Context ctx, JsonElement action)
    {
        var op = Text(action, "op");
        switch (op)
        {
            case "act.summon":
                int side = game.Entities[Select(game, ctx, action.GetProperty("player")).Single()].Owner;
                int copies = action.GetProperty("count").GetInt32();
                for (int i = 0; i < copies; ++i)
                {
                    int slot = Array.IndexOf(game.Slots[side], null);
                    if (slot < 0) break;
                    var token = game.Create(side, Text(action, "card"), "board");
                    game.Move(token.Id, "board", slot, ctx.Source);
                }
                return;
            case "act.draw":
                var count = action.TryGetProperty("count", out var n) ? Number(ctx, n) : 1;
                foreach (var player in Select(game, ctx, action.GetProperty("player")))
                    for (var i = 0; i < count; i++)
                        if (!game.Draw(game.Entities[player].Owner)) break;
                return;
            case "act.restore_crystals":
                game.RestoreCrystals(game.Entities[ctx.Source].Owner, action.GetProperty("amount").GetInt32(), ctx.Source);
                return;
            case "act.swap":
                if (Select(game, ctx, action.GetProperty("a")) is [var a]
                    && Select(game, ctx, action.GetProperty("b")) is [var b])
                    Swap(game, game.Entities[a], game.Entities[b]);
                return;
            case "act.strike":
            case "act.duel":
                if (Select(game, ctx, action.GetProperty("attacker")) is [var attacker]
                    && Select(game, ctx, action.GetProperty("target")) is [var defender])
                {
                    // Both sides of a duel use the same pre-hit snapshot, even
                    // when the first hit is lethal. Stun prevents the return hit.
                    List<Strike> attacks = [new(attacker, defender, game.Entities[attacker].Tags["atk"])];
                    var rival = game.Entities[defender];
                    if (op == "act.duel" && rival.CanStrike)
                        attacks.Add(new(defender, attacker, rival.Tags["atk"]));
                    Strikes(game, attacks);
                }
                return;
        }

        // Freeze each action's targets before applying any of its hits or movements.
        foreach (var id in Select(game, ctx, action.GetProperty("target")))
        {
            var unit = game.Entities[id];
            switch (op)
            {
                case "act.refresh_skill":
                    if (unit.Slot == null || unit.SkillCooldown == 0) break;
                    int reduction = action.TryGetProperty("amount", out var rounds)
                        ? Math.Min(rounds.GetInt32(), unit.SkillCooldown) : unit.SkillCooldown;
                    unit.SkillCooldown -= reduction;
                    if (unit.SkillCooldown == 0) unit.SkillUsed = false;
                    game.EventLog.Add(new JsonObject
                    {
                        ["name"] = unit.SkillCooldown == 0 ? "skill_refreshed" : "skill_cooled",
                        ["source"] = ctx.Source, ["target"] = id, ["cardId"] = unit.CardId, ["amount"] = reduction
                    });
                    break;
                case "act.hit":
                    // Removing a health buff (e.g. by silence) may already have
                    // sent the chosen target to the graveyard or fountain.
                    if (unit.Slot == null && unit.CardId != "__base") break;
                    Hit(game, new Strike(ctx.Source, id, Number(ctx, action.GetProperty("amount"))),
                        piercing: action.TryGetProperty("piercing", out var pierce) && pierce.GetBoolean());
                    break;
                case "act.heal":
                    var amount = Math.Min(unit.Damage, Number(ctx, action.GetProperty("amount")));
                    if (amount <= 0) break;
                    unit.Damage -= amount;
                    game.EventLog.Add(new JsonObject
                    {
                        ["name"] = "healed",
                        ["source"] = ctx.Source,
                        ["target"] = id,
                        ["amount"] = amount
                    });
                    break;
                case "act.destroy":
                    unit.Damage = Math.Max(unit.Damage, unit.Tags["health"]);
                    game.EventLog.Add(new JsonObject { ["name"] = "destroyed", ["source"] = ctx.Source, ["target"] = id });
                    break;
                case "act.buff":
                    // A queued reaction cannot grant a fallen attacker a growth bonus.
                    if (unit.Slot == null) break;
                    var key = Text(action, "ench");
                    var grant = GameMatch.Enchantments.GetProperty(key);
                    var duration = Text(grant, "duration");
                    // An early skill refresh may redirect a formation twice.
                    // A second order replaces the first, never a two-slot arrow.
                    if (grant.TryGetProperty("mods", out var mods) && mods.TryGetProperty("direction", out _))
                        unit.Enchantments.RemoveAll(e => GameMatch.Enchantments.GetProperty(e.Ench)
                            .TryGetProperty("mods", out var oldMods) && oldMods.TryGetProperty("direction", out _));
                    unit.Enchantments.Add(new Attached(key, ctx.Source, duration));
                    game.EventLog.Add(new JsonObject
                    {
                        ["name"] = "buffed",
                        ["source"] = ctx.Source,
                        ["target"] = id,
                        ["ench"] = key
                    });
                    break;
                case "act.silence":
                    unit.Enchantments.Clear();
                    unit.Base["direction"] = 0;
                    unit.BaseFlags.Clear();
                    unit.BaseFlags.Add("silenced");
                    game.EventLog.Add(new JsonObject { ["name"] = "silenced", ["source"] = ctx.Source, ["target"] = id });
                    break;
                case "act.set_flag":
                    string flag = Text(action, "flag");
                    bool hadFlag = unit.Flags.Contains(flag);
                    SetFlag(unit, flag, action.GetProperty("value").GetBoolean());
                    if (flag == "stunned" && !hadFlag && unit.Flags.Contains(flag))
                    {
                        game.EventLog.Add(new JsonObject { ["name"] = "stunned", ["source"] = ctx.Source, ["target"] = id });
                        Event(game, "stunned", id);
                    }
                    break;
                case "act.set_tag":
                    var tag = Text(action, "tag");
                    var value = Number(ctx, action.GetProperty("value"));
                    var old = unit.Tags[tag];
                    unit.Base[tag] = value;
                    if (tag == "direction" && value != old)
                        game.EventLog.Add(new JsonObject
                        {
                            ["name"] = "direction_changed",
                            ["target"] = id,
                            ["from"] = old,
                            ["to"] = value
                        });
                    break;
                case "act.shift":
                    Shift(game, unit, Number(ctx, action.GetProperty("delta")));
                    break;
                case "act.move_to":
                    if (Text(action.GetProperty("to"), "op") != "slot.first_empty")
                        throw new InvalidDataException($"Unknown PF1 destination {action}");
                    var index = Array.IndexOf(game.Slots[unit.Owner], null);
                    if (index >= 0) game.Move(unit.Id, "board", index);
                    break;
                default:
                    throw new InvalidDataException($"Unknown PF1 action {op}");
            }
        }
    }

    private static void Shift(GameMatch game, Entity unit, int delta)
    {
        if (unit.Slot is not int index) return;
        var row = game.Slots[unit.Owner];
        for (var i = 0; i < Math.Abs(delta); i++)
        {
            var dest = index + Math.Sign(delta);
            if (dest < 0 || dest >= row.Length || row[dest] != null) break;
            index = dest;
        }
        if (index != unit.Slot) game.Move(unit.Id, "board", index);
    }

    private static void Swap(GameMatch game, Entity a, Entity b)
    {
        if (a.Id == b.Id || a.Owner != b.Owner || a.Slot is not int fromA || b.Slot is not int fromB) return;
        // Change both friendly slots atomically, preserving play order and zone membership.
        game.Slots[a.Owner][fromB] = a.Id;
        game.Slots[b.Owner][fromA] = b.Id;
        a.Slot = fromB;
        b.Slot = fromA;
        game.Moved(a, fromA);
        game.Moved(b, fromB);
    }

    private static void SetFlag(Entity unit, string flag, bool value)
    {
        if (value)
        {
            unit.BaseFlags.Add(flag);
            unit.Flags.Add(flag);
            return;
        }
        unit.BaseFlags.Remove(flag);
        unit.Flags.Remove(flag);
        // Consuming a shield also consumes its grant, so a refresh cannot restore it.
        unit.Enchantments.RemoveAll(attached =>
            GameMatch.Enchantments.GetProperty(attached.Ench).TryGetProperty("flags", out var flags)
            && flags.EnumerateArray().Any(f => f.ValueEquals(flag)));
    }

    private void Hit(GameMatch game, Strike hit, bool strike = false, bool piercing = false)
    {
        var target = game.Entities[hit.Target];
        if (HasScript(target, "intercepts", out var intercepts))
        {
            var ctx = new Context(target.Id, Hit: hit, HitSlot: target.Slot);
            foreach (var rule in intercepts.EnumerateArray())
            {
                if (Text(rule, "intercept") != "act.hit" || !Matches(game, ctx, rule)) continue;
                if (Text(rule.GetProperty("effect"), "kind") != "cancel")
                    throw new InvalidDataException($"Unknown PF1 interceptor {rule}");
                game.EventLog.Add(new JsonObject { ["name"] = "shield_broken", ["source"] = hit.Attacker, ["target"] = hit.Target });
                if (rule.TryGetProperty("then", out var actions)) Run(game, ctx, actions, deferDeaths: true);
                return;
            }
        }
        // Shields cancel the entire hit first. A pierced unit keeps its armor.
        int blocked = piercing ? 0 : Math.Min(target.ArmorLeft, hit.Amount);
        if (blocked > 0)
        {
            target.ArmorSpent += blocked;
            game.EventLog.Add(new JsonObject
            {
                ["name"] = "armor_absorbed", ["source"] = hit.Attacker,
                ["target"] = hit.Target, ["amount"] = blocked
            });
        }
        int amount = hit.Amount - blocked;
        // Multiple attackers share a single defender's remaining life, even if
        // a previous strike in the simultaneous wave has already exhausted it.
        int overflow = strike && target.Flags.Contains("feeble")
            ? Math.Max(0, amount - Math.Max(0, target.Tags["health"] - target.Damage)) : 0;
        game.Damage(hit.Attacker, hit.Target, amount - overflow, piercing);
        if (overflow > 0)
            game.Damage(hit.Attacker, game.Players[target.Owner].BaseId, overflow, overflowFrom: target.Id);
    }

    private static IEnumerable<Reaction> Triggers(GameMatch game, string name, Strike? hit = null, int? target = null)
    {
        var active = game.Phase == "actions" ? game.Priority : game.Initiative;
        foreach (var side in new[] { active, 1 - active })
        {
            // The board zone retains play order even after a unit changes slots.
            foreach (var id in game.Zones[$"p{side}:board"])
            {
                if (!HasScript(game.Entities[id], "triggers", out var triggers)) continue;
                foreach (var trigger in triggers.EnumerateArray())
                {
                    if (Text(trigger, "on") != name) continue;
                    var ctx = new Context(id, Hit: hit, HitSlot: hit == null ? null : game.Entities[hit.Target].Slot,
                        EventTarget: target);
                    if (Matches(game, ctx, trigger))
                        yield return new Reaction(ctx, trigger.GetProperty("do"));
                }
            }
        }
    }

    public void Strikes(GameMatch game, List<Strike> plan)
    {
        // Match triggers while both units are present. Settle the whole strike
        // batch before reactions, even if their owner has since died.
        var queue = new List<Reaction>();
        foreach (var strike in plan)
        {
            game.EventLog.Add(new JsonObject
            {
                ["name"] = "struck",
                ["source"] = strike.Attacker,
                ["target"] = strike.Target,
                ["amount"] = strike.Amount
            });
            queue.AddRange(Triggers(game, "struck", strike));
            Hit(game, strike, strike: true);
        }
        game.Deaths();
        foreach (var reaction in queue)
        {
            if (game.Winner != null) break;
            React(game, reaction);
        }
    }

    private void React(GameMatch game, Reaction reaction)
    {
        var source = game.Entities[reaction.Context.Source];
        int start = game.EventLog.Count;
        Run(game, reaction.Context, reaction.Actions);
        // Do not announce a passive when there was nothing to heal, buff or draw.
        if (game.EventLog.Count > start && GameMatch.HeroColors.ContainsKey(source.CardId))
            game.EventLog.Insert(start, new JsonObject
            {
                ["name"] = "skill_triggered", ["source"] = source.Id, ["cardId"] = source.CardId
            });
    }

    public void Event(GameMatch game, string name, int? target = null)
    {
        foreach (var reaction in Triggers(game, name, target: target).ToArray())
        {
            // A faster combat-start effect can remove a later trigger's source.
            if (game.Entities[reaction.Context.Source].Slot == null) continue;
            React(game, reaction);
            if (game.Winner != null) return;
        }
    }

    private static void Grant(Entity unit, JsonElement effect)
    {
        if (effect.TryGetProperty("mods", out var mods))
            foreach (var field in mods.EnumerateObject()) unit.Tags[field.Name] += field.Value.GetInt32();
        if (effect.TryGetProperty("flags", out var flags))
            foreach (var flag in flags.EnumerateArray()) unit.Flags.Add(flag.GetString()!);
    }

    public void Refresh(GameMatch game)
    {
        // Never accumulate positional bonuses. First restore the underlying card
        // and its personal enchantments, then apply auras to the current slots.
        foreach (var unit in game.Entities.Values)
        {
            foreach (var (tag, value) in unit.Base) unit.Tags[tag] = value;
            unit.Flags.Clear();
            unit.Flags.UnionWith(unit.BaseFlags);
            foreach (var attached in unit.Enchantments) Grant(unit, GameMatch.Enchantments.GetProperty(attached.Ench));
        }
        foreach (var row in game.Slots)
            foreach (var id in row)
            {
                if (id is not int source || !HasScript(game.Entities[source], "auras", out var auras)) continue;
                foreach (var aura in auras.EnumerateArray())
                    foreach (var target in Select(game, new Context(source), aura.GetProperty("affects")))
                        Grant(game.Entities[target], aura);
            }
        // Removing an armor grant must not consume a future grant in advance.
        foreach (var unit in game.Entities.Values)
            unit.ArmorSpent = Math.Min(unit.ArmorSpent, unit.Tags["armor"]);
    }

    public void Expire(GameMatch game, string duration)
    {
        foreach (var unit in game.Entities.Values)
        {
            if (duration == "end_of_combat") unit.BaseFlags.Remove("stunned");
            unit.Enchantments.RemoveAll(attached => attached.Duration == duration);
        }
        Refresh(game);
    }
}
