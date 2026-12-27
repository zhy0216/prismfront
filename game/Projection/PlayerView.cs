using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private static JsonNode? Json<T>(T value) => JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web);

    /// <summary>Produces a detached snapshot for one seat, hiding draw order, RNG and private picks.</summary>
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
                // The public roster names future heroes, but their entities are
                // unavailable until debut. Summon previews still need the count.
                if (FutureDebut(e)) continue;
                visible.Add(id);
                entities[id.ToString()] = VisibleEntity(e);
            }
        }
        var input = PendingInput?.DeepClone();
        if (input != null && Number(input["player"]) != seat)
        {
            var options = input["options"]!.AsArray();
            for (int i = 0; i < options.Count; i++)
                if (Number(options[i]) == null) options[i] = null;
        }
        var view = new JsonObject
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
            ["deckLists"] = new JsonArray(_startingDecks.Select((list, side) => DeckList(list, side, seat)).ToArray()),
            ["slots"] = Json(Slots),
            ["deployed"] = Json(Deployed),
            ["pendingInput"] = input,
            ["winner"] = Json(Winner)
        };
        if (_stars != null) view["stars"] = Json(_stars);
        if (_draft != null)
            view["draft"] = _draft.Setups is { } setups
                ? new JsonObject { ["picks"] = Json(_draft.Picks), ["setup"] = Json(setups[seat]) }
                : Json(_draft);
        return view;
    }

    private static JsonObject DeckList(StartingDeck original, int side, int viewer)
    {
        var list = new JsonObject();
        string deck = $"p{side}:deck", hand = $"p{side}:hand";
        foreach (var copies in original.Cards)
        {
            // Drawing never changes the opponent's counters. Playing a copy removes
            // it once, and bouncing it back to its original hand restores it.
            int inDeck = 0, inHand = 0;
            foreach (var card in copies)
            {
                if (card.Zone == deck) inDeck++;
                else if (card.Zone == hand) inHand++;
            }
            var entry = new JsonObject { ["total"] = copies.Count(), ["remaining"] = inDeck + inHand };
            if (side == viewer) entry["inHand"] = inHand;
            list[copies.Key] = entry;
        }
        return new() { ["heroes"] = Json(original.Heroes), ["cards"] = list };
    }

    private static JsonObject VisibleEntity(Entity e)
    {
        var visible = new JsonObject
        {
            ["id"] = e.Id,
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
            // Recall and deployment previews rebuild the hero from its fountain snapshot.
            ["enchants"] = (e.Slot != null || e.IsHero) && e.Enchantments.Count > 0
                ? new JsonArray(e.Enchantments.Select(a => a.Definition.Snapshot()).ToArray()) : null,
            // Preserve which flags survive if a temporary grant expires in a planning copy.
            ["baseFlags"] = e.Flags.SetEquals(e.BaseFlags) ? null : Json(e.BaseFlags.Select(flag => flag.Name())),
            ["flags"] = Json(e.Flags.ToDictionary(flag => flag.Name(), _ => true))
        };
        if (e.Slot != null && e.SpentAuraArmor != null)
        {
            visible["personalArmorSpent"] = e.PersonalArmorSpent;
            visible["spentAuraArmor"] = Json(e.SpentAuraArmor);
        }
        if (e.IsHero)
        {
            if (e.Copy != null) visible["heroCopy"] = Json(e.Copy);
            if (e.CopiesCreated > 0) visible["copiesCreated"] = e.CopiesCreated;
            visible["skillUsed"] = e.SkillUsed;
            visible["skillCooldown"] = e.SkillCooldown;
            if (e.PassiveCooldown > 0) visible["passiveCooldown"] = e.PassiveCooldown;
            if (e.PassiveUses > 0) visible["passiveUses"] = e.PassiveUses;
            if (e.Charges > 0) visible["charges"] = e.Charges;
            if (e.DeploymentBuff != null) visible["deploymentBuff"] = e.DeploymentBuff;
        }
        if (e.BaseStats.Direction != e.Direction)
            visible["baseDirection"] = e.BaseStats.Direction;
        if (e.Order is { } order)
        {
            visible["directionUntil"] = order.Duration;
            if (order.Forced) visible["forcedDirection"] = true;
        }
        return visible;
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
        int[] minionSlots = MinionSlots(seat).ToArray();
        int[] vacancies = minionSlots.Where(i => Slots[seat][i] == null).ToArray();
        foreach (int id in Zones[$"p{seat}:hand"])
        {
            var card = Entities[id];
            var slots = card.Definition!.Kind == "minion" ? minionSlots : vacancies;
            int slot = slots.FirstOrDefault();
            string[] missing = [];
            string? reason = gate ?? CardError(card, slot, out missing);
            plays.Add(new JsonObject
            {
                ["t"] = "play_card",
                ["card"] = id,
                ["slot"] = slot,
                ["slots"] = Json(slots),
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
        var towerSkill = LegalTowerSkill(seat, gate, shifts, actions);
        var deploy = Phase == "deploy" && !Deployed[seat] ? Deployment(seat) : new DeploymentOptions([], [], 0);
        var legal = new JsonObject
        {
            ["player"] = seat,
            ["playCard"] = plays,
            ["useSkill"] = skills,
            ["shift"] = shifts,
            ["towerSkills"] = new JsonArray(towerSkill),
            ["pass"] = pass,
            ["actions"] = actions,
            ["deploy"] = new JsonObject
            {
                ["required"] = deploy.Required, ["heroes"] = Json(deploy.Heroes), ["slots"] = Json(deploy.Slots)
            }
        };
        if (_draft != null)
        {
            legal["draft"] = Phase == "draft" && seat == Priority ? Json(_draft.Offers) : new JsonArray();
            if (Phase == "draft_setup" && !_draft.Setups![seat].Confirmed)
                legal["draftSetup"] = Json(TowerCosts.Keys);
        }
        return legal;
    }

    private JsonObject LegalTowerSkill(int seat, string? gate, JsonArray shifts, JsonArray actions)
    {
        string skill = Players[seat].TowerSkill;
        int cost = TowerCosts[skill];
        string? reason = gate ?? TowerSkillError(seat, skill, cost);
        void Offer(Entity? unit = null, int slot = -1)
        {
            if (TowerTargetError(seat, skill, unit, slot) != null) return;
            string kind = TowerActionKind(skill);
            var intent = new JsonObject { ["t"] = kind };
            if (skill != "shift") intent["skill"] = skill;
            if (unit != null) intent["unit"] = unit.Id;
            if (slot >= 0) intent["slot"] = slot;
            if (skill == "shift") shifts.Add(intent.DeepClone());
            actions.Add(new JsonObject { ["t"] = kind, ["legal"] = true, ["intent"] = intent });
        }
        if (reason == null)
        {
            int before = actions.Count;
            if (UntargetedTowerSkill(skill)) Offer();
            else if (skill is "shift" or "recall")
            {
                IEnumerable<int> candidates = skill == "shift" ? Slots[seat].OfType<int>() : Zones[$"p{seat}:fountain"];
                foreach (int id in candidates)
                    for (int dest = 0; dest < Slots[seat].Length; dest++) Offer(Entities[id], dest);
            }
            else
            {
                foreach (int id in Slots[seat].OfType<int>()) Offer(Entities[id]);
                if (skill == "purify")
                    foreach (int id in Slots[1 - seat].OfType<int>()) Offer(Entities[id]);
            }
            if (before == actions.Count) reason = "no_target";
        }
        return new()
        {
            ["skill"] = skill, ["cost"] = cost, ["uses"] = Players[seat].TowerUses,
            ["legal"] = reason == null, ["reason"] = reason
        };
    }
}
