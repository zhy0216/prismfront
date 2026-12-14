using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Authoritative PF1 rules shared by local matches, network hosts and simulations.</summary>
public sealed partial class GameMatch
{
    // Reject malformed protocol values instead of truncating or throwing on remote input.
    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out var n) ? n : null;

    /// <summary>Validate before any changes. Each successful submission produces exactly one event batch.</summary>
    public SubmitResult Submit(int seat, JsonObject intent)
    {
        static SubmitResult Fail(string reason) => new(false, reason, []);
        if (Winner != null) return Fail("game_over");
        if (seat is not (0 or 1)) return Fail("wrong_player");
        if (intent["t"] is not JsonValue value || !value.TryGetValue<string>(out var type))
            return Fail("unknown_intent");
        if (PendingInput != null && type is not ("respond" or "concede")) return Fail("awaiting_input");

        switch (type)
        {
            case "deploy":
                if (Phase != "deploy") return Fail("wrong_phase");
                if (Deployed[seat]) return Fail("invalid_choice");
                var picks = (intent["picks"] ?? intent["placements"]) as JsonArray;
                if (Deploy(seat, picks) is string reason) return Fail(reason);
                break;
            case "play_card":
                if (ActionError(seat) is string playError) return Fail(playError);
                if (Number(intent["card"]) is not int id || !Entities.TryGetValue(id, out var unit))
                    return Fail("unknown_entity");
                if (unit.Zone != $"p{seat}:hand") return Fail("wrong_zone");
                int slot = Number(intent["slot"] ?? intent["at"]) ?? -1;
                if (CardError(unit, slot, out _) is string cardError) return Fail(cardError);
                Play(unit, slot);
                break;
            case "shift":
                if (ActionError(seat) is string shiftError) return Fail(shiftError);
                if (Number(intent["unit"]) is not int mover || !Entities.TryGetValue(mover, out var ally))
                    return Fail("unknown_entity");
                int dest = Number(intent["slot"]) ?? -1;
                if (ShiftError(seat, ally, dest) is string invalid) return Fail(invalid);
                Shift(ally, dest);
                break;
            case "use_skill":
                if (ActionError(seat) is string skillError) return Fail(skillError);
                if (Number(intent["hero"]) is not int hero || !Entities.TryGetValue(hero, out var caster))
                    return Fail("unknown_entity");
                if (UseSkill(seat, caster, intent["chosen"]) is string failure) return Fail(failure);
                break;
            case "pass":
                if (ActionError(seat) is string passError) return Fail(passError);
                Pass(seat);
                break;
            case "respond":
                if (PendingInput == null) return Fail("not_suspended");
                if (Number(PendingInput["player"]) != seat) return Fail("wrong_player");
                var options = PendingInput["options"]!.AsArray();
                var chosen = intent["chosen"];
                // Compare by JSON value, but resume with the authority's own typed option.
                var selected = options.FirstOrDefault(option => JsonNode.DeepEquals(option, chosen));
                if (chosen == null ? options.Count > 0 && !(bool)PendingInput["optional"]! : selected == null)
                    return Fail("invalid_choice");
                Effects.Respond(this, selected);
                break;
            case "concede":
                Finish(1 - seat);
                break;
            default:
                return Fail("unknown_intent");
        }

        Seq++;
        var events = EventLog;
        EventLog = [];
        return new(true, "", events);
    }

    private string? ActionError(int seat)
    {
        if (Winner != null) return "game_over";
        if (PendingInput != null) return "awaiting_input";
        if (Phase != "actions") return "wrong_phase";
        return Priority == seat ? null : "wrong_player";
    }

    private string? SlotError(int seat, int index)
    {
        if (index < 0 || index >= Slots[seat].Length) return "invalid_slot";
        return Slots[seat][index].HasValue ? "slot_occupied" : null;
    }

    private string? ShiftError(int seat, Entity ally, int dest)
    {
        if (ally.Owner != seat || ally.Slot is not int from) return "wrong_zone";
        if (Players[seat].Shifted) return "shift_used";
        if (Players[seat].Crystals < 1) return "not_enough_crystals";
        if (ally.Flags.Contains("stunned")) return "stunned";
        if (SlotError(seat, dest) is string error) return error;
        return Math.Abs(from - dest) == 1 ? null : "not_adjacent";
    }

    private void Shift(Entity ally, int dest)
    {
        TakeAction(ally.Owner, "shift", 1);
        Players[ally.Owner].Shifted = true;
        Move(ally.Id, "board", dest);
        Deaths(); // Recompute positional auras before handing over.
    }

    // Null options mean an immediate effect. An empty list means there is no legal use.
    private string? SkillError(int seat, Entity hero, out JsonArray? options)
    {
        options = null;
        if (hero.Owner != seat || hero.Slot == null || hero.IsDead) return "wrong_zone";
        if (!ActiveSkills.TryGetValue(hero.CardId, out var skill)) return "not_hero";
        if (hero.Flags.Contains("silenced")) return "silenced";
        if (hero.Flags.Contains("stunned")) return "stunned";
        if (hero.SkillUsed) return "skill_used";
        if (hero.SkillCooldown > 0) return "skill_cooldown";
        if (Players[seat].Crystals < skill.GetProperty("cost").GetInt32()) return "not_enough_crystals";
        options = Effects.SkillOptions(this, hero, skill);
        return options is { Count: 0 } ? "no_target" : null;
    }

    // Aiming is local. Validate the entire choice before spending crystals or passing priority.
    private string? UseSkill(int seat, Entity hero, JsonNode? choice)
    {
        if (SkillError(seat, hero, out var options) is string reason) return reason;
        var selected = options?.FirstOrDefault(option => JsonNode.DeepEquals(option, choice));
        if (options == null ? choice != null : selected == null) return "invalid_choice";
        var skill = ActiveSkills[hero.CardId];
        bool quick = skill.TryGetProperty("quick", out var speed) && speed.GetBoolean();
        TakeAction(seat, "use_skill", skill.GetProperty("cost").GetInt32(), quick);
        hero.SkillCooldown = skill.GetProperty("cooldown").GetInt32();
        hero.SkillUsed = true;
        EventLog.Add(new JsonObject
        {
            ["name"] = "skill_used", ["player"] = Players[seat].BaseId, ["source"] = hero.Id,
            ["cardId"] = hero.CardId, ["chosen"] = selected?.DeepClone(), ["quick"] = quick
        });
        Effects.UseSkill(this, hero, skill, selected);
        return null;
    }

    // Unlocks and support bonuses use the same heroes. Stun and silence
    // affect skills, but never remove the hero's color.
    internal bool HasHeroColor(int seat, string color) => Zones[$"p{seat}:board"].Any(id =>
        !Entities[id].IsDead && HeroColors.GetValueOrDefault(Entities[id].CardId) == color);

    private string? CardError(Entity unit, int slot, out string[] missing)
    {
        int seat = unit.Owner;
        static IEnumerable<string> Colors(Entity e) =>
            Data(e).GetProperty("colors").EnumerateArray().Select(c => c.GetString()!);
        missing = Colors(unit).Where(color => !HasHeroColor(seat, color)).ToArray();
        if (missing.Length != 0) return "color_locked";
        if (Players[seat].Crystals < unit.Tags["cost"]) return "not_enough_crystals";
        if (Kind(unit) != "spell" && SlotError(seat, slot) is string error) return error;
        return Effects.HasTargets(this, unit.Id) ? null : "no_target";
    }

    private void BeginRound()
    {
        Round++;
        Phase = "round_start";
        EventLog.Add(new JsonObject { ["name"] = "round_began", ["round"] = Round });
        if (Round > 1)
        {
            switch ((string?)Rules["initiative"])
            {
                case "alternate":
                    Initiative = 1 - Initiative;
                    break;
                case "first_passer":
                    Initiative = FirstPasser ?? Initiative;
                    break;
                case "random_each_round":
                    Initiative = _rng.Next(2);
                    EventLog.Add(new JsonObject
                    {
                        ["name"] = "engine.random_picked",
                        ["origin"] = "initiative",
                        ["max"] = 2,
                        ["result"] = Initiative
                    });
                    break;
            }
        }
        FirstPasser = null;
        ConsecutivePasses = 0;
        Priority = Initiative;
        foreach (var unit in Entities.Values)
        {
            // Time in the fountain counts. Returning never resets a long cooldown.
            unit.SkillUsed = false;
            if (unit.SkillCooldown > 0) unit.SkillCooldown--;
            if (unit.Slot != null) unit.ArmorSpent = 0;
        }

        int[] order = [Initiative, 1 - Initiative];
        var c = Rules["crystals"]!;
        int cap = Math.Min((int)c["capMax"]!, (int)c["initial"]! + (Round - 1) * (int)c["growth"]!);
        foreach (int seat in order)
        {
            var player = Players[seat];
            player.Shifted = false;
            player.CrystalCap = cap;
            RestoreCrystals(seat, cap);
        }

        // Draw for both players first, then resolve fatigue in initiative order.
        var fatigue = new List<(int Id, int Amount)>();
        var deck = Rules["deck"]!;
        foreach (int seat in order)
        {
            var player = Players[seat];
            for (int i = 0; i < (int)deck["drawPerRound"]!; i++)
                if (!Draw(seat) && (bool)deck["fatigue"]!) fatigue.Add((player.BaseId, ++player.Fatigue));
        }
        foreach (var hit in fatigue)
        {
            Damage(0, hit.Id, hit.Amount);
            Deaths();
            if (Winner != null) return;
        }

        for (int seat = 0; seat < 2; seat++) Deployed[seat] = Deployment(seat).Length == 0;
        Phase = Deployed.All(done => done) ? "actions" : "deploy";
        Effects.Event(this, "round_began");
    }

    internal void RestoreCrystals(int seat, int amount, int? source = null)
    {
        var player = Players[seat];
        int gained = Math.Min(amount, player.CrystalCap - player.Crystals);
        if (gained <= 0) return;
        player.Crystals += gained;
        var entry = new JsonObject { ["name"] = "crystal_gained", ["player"] = player.BaseId, ["amount"] = gained };
        if (source != null) entry["source"] = source;
        EventLog.Add(entry);
    }

    // The fountain starts in deck order. Fallen heroes rejoin at the back.
    // A full row defers the remaining heroes without losing their place.
    private int[] Deployment(int seat) => Zones[$"p{seat}:fountain"]
        .Where(id => Entities[id].RespawnAt <= Round)
        .Take(Slots[seat].Count(id => id == null)).ToArray();

    private string? Deploy(int seat, JsonArray? picks)
    {
        var available = Deployment(seat);
        if (picks == null || picks.Count != available.Length) return "invalid_choice";
        var placements = new List<(int Hero, int Slot)>();
        foreach (var node in picks)
        {
            if (node is not JsonObject pick || Number(pick["hero"]) is not int hero || !Entities.ContainsKey(hero))
                return "unknown_entity";
            if (!available.Contains(hero)) return "wrong_zone";
            if (Number(pick["slot"]) is not int slot) return "invalid_slot";
            if (SlotError(seat, slot) is string error) return error;
            if (placements.Any(p => p.Hero == hero || p.Slot == slot)) return "slot_occupied";
            placements.Add((hero, slot));
        }
        // Swapping positions or reversing a packet must not reorder triggers.
        placements.Sort((a, b) => Array.IndexOf(available, a.Hero).CompareTo(Array.IndexOf(available, b.Hero)));
        _picks[seat] = placements;
        Deployed[seat] = true;
        if (Deployed.Contains(false)) return null;

        // Reveal together. Submission order never changes play order.
        foreach (var side in _picks)
        {
            foreach (var (hero, slot) in side)
            {
                var unit = Entities[hero];
                unit.Base = Tags(unit.CardId);
                unit.Tags = new(unit.Base);
                unit.Damage = 0;
                unit.ArmorSpent = 0;
                unit.Enchantments.Clear();
                unit.BaseFlags.Clear();
                unit.Flags.Clear();
                unit.RespawnAt = null;
                Move(unit.Id, "board", slot);
            }
            side.Clear();
        }
        Phase = "actions";
        Effects.Refresh(this);
        Effects.Event(this, "hero_deployed");
        return null;
    }

    private void TakeAction(int seat, string kind, int cost, bool quick = false)
    {
        var player = Players[seat];
        player.Crystals -= cost;
        ConsecutivePasses = 0;
        Priority = quick ? seat : 1 - seat;
        EventLog.Add(new JsonObject { ["name"] = "action_taken", ["player"] = player.BaseId, ["kind"] = kind });
    }

    private void Play(Entity unit, int slot)
    {
        bool quick = Data(unit).TryGetProperty("quick", out var speed) && speed.GetBoolean();
        TakeAction(unit.Owner, "play_card", unit.Tags["cost"], quick);
        EventLog.Add(new JsonObject
        {
            ["name"] = "card_played",
            ["player"] = Players[unit.Owner].BaseId,
            ["target"] = unit.Id,
            ["quick"] = quick,
            ["cardId"] = unit.CardId
        });
        Move(unit.Id, Kind(unit) == "spell" ? "graveyard" : "board", slot);
        Effects.Refresh(this);
        Effects.Play(this, unit.Id);
    }

    private void Pass(int seat)
    {
        EventLog.Add(new JsonObject { ["name"] = "player_passed", ["player"] = Players[seat].BaseId });
        FirstPasser ??= seat;
        if (++ConsecutivePasses < (int)Rules["pass"]!["combatAfterConsecutivePasses"]!)
        {
            Priority = 1 - seat;
            return;
        }
        ResolveRound();
        if (Winner == null) BeginRound();
    }

    private List<Strike> BeginCombat()
    {
        Phase = "combat";
        EventLog.Add(new JsonObject { ["name"] = "combat_began", ["round"] = Round });
        Effects.Event(this, "combat_began");
        return Winner == null ? PlanStrikes() : [];
    }

    internal void ResolveRound()
    {
        var plan = BeginCombat();
        if (Winner != null) return;
        Effects.Strikes(this, plan);
        if (Winner != null) return;
        Effects.Expire(this, "end_of_combat");
        EventLog.Add(new JsonObject { ["name"] = "combat_ended", ["round"] = Round });
        Phase = "round_end";
        Effects.Event(this, "combat_ended");
        if (Winner != null) return;
        Effects.Expire(this, "end_of_round");
        EventLog.Add(new JsonObject { ["name"] = "round_ended", ["round"] = Round });
        Effects.Event(this, "round_ended");
    }

    // Taunt changes this combat's aim only. Prefer the opposite slot, then left, then right.
    private int CombatTarget(Entity unit)
    {
        int other = 1 - unit.Owner, slot = unit.Slot!.Value;
        var enemy = Slots[other];
        ReadOnlySpan<int> offsets = [0, -1, 1];
        foreach (int delta in offsets)
            if (enemy.ElementAtOrDefault(slot + delta) is int id && Entities[id].Flags.Contains("taunt"))
                return id;
        return enemy.ElementAtOrDefault(slot + unit.Tags["direction"]) ?? Players[other].BaseId;
    }

    private List<Strike> PlanStrikes()
    {
        // Freeze targets and attack values before any hits, including lethal ones.
        var plan = new List<Strike>();
        foreach (int seat in new[] { Initiative, 1 - Initiative })
        {
            foreach (int? id in Slots[seat])
            {
                if (id == null) continue;
                var unit = Entities[id.Value];
                if (!unit.CanStrike) continue;
                plan.Add(new(unit.Id, CombatTarget(unit), unit.Tags["atk"]));
            }
        }
        return plan;
    }
}
