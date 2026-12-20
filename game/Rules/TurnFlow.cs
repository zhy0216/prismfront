using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private void BeginRound()
    {
        Round++;
        Phase = "round_start";
        EventLog.Add(new JsonObject { ["name"] = "round_began", ["round"] = Round });

        if (Round > 1) UpdateInitiative();
        FirstPasser = null;
        ConsecutivePasses = 0;
        Priority = Initiative;

        ReadOnlySpan<int> seats = [Initiative, 1 - Initiative];
        RefreshUnitsForRound();
        PreparePlayersForRound(seats);
        DrawForRound(seats);
        if (Winner != null) return;

        Effects.TriggerEvent("round_began");
        if (Winner == null) PrepareDeployment();
    }

    // One automatic window per round, even when neither player has heroes to place.
    // Mid-round deployments (recall and hero copies) never reopen it.
    internal void FinishDeployment(bool heroesPlaced)
    {
        if (heroesPlaced)
        {
            ResolveDeaths();
            if (Winner != null) return;
            Effects.TriggerEvent("hero_deployed");
            if (Winner != null) return;
        }

        Phase = "pre_round";
        EventLog.Add(new JsonObject { ["name"] = "pre_round", ["round"] = Round });
        Effects.TriggerEvent("pre_round");
        if (Winner == null) Phase = "actions";
    }

    private void UpdateInitiative()
    {
        switch (Rules.Initiative)
        {
            case MatchRules.ActionOrder:
                Initiative = Priority;
                break;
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

    private void RefreshUnitsForRound()
    {
        foreach (var unit in Entities.Values)
        {
            // Time in the fountain counts. Returning never resets a long cooldown.
            unit.SkillUsed = false;
            // Only round-limited passives spend uses that need replenishing.
            if (unit.Definition?.Triggers is [{ Limit: > 0 }]) unit.PassiveUses = 0;
            if (unit.PassiveCooldown > 0) unit.PassiveCooldown--;
            // All three heroes start cooling down together, before the first deployment.
            if (Round == 1 && unit.Definition?.Active is { } skill) unit.SkillCooldown = skill.Cooldown;
            else if (unit.SkillCooldown > 0) unit.SkillCooldown--;
            if (unit.Slot != null) unit.RefillArmor();
        }
    }

    private void PreparePlayersForRound(ReadOnlySpan<int> seats)
    {
        int cap = Rules.Crystals.Capacity(Round);
        foreach (int seat in seats)
        {
            var player = Players[seat];
            player.TowerUses = 0;
            player.QuickReady = false;
            player.CrystalCap = cap;
            RestoreCrystals(seat, cap);
        }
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

    private void DrawForRound(ReadOnlySpan<int> seats)
    {
        // Draw for both players first, then resolve fatigue in initiative order.
        var fatigue = new List<(int BaseId, int Amount)>();
        var deck = Rules.Deck;
        foreach (int seat in seats)
        {
            var player = Players[seat];
            for (int draw = 0; draw < deck.DrawPerRound; draw++)
            {
                if (Draw(seat) || !deck.Fatigue) continue;
                player.Fatigue++;
                fatigue.Add((player.BaseId, player.Fatigue));
            }
        }
        foreach (var hit in fatigue)
        {
            DealDamage(0, hit.BaseId, hit.Amount);
            ResolveDeaths();
            if (Winner != null) return;
        }
    }

    private void Pass(int seat)
    {
        EventLog.Add(new JsonObject { ["name"] = "player_passed", ["player"] = Players[seat].BaseId });
        FirstPasser ??= seat;
        // Even the final pass hands over priority. Combat still uses this round's initiative.
        Priority = 1 - seat;
        ConsecutivePasses++;
        if (ConsecutivePasses < Rules.Pass.CombatAfterConsecutivePasses) return;
        ResolveRound();
        if (Winner == null) BeginRound();
    }
}
