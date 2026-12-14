using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private void PrepareDeployment()
    {
        for (int seat = 0; seat < 2; seat++)
            Deployed[seat] = Deployment(seat).Length == 0;
        Phase = Deployed.All(ready => ready) ? "actions" : "deploy";
    }

    // The fountain starts in deck order. Fallen heroes rejoin at the back.
    // A full row defers the remaining heroes without losing their place.
    private int[] Deployment(int seat) => Zones[$"p{seat}:fountain"]
        .Where(id => Entities[id].RespawnAt <= Round)
        .Take(Slots[seat].Count(id => id == null)).ToArray();

    private string? Deploy(int seat, JsonArray? picks)
    {
        if (Phase != "deploy") return "wrong_phase";
        if (Deployed[seat]) return "invalid_choice";

        var available = Deployment(seat);
        if (picks == null || picks.Count != available.Length) return "invalid_choice";
        var slotsByHero = new Dictionary<int, int>();
        foreach (var node in picks)
        {
            if (node is not JsonObject pick || Number(pick["hero"]) is not int hero || !Entities.ContainsKey(hero))
                return "unknown_entity";
            if (!available.Contains(hero)) return "wrong_zone";
            if (Number(pick["slot"]) is not int slot) return "invalid_slot";
            if (SlotError(seat, slot) is string error) return error;
            if (slotsByHero.ContainsKey(hero) || slotsByHero.ContainsValue(slot)) return "slot_occupied";
            slotsByHero.Add(hero, slot);
        }

        // Keep the fountain's order even when the submitted picks arrive in reverse.
        _picks[seat] = available.Select(hero => (hero, slotsByHero[hero])).ToList();
        Deployed[seat] = true;
        if (Deployed.All(ready => ready)) RevealDeployments();
        return null;
    }

    private void RevealDeployments()
    {
        // Reveal in seat order so the faster submission has no trigger advantage.
        foreach (var placements in _picks)
        {
            foreach (var (hero, slot) in placements)
            {
                var unit = Entities[hero];
                unit.ResetForDeployment();
                Move(hero, "board", slot);
            }
            placements.Clear();
        }
        Phase = "actions";
        Effects.RefreshStats();
        Effects.TriggerEvent("hero_deployed");
    }
}
