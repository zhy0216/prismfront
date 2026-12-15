using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private static JsonNode? Json<T>(T value) => JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web);

    /// <summary>Produces a detached snapshot for one seat, never exposing decks, RNG or private picks.</summary>
    public JsonObject View(int seat)
    {
        var entities = new JsonObject();
        var zones = new JsonObject();
        var counts = new JsonObject();
        foreach (var (zone, ids) in Zones)
        {
            counts[zone] = ids.Count;
            var visible = new JsonArray();
            zones[zone] = visible;
            if (zone.EndsWith(":deck")) continue;

            // Raw IDs follow the known preset's card order. Merely omitting cardId leaks the identity.
            bool hand = zone == $"p{1 - seat}:hand";
            bool secret = zone == $"p{1 - seat}:secret";
            foreach (int id in ids)
            {
                if (hand || secret)
                {
                    int token = hand ? HiddenHandId(visible.Count) : int.MinValue + visible.Count;
                    visible.Add(token);
                    entities[token.ToString()] = new JsonObject { ["id"] = token, ["cardId"] = null };
                    continue;
                }
                var e = Entities[id];
                // Keep future debuts out of both lineups. Counts still include
                // their allocated IDs for deterministic summon previews.
                if (e.PlayOrder == 0 && e.RespawnAt > Round) continue;
                visible.Add(id);
                entities[id.ToString()] = new JsonObject
                {
                    ["id"] = id,
                    ["owner"] = e.Owner,
                    ["zone"] = e.Zone,
                    ["cardId"] = e.CardId,
                    ["slot"] = e.Slot,
                    ["tags"] = new JsonObject
                    {
                        ["atk"] = e.Attack, ["health"] = e.MaxHealth, ["armor"] = e.Armor,
                        ["direction"] = e.Direction, ["cost"] = e.Cost
                    },
                    ["damage"] = e.Damage,
                    ["armorLeft"] = e.ArmorLeft,
                    ["respawnAt"] = e.RespawnAt,
                    ["enchants"] = e.Slot != null && e.Enchantments.Count > 0 ? Json(e.Enchantments.Select(a => a.Definition.Id)) : null,
                    // Preserve which flags survive if a temporary grant expires in a planning copy.
                    ["baseFlags"] = e.Flags.SetEquals(e.BaseFlags) ? null : Json(e.BaseFlags.Select(flag => flag.Name())),
                    ["flags"] = Json(e.Flags.ToDictionary(flag => flag.Name(), _ => true))
                };
                if (e.IsHero)
                {
                    entities[id.ToString()]!["skillUsed"] = e.SkillUsed;
                    entities[id.ToString()]!["skillCooldown"] = e.SkillCooldown;
                }
                if (e.BaseStats.Direction != e.Direction)
                    entities[id.ToString()]!["baseDirection"] = e.BaseStats.Direction;
                if (e.Order is { } order)
                    entities[id.ToString()]!["directionUntil"] = order.Duration;
            }
        }
        var input = PendingInput?.DeepClone();
        if (input != null && Number(input["player"]) != seat)
        {
            var options = input["options"]!.AsArray();
            for (int i = 0; i < options.Count; i++)
                if (Number(options[i]) == null) options[i] = null;
        }
        return new()
        {
            ["bundleId"] = BundleId,
            ["rules"] = Json(Rules),
            ["seq"] = Seq,
            ["round"] = Round,
            ["phase"] = Phase,
            ["priority"] = Priority,
            ["initiative"] = Initiative,
            ["firstPasser"] = FirstPasser,
            ["consecutivePasses"] = ConsecutivePasses,
            ["players"] = Json(Players),
            ["entities"] = entities,
            ["zones"] = zones,
            ["zoneCounts"] = counts,
            ["slots"] = Json(Slots),
            ["deployed"] = Json(Deployed),
            ["pendingInput"] = input,
            ["winner"] = Json(Winner)
        };
    }

    private static int HiddenHandId(int index) => -1 - index;

    public JsonArray ProjectEvents(int seat, JsonArray events)
    {
        var projected = events.DeepClone().AsArray();
        foreach (var item in projected.OfType<JsonObject>())
        {
            if ((string?)item["name"] is not ("card_drawn" or "card_added_to_hand")
                || Number(item["player"]) == Players[seat].BaseId) continue;
            item["cardId"] = null;
            int index = Zones[$"p{1 - seat}:hand"].IndexOf(Number(item["target"]) ?? -1);
            item["target"] = index >= 0 ? HiddenHandId(index) : null;
        }
        return projected;
    }

    /// <summary>One row per card. Slots enumerate all legal landing choices without multiplying actions.</summary>
    public JsonObject Legal(int seat)
    {
        var plays = new JsonArray();
        string? gate = ActionError(seat);
        int[] vacancies = Enumerable.Range(0, Slots[seat].Length).Where(i => Slots[seat][i] == null).ToArray();
        int slot = vacancies.FirstOrDefault();
        foreach (int id in Zones[$"p{seat}:hand"])
        {
            string[] missing = [];
            string? reason = gate ?? CardError(Entities[id], slot, out missing);
            plays.Add(new JsonObject
            {
                ["t"] = "play_card",
                ["card"] = id,
                ["slot"] = slot,
                ["slots"] = Json(vacancies),
                ["legal"] = reason == null,
                ["reason"] = reason,
                ["illegalReason"] = reason,
                ["missingColors"] = Json(missing),
                ["intent"] = new JsonObject { ["t"] = "play_card", ["player"] = seat, ["card"] = id, ["slot"] = slot }
            });
        }
        var pass = new JsonObject
        {
            ["t"] = "pass",
            ["card"] = null,
            ["slot"] = null,
            ["slots"] = new JsonArray(),
            ["legal"] = gate == null,
            ["reason"] = gate,
            ["illegalReason"] = gate,
            ["missingColors"] = new JsonArray(),
            ["intent"] = new JsonObject { ["t"] = "pass", ["player"] = seat }
        };
        var actions = plays.DeepClone().AsArray();
        actions.Add(pass.DeepClone());
        var skills = new JsonArray();
        foreach (int id in Slots[seat].OfType<int>())
        {
            var hero = Entities[id];
            if (hero.Definition?.Active is not { } skill) continue;
            JsonArray? options = null;
            string? reason = gate ?? SkillError(seat, hero, out options);
            skills.Add(new JsonObject
            {
                ["hero"] = id, ["cost"] = skill.Cost, ["cooldown"] = hero.SkillCooldown,
                ["legal"] = reason == null, ["reason"] = reason, ["options"] = options
            });
            if (reason != null) continue;
            // Each listed intent is complete, including its target or direction.
            for (int i = 0; i < (options?.Count ?? 1); ++i)
            {
                var intent = new JsonObject { ["t"] = "use_skill", ["hero"] = id };
                if (options != null) intent["chosen"] = options[i]!.DeepClone();
                actions.Add(new JsonObject { ["t"] = "use_skill", ["legal"] = true, ["intent"] = intent });
            }
        }
        var shifts = new JsonArray();
        if (gate == null)
        {
            foreach (int id in Slots[seat].OfType<int>())
            {
                var ally = Entities[id];
                int from = ally.Slot!.Value;
                foreach (int dest in new[] { from - 1, from + 1 })
                    if (ShiftError(seat, ally, dest) == null)
                        shifts.Add(new JsonObject { ["t"] = "shift", ["unit"] = id, ["slot"] = dest });
            }
            foreach (var move in shifts.OfType<JsonObject>())
                actions.Add(new JsonObject { ["t"] = "shift", ["legal"] = true, ["intent"] = move.DeepClone() });
        }
        var deploy = Phase == "deploy" && !Deployed[seat] ? Deployment(seat) : new DeploymentOptions([], [], 0);
        return new()
        {
            ["player"] = seat,
            ["playCard"] = plays,
            ["useSkill"] = skills,
            ["shift"] = shifts,
            ["pass"] = pass,
            ["actions"] = actions,
            ["deploy"] = new JsonObject
            {
                ["required"] = deploy.Required, ["heroes"] = Json(deploy.Heroes), ["slots"] = Json(deploy.Slots)
            }
        };
    }
}
