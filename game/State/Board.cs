using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    internal Entity Create(int seat, string key, string zone, HeroCopy? copy = null)
    {
        var unit = new Entity(_nextId++, key, seat, $"p{seat}:{zone}", Rules.BaseHp, copy);
        Entities.Add(unit.Id, unit);
        Zones[unit.Zone].Add(unit.Id);
        return unit;
    }

    internal bool Move(int id, string zone, int slot = -1, int? source = null)
    {
        var unit = Entities[id];
        int seat = unit.Owner;
        if (zone == "board" && SlotError(seat, slot) != null) return false;
        int? previous = unit.Slot;
        if (previous.HasValue)
        {
            LeaveSlot(unit, previous.Value);
            Slots[seat][previous.Value] = null;
        }
        string destination = $"p{seat}:{zone}";
        if (unit.Zone != destination)
        {
            Zones[unit.Zone].Remove(id);
            Zones[destination].Add(id);
            unit.Zone = destination;
        }
        unit.Slot = null;
        if (zone != "board") return true;

        unit.Slot = slot;
        Slots[seat][slot] = id;
        if (previous.HasValue)
        {
            Moved(unit, previous.Value);
            return true;
        }
        unit.PlayOrder = _nextOrder++;
        if (unit.Direction != 0 && ResolveDirection(unit, unit.Direction) == 0) unit.ClearAim();
        if (unit.HasTaunt) Taunt(unit);
        bool hero = unit.IsHero;
        var entry = new JsonObject
        {
            ["name"] = hero ? "hero_deployed" : "unit_summoned",
            ["player"] = Players[seat].BaseId,
            ["target"] = id,
            ["cardId"] = unit.CardId,
            ["slot"] = slot
        };
        if (!hero || source != null) entry["source"] = source;
        EventLog.Add(entry);
        if (!hero) Effects.OnMinionEntered(unit);
        if (source != null)
        {
            // A token may die and lose its auras before the next visible frame.
            Effects.RefreshStats();
            entry["attack"] = unit.Attack;
            entry["armor"] = unit.ArmorLeft;
            entry["health"] = unit.CurrentHealth;
        }
        return true;
    }

    // Invalidate orders before the slot can be reused, including atomic swaps.
    internal void LeaveSlot(Entity unit, int from)
    {
        unit.ClearAim();
        var enemies = Slots[1 - unit.Owner];
        if (enemies.ElementAtOrDefault(from - 1) is int left) Entities[left].ClearAim(1);
        if (enemies.ElementAtOrDefault(from + 1) is int right) Entities[right].ClearAim(-1);
    }

    internal void Bounce(int source, Entity unit)
    {
        if (unit.Slot is not int slot || unit.IsDead) return;
        // Summon-only minions have no printed cost and cannot be played from hand.
        string destination = unit.IsHero ? "fountain" : unit.Definition!.Cost == null ? "graveyard" : "hand";
        Move(unit.Id, destination);
        // Drop positional auras, keeping wounds, spent armor and personal effects.
        unit.RestorePersonalStats();
        var entry = new JsonObject
        {
            ["name"] = "unit_bounced", ["source"] = source, ["target"] = unit.Id,
            ["player"] = Players[unit.Owner].BaseId, ["cardId"] = unit.CardId,
            ["slot"] = slot, ["destination"] = destination
        };
        if (unit.IsHero)
        {
            unit.RespawnAt = Round + 1;
            entry["respawnAt"] = unit.RespawnAt;
        }
        EventLog.Add(entry);
    }

    internal void Moved(Entity unit, int from)
    {
        EventLog.Add(new JsonObject
        {
            ["name"] = "unit_moved", ["target"] = unit.Id, ["fromSlot"] = from, ["toSlot"] = unit.Slot
        });
        Effects.TriggerEvent("unit_moved", unit.Id, from);
    }

    internal void Recruit(Entity hero, Entity sacrifice, Entity recruit)
    {
        if (sacrifice.IsHero || sacrifice.Owner != hero.Owner || sacrifice.Slot is not int slot ||
            recruit.IsHero || recruit.Owner == hero.Owner || recruit.Slot is not int from) return;
        int id = recruit.Id;
        // The two departures and the change of control are one operation. Keep
        // injuries, spent armor and attached effects without replaying entry effects.
        sacrifice.Damage = sacrifice.MaxHealth;
        Move(sacrifice.Id, "graveyard");
        EventLog.Add(new JsonObject { ["name"] = "unit_died", ["target"] = sacrifice.Id, ["slot"] = slot });
        LeaveSlot(recruit, from);
        Slots[recruit.Owner][from] = null;
        Zones[recruit.Zone].Remove(id);
        recruit.Owner = hero.Owner;
        recruit.Slot = slot;
        recruit.Zone = hero.Zone;
        recruit.PlayOrder = _nextOrder++;
        Zones[recruit.Zone].Add(id);
        Slots[recruit.Owner][slot] = id;
        EventLog.Add(new JsonObject
        {
            ["name"] = "unit_recruited", ["source"] = hero.Id, ["target"] = id, ["slot"] = slot,
            ["player"] = Players[hero.Owner].BaseId, ["sacrifice"] = sacrifice.Id, ["fromSlot"] = from
        });
        Effects.OnMinionEntered(recruit);
    }

    internal bool Draw(int seat)
    {
        // Public planning copies can count potential draws, never see their faces.
        if (ProjectedDeckCounts != null)
        {
            if (ProjectedDeckCounts[seat] == 0) return false;
            ProjectedDeckCounts[seat]--;
            return true;
        }
        var deck = Zones[$"p{seat}:deck"];
        if (deck.Count == 0) return false;
        int id = deck[0];
        Move(id, "hand");
        EventLog.Add(new JsonObject
        {
            ["name"] = "card_drawn",
            ["player"] = Players[seat].BaseId,
            ["target"] = id,
            ["cardId"] = Entities[id].CardId
        });
        return true;
    }
}
