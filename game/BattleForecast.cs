using System.Text.Json.Nodes;

namespace Prismfront;

internal record AttackLine(int Seat, int Slot, int Direction, int Amount, bool Open);
internal record Forecast(List<AttackLine> Attacks, int[] BaseDamage, HashSet<int> Fallen, int? Landing,
    JsonObject[] BeforeCombat);

public sealed partial class GameMatch
{
    // Rebuild just the public board in play order. The planning copy never has
    // a deck, an opponent hand, a seed from the match, or access to hidden picks.
    private GameMatch(JsonObject view)
    {
        _rng = new(0);
        Round = (int)view["round"]!;
        Initiative = (int)view["initiative"]!;
        Priority = (int)view["priority"]!;
        Phase = "actions";
        for (int side = 0; side < 2; side++)
        {
            Slots[side] = new int?[view["slots"]![side]!.AsArray().Count];
            foreach (string zone in ZoneTypes) Zones[$"p{side}:{zone}"] = [];
            int nexus = (int)view["players"]![side]!["baseId"]!;
            Players[side] = new(nexus);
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
            Slot = (int?)visible["slot"],
            PlayOrder = _nextOrder++
        };
        unit.Base["direction"] = (int)visible["tags"]!["direction"]!;
        foreach (var flag in visible["flags"]!.AsObject()) unit.BaseFlags.Add(flag.Key);
        if (visible["enchants"] is JsonArray enchants)
            foreach (var key in enchants)
                unit.Enchantments.Add(new((string)key!, id, Enchantments.GetProperty((string)key!).GetProperty("duration").GetString()!));
        Entities.Add(id, unit);
        Zones[zone].Add(id);
        if (unit.Slot is int slot) Slots[unit.Owner][slot] = id;
        return unit;
    }

    // Assume both sides pass after the hovered play. Resolve the same battlecries,
    // interceptors, simultaneous hits and reactions used in the live game. A
    // choice with no definite outcome yet (e.g. left/right) has no forecast.
    internal static Forecast? Predict(JsonObject view, int mover = 0, int slot = -1, JsonNode? choice = null)
    {
        var copy = new GameMatch(view);
        if (mover != 0)
        {
            if (copy.Entities.ContainsKey(mover))
            {
                if (!copy.Move(mover, "board", slot)) return null;
                copy.Deaths();
            }
            else copy.Play(copy.CopyVisible(view, mover), slot);
        }
        else if (view["pendingInput"] is { } prompt)
        {
            if (choice == null) return null;
            int id = (int)prompt["source"]!;
            if (!copy.Entities.ContainsKey(id)) copy.CopyVisible(view, id);
            copy.Effects.Play(copy, id);
            if (prompt["firstTarget"] is { } first) copy.Effects.Respond(copy, first);
            copy.Effects.Respond(copy, choice);
        }
        if (copy.PendingInput != null) return null;

        int? landing = mover == 0 ? null : copy.Entities[mover].Slot;
        var beforeCombat = copy.EventLog.OfType<JsonObject>().ToArray();
        List<AttackLine> lines = [];
        if (copy.Winner == null)
        {
            copy.Phase = "combat";
            copy.Effects.Event(copy, "combat_began");
            var strikes = copy.PlanStrikes();
            foreach (var hit in strikes)
            {
                var source = copy.Entities[hit.Attacker];
                lines.Add(new(source.Owner, source.Slot!.Value, source.Tags["direction"], hit.Amount,
                    hit.Target == copy.Players[1 - source.Owner].BaseId));
            }
            copy.Effects.Strikes(copy, strikes);
        }
        int[] loss = copy.Players.Select(p => copy.Entities[p.BaseId].Damage -
            (int)view["entities"]![p.BaseId.ToString()]!["damage"]!).ToArray();
        var dead = copy.EventLog.OfType<JsonObject>().Where(e => (string?)e["name"] is "unit_died" or "hero_died")
            .Select(e => (int)e["target"]!).ToHashSet();
        return new(lines, loss, dead, landing, beforeCombat);
    }
}
