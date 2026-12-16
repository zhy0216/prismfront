using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private void PrepareDeployment()
    {
        for (int seat = 0; seat < 2; seat++)
            Deployed[seat] = Deployment(seat).Heroes.Length == 0;
        Phase = Deployed.All(ready => ready) ? "actions" : "deploy";
    }

    private readonly record struct DeploymentOptions(int[] Heroes, int[] Slots, int Required);

    private bool FutureDebut(Entity hero) => hero.PlayOrder == 0 && hero.RespawnAt > Round;

    private bool CanDeployAt(int seat, int slot) => Slots[seat][slot] is not int id || Entities[id].IsHero;

    // Empty slots determine the minimum. Replacing a hero is always optional,
    // even on a full row. Deferred heroes keep their place in the queue.
    private DeploymentOptions Deployment(int seat)
    {
        var row = Slots[seat];
        int[] slots = Enumerable.Range(0, row.Length)
            .Where(i => CanDeployAt(seat, i)).ToArray();
        int[] heroes = Zones[$"p{seat}:fountain"].Where(id => Entities[id].RespawnAt <= Round)
            .Take(slots.Length).ToArray();
        return new(heroes, slots, Math.Min(heroes.Length, row.Count(id => id == null)));
    }

    private string? Deploy(int seat, JsonArray? picks)
    {
        if (Phase != "deploy") return "wrong_phase";
        if (Deployed[seat]) return "invalid_choice";

        var offer = Deployment(seat);
        if (picks == null || picks.Count < offer.Required || picks.Count > offer.Heroes.Length) return "invalid_choice";
        var available = offer.Heroes[..picks.Count];
        var slotsByHero = new Dictionary<int, int>();
        foreach (var node in picks)
        {
            if (node is not JsonObject pick || Number(pick["hero"]) is not int hero || !Entities.ContainsKey(hero))
                return "unknown_entity";
            if (!available.Contains(hero)) return "wrong_zone";
            if (Number(pick["slot"]) is not int slot) return "invalid_slot";
            if (slot < 0 || slot >= Slots[seat].Length) return "invalid_slot";
            if (!offer.Slots.Contains(slot)) return "slot_occupied";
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
        Phase = "actions";
        if (_picks.All(placements => placements.Count == 0)) return;
        // Reveal in seat order so the faster submission has no trigger advantage.
        foreach (var placements in _picks)
        {
            foreach (var (hero, slot) in placements) DeployHero(Entities[hero], slot);
            placements.Clear();
        }
        ResolveDeaths();
        Effects.TriggerEvent("hero_deployed");
    }

    // Both players' choices stay private until reveal. Planning copies use the
    // same replacement rule when scoring a tentative deployment.
    internal void DeployHero(Entity hero, int slot)
    {
        if (Slots[hero.Owner][slot] is int previous) Bounce(hero.Id, Entities[previous]);
        hero.ResetToPrintedStats();
        Move(hero.Id, "board", slot);
        Effects.OnDeployment(hero);
    }
}
