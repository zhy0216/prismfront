using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    // Legal() and Submit() share these checks. The latter is always authoritative.
    private string? ActionError(int seat)
    {
        if (Winner != null) return "game_over";
        if (PendingInput != null) return "awaiting_input";
        if (Phase != "actions") return "wrong_phase";
        return Priority == seat ? null : "wrong_player";
    }

    private void TakeAction(int seat, string kind, int cost, bool quick = false)
    {
        var player = Players[seat];
        player.Crystals -= cost;
        ConsecutivePasses = 0;
        Priority = quick ? seat : 1 - seat;
        EventLog.Add(new JsonObject { ["name"] = "action_taken", ["player"] = player.BaseId, ["kind"] = kind });
    }

    // Stunned heroes still grant support, but cannot unlock hand cards. Silence affects neither.
    internal bool HasHeroColor(int seat, string color, bool allowStunned = false)
    {
        foreach (int id in Zones[$"p{seat}:board"])
        {
            var unit = Entities[id];
            if (unit.IsDead || (!allowStunned && unit.IsStunned)) continue;
            if (HeroColors.GetValueOrDefault(unit.CardId) == color) return true;
        }
        return false;
    }

    private string? CardError(Entity card, int slot, out string[] missing)
    {
        int seat = card.Owner;
        var definition = card.Definition!;
        missing = definition.Colors.Where(color => !HasHeroColor(seat, color)).ToArray();
        if (missing.Length != 0) return "color_locked";
        if (Players[seat].Crystals < card.Cost) return "not_enough_crystals";
        if (definition.Kind != "spell" && SlotError(seat, slot) is string error) return error;
        return Effects.HasTargets(card.Id) ? null : "no_target";
    }

    private void Play(Entity card, int slot)
    {
        var definition = card.Definition!;
        TakeAction(card.Owner, "play_card", card.Cost, definition.Quick);
        EventLog.Add(new JsonObject
        {
            ["name"] = "card_played",
            ["player"] = Players[card.Owner].BaseId,
            ["target"] = card.Id,
            ["quick"] = definition.Quick,
            ["cardId"] = card.CardId
        });
        Move(card.Id, definition.Kind == "spell" ? "graveyard" : "board", slot);
        Effects.RefreshStats();
        Effects.Play(card.Id);
    }

    // Null options mean an immediate effect. An empty list means there is no legal use.
    private string? SkillError(int seat, Entity hero, out JsonArray? options)
    {
        options = null;
        if (hero.Owner != seat || hero.Slot == null || hero.IsDead) return "wrong_zone";
        if (hero.Definition?.Active is not { } skill) return "not_hero";
        if (hero.IsSilenced) return "silenced";
        if (hero.IsStunned) return "stunned";
        if (hero.SkillUsed) return "skill_used";
        if (hero.SkillCooldown > 0) return "skill_cooldown";
        if (Players[seat].Crystals < skill.Cost) return "not_enough_crystals";
        options = Effects.SkillOptions(hero, skill);
        return options is { Count: 0 } ? "no_target" : null;
    }

    // Aiming is local. Validate the entire choice before spending crystals or passing priority.
    private string? UseSkill(int seat, Entity hero, JsonNode? choice)
    {
        if (SkillError(seat, hero, out var options) is string reason) return reason;
        var selected = options?.FirstOrDefault(option => JsonNode.DeepEquals(option, choice));
        if (options == null && choice != null) return "invalid_choice";
        if (options != null && selected == null) return "invalid_choice";

        var skill = hero.Definition!.Active!;
        TakeAction(seat, "use_skill", skill.Cost, skill.Quick);
        hero.SkillCooldown = skill.Cooldown;
        hero.SkillUsed = true;
        EventLog.Add(new JsonObject
        {
            ["name"] = "skill_used", ["player"] = Players[seat].BaseId, ["source"] = hero.Id,
            ["cardId"] = hero.CardId, ["chosen"] = selected?.DeepClone(), ["quick"] = skill.Quick
        });
        Effects.UseSkill(hero, skill, selected);
        return null;
    }

    private string? SlotError(int seat, int index)
    {
        if (index < 0 || index >= Slots[seat].Length) return "invalid_slot";
        return Slots[seat][index].HasValue ? "slot_occupied" : null;
    }

    private string? ShiftError(int seat, Entity ally, int destination)
    {
        if (ally.Owner != seat || ally.Slot is not int from) return "wrong_zone";
        if (Players[seat].Shifted) return "shift_used";
        if (Players[seat].Crystals < 1) return "not_enough_crystals";
        if (ally.IsStunned) return "stunned";
        if (SlotError(seat, destination) is string error) return error;
        return Math.Abs(from - destination) == 1 ? null : "not_adjacent";
    }

    private void Shift(Entity ally, int destination)
    {
        TakeAction(ally.Owner, "shift", 1);
        Players[ally.Owner].Shifted = true;
        Move(ally.Id, "board", destination);
        ResolveDeaths(); // Losing a positional aura can be lethal.
    }
}
