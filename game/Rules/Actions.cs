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

    private bool TakeAction(int seat, string kind, int cost, bool quick = false, string? towerSkill = null)
    {
        var player = Players[seat];
        player.Crystals -= cost;
        // Consume the grant on a paid action, including an already-quick one.
        quick |= player.QuickReady;
        player.QuickReady = towerSkill == "initiative";
        ConsecutivePasses = 0;
        Priority = quick ? seat : 1 - seat;
        var entry = new JsonObject { ["name"] = "action_taken", ["player"] = player.BaseId, ["kind"] = kind };
        if (towerSkill != null)
        {
            player.TowerUses++;
            entry["skill"] = towerSkill;
            entry["cost"] = cost;
            entry["quick"] = quick;
        }
        EventLog.Add(entry);
        return quick;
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
        if (definition.Kind != "spell" && SlotError(seat, slot, replaceMinion: definition.Kind == "minion") is string error)
            return error;
        return Effects.HasTargets(card.Id) ? null : "no_target";
    }

    private void Play(Entity card, int slot)
    {
        var definition = card.Definition!;
        bool quick = TakeAction(card.Owner, "play_card", card.Cost, definition.Quick);
        EventLog.Add(new JsonObject
        {
            ["name"] = "card_played",
            ["player"] = Players[card.Owner].BaseId,
            ["target"] = card.Id,
            ["quick"] = quick,
            ["cardId"] = card.CardId
        });
        Effects.PlayFromHand(card, slot);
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
        bool quick = TakeAction(seat, "use_skill", skill.Cost, skill.Quick);
        hero.SkillCooldown = skill.Cooldown;
        hero.SkillUsed = true;
        EventLog.Add(new JsonObject
        {
            ["name"] = "skill_used", ["player"] = Players[seat].BaseId, ["source"] = hero.Id,
            ["cardId"] = hero.CardId, ["chosen"] = selected?.DeepClone(), ["quick"] = quick
        });
        Effects.UseSkill(hero, skill, selected);
        return null;
    }

    // Prefer an empty lane for default intents. Only a hand play can displace a minion.
    private IEnumerable<int> MinionSlots(int seat) => Enumerable.Range(0, Slots[seat].Length)
        .Where(i => SlotError(seat, i, replaceMinion: true) == null)
        .OrderBy(i => Slots[seat][i].HasValue);

    private string? SlotError(int seat, int index, bool replaceMinion = false)
    {
        if (index < 0 || index >= Slots[seat].Length) return "invalid_slot";
        if (Slots[seat][index] is not int id) return null;
        return replaceMinion && Entities[id].Definition?.Kind == "minion" ? null : "slot_occupied";
    }
}
