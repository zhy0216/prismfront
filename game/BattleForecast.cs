using System.Text.Json.Nodes;

namespace Prismfront;

internal record AttackLine(int Seat, int Slot, int Direction, int Amount, bool Open, int Overflow = 0);
internal record Reinforcement(int Seat, int Slot, string Card, int Attack, int Armor)
{
    internal static Reinforcement FromSpawn(int owner, JsonObject spawn) => new(owner, (int)spawn["slot"]!,
        (string)spawn["cardId"]!, (int)spawn["attack"]!, (int)spawn["armor"]!);
}
internal record Forecast(List<AttackLine> Attacks, int[] BaseDamage, HashSet<int> Fallen, int? Landing,
    JsonObject[] BeforeCombat, Dictionary<int, Reinforcement> Summons);

public sealed partial class GameMatch
{
    internal int[]? ProjectedDeckCounts { get; }

    // Rebuild just the public board in play order. No deck, opponent hand,
    // seed from the match or hidden picks. Tokens get the same IDs as in play:
    // every existing entity is counted in exactly one zone, including hidden ones.
    internal GameMatch(JsonObject view)
    {
        _rng = new(0);
        Round = (int)view["round"]!;
        Initiative = (int)view["initiative"]!;
        Priority = (int)view["priority"]!;
        Phase = "actions";
        var counts = view["zoneCounts"]!.AsObject();
        _nextId = 1 + counts.Sum(pair => (int)pair.Value!);
        ProjectedDeckCounts = new int[2];
        for (int side = 0; side < 2; side++)
        {
            ProjectedDeckCounts[side] = (int)counts[$"p{side}:deck"]!;
            Slots[side] = new int?[view["slots"]![side]!.AsArray().Count];
            foreach (string zone in ZoneTypes) Zones[$"p{side}:{zone}"] = [];
            int nexus = (int)view["players"]![side]!["baseId"]!;
            var player = view["players"]![side]!;
            Players[side] = new(nexus) { Crystals = (int)player["crystals"]!, Shifted = (bool)player["shifted"]! };
            CopyVisible(view, nexus);
            foreach (var id in view["zones"]![$"p{side}:board"]!.AsArray())
                CopyVisible(view, (int)id!);
        }
        Effects.Refresh(this);
    }

    private Entity CopyVisible(JsonObject view, int id)
    {
        var visible = view["entities"]![id.ToString()]!;
        string card = (string)visible["cardId"]!;
        string zone = (string)visible["zone"]!;
        var unit = new Entity(id, card, (int)visible["owner"]!, zone, Tags(card))
        {
            Damage = (int)visible["damage"]!,
            ArmorSpent = (int)visible["tags"]!["armor"]! - (int)visible["armorLeft"]!,
            SkillCooldown = (int?)visible["skillCooldown"] ?? 0,
            SkillUsed = (bool?)visible["skillUsed"] ?? false,
            Slot = (int?)visible["slot"],
            PlayOrder = _nextOrder++
        };
        unit.Base["direction"] = (int?)visible["baseDirection"] ?? (int)visible["tags"]!["direction"]!;
        if (visible["baseFlags"] is JsonArray innate)
            foreach (var flag in innate) unit.BaseFlags.Add((string)flag!);
        else
            foreach (var flag in visible["flags"]!.AsObject()) unit.BaseFlags.Add(flag.Key);
        if (visible["enchants"] is JsonArray enchants)
            foreach (var key in enchants)
                unit.Enchantments.Add(new((string)key!, id, Enchantments.GetProperty((string)key!).GetProperty("duration").GetString()!));
        Entities.Add(id, unit);
        Zones[zone].Add(id);
        if (unit.Slot is int slot) Slots[unit.Owner][slot] = id;
        return unit;
    }

    // Start a candidate move or reconstruct an unfinished choice. Only the
    // selected hand card is copied, and its cost/entry effect happens once.
    internal static GameMatch? Trial(JsonObject view, int mover = 0, int slot = -1, int skill = 0, JsonNode? choice = null)
    {
        var copy = new GameMatch(view);
        if (skill != 0)
        {
            if ((string?)view["phase"] != "actions" || view["pendingInput"] != null ||
                !copy.Entities.TryGetValue(skill, out var hero) ||
                copy.UseSkill(copy.Priority, hero, choice) != null) return null;
        }
        else if (mover != 0)
        {
            if (copy.Entities.ContainsKey(mover))
            {
                var unit = copy.Entities[mover];
                if (copy.ShiftError(unit.Owner, unit, slot) != null) return null;
                copy.Shift(unit, slot);
            }
            else
            {
                var card = copy.CopyVisible(view, mover);
                if (Kind(card) != "spell" && copy.SlotError(card.Owner, slot) != null) return null;
                copy.Play(card, slot);
            }
        }
        else if (view["pendingInput"] is { } prompt)
        {
            int id = (int)prompt["source"]!;
            if (!copy.Entities.ContainsKey(id)) copy.CopyVisible(view, id);
            copy.Effects.Play(copy, id);
            if (prompt["firstTarget"] is { } first) copy.Effects.Respond(copy, first);
        }
        return copy;
    }

    // Assume both sides pass. Resolve combat-start effects before locking arrows,
    // and stop after the strike wave and its reactions, before next-round fatigue.
    internal static Forecast? Predict(JsonObject view, int mover = 0, int slot = -1, JsonNode? choice = null, int skill = 0,
        JsonNode? firstTarget = null)
    {
        var copy = Trial(view, mover, slot, skill, choice);
        if (copy == null) return null;
        if (firstTarget != null && copy.PendingInput != null) copy.Effects.Respond(copy, firstTarget);
        if (choice != null && copy.PendingInput != null) copy.Effects.Respond(copy, choice);
        if (copy.PendingInput != null) return null;

        int? landing = mover == 0 ? null : copy.Entities[mover].Slot;
        var strikes = copy.Winner == null ? copy.BeginCombat() : [];
        var beforeCombat = copy.EventLog.OfType<JsonObject>().ToArray();
        var summons = new Dictionary<int, Reinforcement>();
        foreach (var e in beforeCombat)
            if ((string?)e["name"] == "unit_summoned" && e["source"] != null)
            {
                int id = (int)e["target"]!;
                summons[id] = Reinforcement.FromSpawn(copy.Entities[id].Owner, e);
            }
        List<AttackLine> lines = [];
        foreach (var hit in strikes)
        {
            var source = copy.Entities[hit.Attacker];
            int origin = source.Slot!.Value;
            int? dest = copy.Entities[hit.Target].Slot;
            lines.Add(new(source.Owner, origin, dest - origin ?? source.Tags["direction"], hit.Amount, dest == null));
        }
        if (copy.Winner == null) copy.Effects.Strikes(copy, strikes);
        foreach (var hit in copy.EventLog.Skip(beforeCombat.Length).OfType<JsonObject>())
            if (hit["overflowFrom"] != null)
            {
                int i = strikes.FindIndex(s => s.Attacker == (int)hit["source"]!);
                lines[i] = lines[i] with { Overflow = (int)hit["amount"]! };
            }
        int[] loss = copy.Players.Select(p => copy.Entities[p.BaseId].Damage -
            (int)view["entities"]![p.BaseId.ToString()]!["damage"]!).ToArray();
        var dead = copy.EventLog.OfType<JsonObject>().Where(e => (string?)e["name"] is "unit_died" or "hero_died")
            .Select(e => (int)e["target"]!).ToHashSet();
        return new(lines, loss, dead, landing, beforeCombat, summons);
    }
}
