using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void HuntAndInitiative()
    {
        var game = SkillField("LIONESS");
        var assassin = game.Entities[63];
        var foe = game.Entities[66];
        Cast(game, "R17", 63);
        Cast(game, "R69", 63);
        Check(foe.Damage == 2 * assassin.Attack && foe.Slot == null && assassin.Damage == foe.Attack,
            "attack bonuses double against heroes but a normal duel still trades");

        game = SkillField("LIONESS");
        game.Move(66, "board", 2);
        var guard = Place(game, "G51", 1, 5);
        var preview = GameMatch.Predict(game.View(0))!;
        Check(preview.Attacks.Single(a => a.Seat == 0 && a.Slot == 4) is { Direction: 1, Amount: 4 },
            "taunting minions do not take critical damage");
        game.ResolveRound();
        Check(guard.Damage == 3, "armor absorbs a normal attack on a minion");

        game = SkillField("LIONESS");
        foe = game.Entities[66];
        game.Move(66, "board", 2);
        foe.BaseStats = foe.BaseStats with { Armor = 2 };
        game.Effects.RefreshStats();
        Check(game.Submit(0, Skill(63, 67)).Reason == "invalid_choice", "cannot blink into an occupied lane");
        var view = game.View(0);
        preview = GameMatch.Predict(view, skill: 63, choice: 66)!;
        Check(preview.Fallen.Contains(66) && preview.Attacks.All(a => a.Seat != 1 || a.Slot != 2) &&
            preview.Attacks.Single(a => a.Seat == 0 && a.Slot == 2).Amount == 8, "forecast removes the lethal victim's arrow");
        Use(game, 66);
        game.ResolveRound();
        Check(foe.ArmorLeft == 0 && foe.Damage == 6 && game.Entities[63].Damage == 0 &&
            !game.Entities[63].HasQuickstrike, "crit precedes armor and a lethal quickstrike cancels the reply");

        game = SkillField("LIONESS");
        game.Entities[63].BaseFlags.Add(UnitFlag.Quickstrike);
        game.Entities[66].BaseFlags.Add(UnitFlag.Quickstrike);
        game.Effects.RefreshStats();
        Cast(game, "R69", 63);
        Check(game.Entities[63].Damage == 3 && game.Entities[66].Slot == null, "equal speeds trade");
        game = SkillField("LIONESS");
        game.Entities[63].BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        Check(GameMatch.Predict(game.View(0))!.Attacks.Single(a => a.Seat == 0 && a.Slot == 4).Amount == 4,
            "silence removes the printed crit from planning copies");
    }

    private static void MirrorAndRecruitment()
    {
        var game = SkillField("BLUE");
        var blink = new JsonObject { ["slot"] = 0 };
        var preview = GameMatch.Predict(game.View(0), skill: 63, choice: blink)!;
        Check(preview.Summons.Single().Value is { Slot: 4, Card: "PF1_ECHO" } &&
            (int)preview.PreviewUnits[63]["slot"]! == 0, "slot zero and the vacated slot are distinct");
        Use(game, blink);
        int echo = game.Slots[0][4]!.Value;
        game.Move(66, "board", 2);
        game.Entities[echo].BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        var expiry = GameMatch.Predict(game.View(0))!;
        Check(!expiry.SurvivorHealth.ContainsKey(echo) && !expiry.Fallen.Contains(echo),
            "a fleeting echo disappears without counting as a death in the forecast");
        game.ResolveRound();
        Check(game.Entities[echo].Zone == "p0:graveyard" && game.Slots[0][4] == null,
            "a surviving silenced echo still disappears");

        game = SkillField("GREEN");
        var victim = Place(game, "BUD", 0, 3);
        var costly = Place(game, "G51", 1, 3);
        var minion = Place(game, "G02", 1, 5);
        var pick = new JsonObject { ["target"] = victim.Id, ["second"] = minion.Id };
        minion.Damage = 1;
        game.Entities[63].Damage = 2;
        game.EventLog.Clear();
        int hand = game.Zones["p0:hand"].Count;
        var before = game.View(0);
        Check(game.Submit(0, Skill(63, victim.Id)).Reason == "invalid_choice" &&
            game.Submit(0, Skill(63, new JsonObject { ["target"] = victim.Id, ["second"] = 66 })).Reason == "invalid_choice" &&
            JsonNode.DeepEquals(before, game.View(0)), "incomplete and hero targets do not consume the sacrifice");
        var forecast = GameMatch.Predict(before, skill: 63, choice: pick)!;
        Check(forecast.Fallen.Contains(victim.Id) && (int)forecast.PreviewUnits[minion.Id]["owner"]! == 0 &&
            minion.Owner == 1 && game.Slots[1][5] == minion.Id, "ownership changes in the preview only");
        var result = Use(game, pick);
        Check(game.Entities[63].Damage == 2 && minion.Damage == 1 && minion.Owner == 0 && minion.Zone == "p0:board" && game.Slots[0][3] == minion.Id &&
            game.Slots[1][5] == null && game.Slots[1][3] == costly.Id && victim.Zone == "p0:graveyard" &&
            !result.Any(e => (string?)e!["name"] is "unit_summoned" or "card_played"), "change control without replaying entry effects");
        game.Bounce(63, minion);
        Check(minion.Zone == "p0:hand" && game.Zones["p0:hand"].Count == hand + 1 &&
            game.View(1)["entities"]![minion.Id.ToString()] == null, "return to the new owner's private hand");
    }

    private static void MirrorCopies()
    {
        var game = SkillField("MIRROR", "GREEN");
        var envoy = game.Entities[63];
        Cast(game, "R17", envoy.Id);
        Cast(game, "R16", envoy.Id);
        const int copiedAttack = 9; // Envoy 3, permanent drum +2, temporary anthem +4.
        Check(envoy.Attack == copiedAttack, "the drum and anthem stack before copying");
        envoy.Damage = 2;
        envoy.ArmorSpent = 1;
        static JsonObject Slot(int lane) => new() { ["slot"] = lane };
        var before = game.View(0);
        Check(!game.Submit(0, Skill(63, 66)).Ok &&
            !game.Submit(0, Skill(63, Slot(4))).Ok &&
            JsonNode.DeepEquals(before, game.View(0)), "only empty friendly slots are legal");
        var preview = GameMatch.Predict(before, skill: 63, choice: Slot(0))!;
        var (id, projected) = preview.PreviewUnits.Single();
        Check((int)projected["heroCopy"]!["number"]! == 1 &&
            preview.Attacks.Any(a => a is { Seat: 0, Slot: 0, Amount: copiedAttack }) &&
            JsonNode.DeepEquals(before, game.View(0)), "preview copies the boosted attack without spending a cast");
        var mirror = Use(game, Slot(0));
        Check(mirror.All(e => (string?)e!["name"] != "pre_round"), "creating a hero copy never repeats pre-round");
        var copy = game.Entities[id];
        Check(game.Players[0].Crystals == 1 && envoy.SkillCooldown == 3 && game.Priority == 1 &&
            copy.IsHero && copy.Slot == 0 && envoy.Slot == 4 && copy.Attack == copiedAttack && copy.MaxHealth == 5 &&
            copy.CurrentHealth == 3 && copy.Armor == 2 && copy.ArmorLeft == 1 &&
            JsonNode.DeepEquals(projected, game.View(1)["entities"]![id.ToString()]),
            "four mana copies health, wounds and armor including spent armor, visible to both seats");
        var planning = new GameMatch(game.View(1));
        Check(planning.Entities[id].Attack == copiedAttack && planning.Entities[id].Definition!.Active == null,
            "public planning copies keep the new hero's stats and lack of skills");
        Pass(game);
        Check(!game.Legal(0)["useSkill"]!.AsArray().Any(row => (int)row!["hero"]! == id) &&
            !game.Submit(0, Skill(id, Slot(1))).Ok, "a copy cannot copy itself");
        Cast(game, "R17", id);
        Check(copy.Attack == copiedAttack + 2 && envoy.Attack == copiedAttack, "the new hero can be buffed independently");
        var silence = game.Create(1, "PF1_B03", "graveyard");
        game.Effects.Play(silence.Id);
        game.Effects.Respond(id);
        Check(copy.IsSilenced && copy.Attack == copiedAttack, "silence immediately dispels the copy's own enchantment");
        game.Effects.Expire("end_of_round");
        Check(!copy.IsSilenced && copy.Slot == 0 && copy.Attack == copiedAttack && copy.CurrentHealth == 3 &&
            copy.Armor == 2 && envoy.Attack == 5 && envoy.Armor == 0,
            "only the original loses the anthem's attack and armor at round end");
        envoy.Damage = envoy.MaxHealth;
        game.ResolveDeaths();
        Check(game.HasHeroColor(0, "blue"), "the copy independently unlocks blue cards");
        copy.Damage = copy.MaxHealth;
        game.ResolveDeaths();
        Check(copy.Zone == "p0:fountain" && copy.RespawnAt == 3, "a fallen copy rests like any hero");
        void AdvanceTo(int round)
        {
            while (game.Round < round || game.Phase == "deploy")
            {
                int seat = MatchBot.Actor(game);
                Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            }
            if (game.Priority == 1) Pass(game);
        }
        AdvanceTo(3);
        Check(copy.CurrentHealth == 5 && copy.ArmorLeft == 2 && copy.Attack == copiedAttack && !copy.IsSilenced &&
            copy.Slot != null && copy.Definition!.Active == null, "redeployment heals the same skillless hero");
        Check(envoy.Attack == 5 && envoy.CurrentHealth == 5 && envoy.Armor == 0,
            "returning from death keeps the permanent drum and loses the temporary combat buff");
        Check(game.Submit(0, Skill(63, Slot(7))).Reason == "skill_cooldown",
            "redeployment does not reset the original hero's cooldown");
        Check(game.Move(envoy.Id, "board", 6), "keep the envoy clear of the next enemy strike");
        AdvanceTo(4);
        var next = GameMatch.Predict(game.View(0), skill: 63, choice: Slot(7))!;
        Check((int)next.PreviewUnits.Single().Value["heroCopy"]!["number"]! == 2, "preview shows the next portrait");
        Use(game, Slot(7));
        Check(game.Entities[game.Slots[0][7]!.Value].Copy?.Number == 2 && copy.Slot != null,
            "a second cast gets the next portrait and does not replace the older hero");

        game = SkillField("MIRROR");
        for (int i = 0; i < 9; i++)
            if (game.Slots[0][i] == null) Place(game, "G03", 0, i);
        Check(game.Submit(0, Skill(63, Slot(0))).Reason == "no_target" && game.Players[0].Crystals == 5 &&
            game.Entities[63].SkillCooldown == 0, "a full board blocks copying without spending mana or cooldown");
    }

    private static void RapidDeployment()
    {
        var game = SkillField("RIDER");
        var rider = game.Entities[63];
        rider.Damage = rider.MaxHealth;
        game.ResolveDeaths();
        Check(rider.Slot == null && rider.RespawnAt == 2 && rider.PassiveCooldown == 2 && rider.DeploymentBuff != null,
            "death queues a rapid return and starts the two-round cooldown");
        Pass(game);
        Pass(game);
        var copy = new GameMatch(game.View(0));
        var arrival = copy.CopyVisible(game.View(0), rider.Id);
        copy.DeployHero(arrival, 1);
        copy.ResolveDeaths();
        Check(arrival.Attack == 6 && arrival.PassiveCooldown == 1, "deployment planning sees the same arrival bonus");
        arrival.Damage = arrival.MaxHealth;
        copy.ResolveDeaths();
        Check(arrival.RespawnAt == 4 && arrival.DeploymentBuff == null, "death during cooldown has normal timing");

        for (int seat = 0; seat < 2; seat++)
            if (!game.Deployed[seat]) Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        Check(rider.Attack == 6 && rider.CurrentHealth == 4 && rider.PassiveCooldown == 1 && rider.DeploymentBuff == null,
            "next-round arrival grants two attack once");
        Pass(game);
        Pass(game);
        Check(game.Round == 3 && rider.Slot != null && rider.Attack == 6 && rider.PassiveCooldown == 0,
            "the attack bonus persists across rounds and the passive is ready again");
        rider.Damage = rider.MaxHealth;
        game.ResolveDeaths();
        Check(rider.RespawnAt == 4 && rider.DeploymentBuff != null && rider.PassiveCooldown == 2,
            "a death after two rounds triggers rapid deployment again");
        Pass(game);
        Pass(game);
        while (game.Phase == "deploy")
        {
            int seat = MatchBot.Actor(game);
            Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        }
        Check(rider.Slot != null && rider.Attack == 8 && rider.DeploymentBuff == null,
            "the second rapid return adds two attack on top of the first grant");

        game = SkillField("RIDER");
        game.Entities[63].BaseFlags.Add(UnitFlag.Silenced);
        game.Entities[63].Damage = 4;
        game.ResolveDeaths();
        Check(game.Entities[63].RespawnAt == 3 && game.Entities[63].PassiveCooldown == 0, "silence prevents a rapid return");

        game = SkillField("RIDER", "CLOCK");
        rider = game.Entities[63];
        rider.Damage = rider.MaxHealth;
        game.ResolveDeaths();
        game.DeployHero(rider, 4);
        var effects = Play(game, "B28", 3);
        Check(rider.PassiveCooldown == 1 && effects.Any(e => (string?)e!["name"] == "skill_cooled" &&
            (bool?)e["passive"] == true && (int?)e["target"] == rider.Id && (int?)e["amount"] == 1),
            "the owl shortens a multi-round passive even when there is no active skill");
        Pass(game);
        Use(game, rider.Id, hero: 64);
        Check(new GameMatch(game.View(1)).Entities[rider.Id].PassiveCooldown == 0,
            "both players see the recharged passive");
        rider.Damage = rider.MaxHealth;
        game.ResolveDeaths();
        Check(rider.RespawnAt == 2 && rider.DeploymentBuff != null && rider.PassiveCooldown == 2,
            "the recharged passive grants another rapid return");
    }

    private static void Roots()
    {
        var game = SkillField("STAG");
        game.Effects.TriggerEvent("combat_ended");
        var bud = game.Entities[game.Slots[0][3]!.Value];
        Check(bud.CardId == "PF1_BUD", "nearest empty slot breaks ties on the left");
        bud.Damage = 1;
        var preview = GameMatch.Predict(game.View(0), skill: 63, choice: bud.Id)!;
        Check(preview.Summons.Single().Value is { Card: "PF1_TREE", Slot: 3 } &&
            preview.Attacks.Single(a => a.Seat == 1 && a.Slot == 4).Direction == -1, "the new tree taunts immediately");
        Use(game, bud.Id);
        Check(game.Entities[game.Slots[0][3]!.Value].CurrentHealth == 5 && game.Entities[66].Direction == -1,
            "the tree replaces a wounded sapling with full health");
    }

    private static void CompoundSkillChoices()
    {
        static void Invalid(GameMatch game, params JsonNode[] choices)
        {
            var before = game.View(0);
            foreach (var choice in choices)
            {
                var result = game.Submit(0, Skill(63, choice));
                Check(!result.Ok && result.Reason == "invalid_choice" && result.Events.Count == 0 &&
                    game.PendingInput == null && JsonNode.DeepEquals(before, game.View(0)) &&
                    GameMatch.Predict(before, skill: 63, choice: choice) == null, "partial and forged choices have no effect");
            }
        }
        var game = SkillField("BLUE");
        Invalid(game, 0, new JsonObject { ["slot"] = -1 }, new JsonObject { ["slot"] = 4 },
            new JsonObject { ["slot"] = "1" }, new JsonObject { ["slot"] = 1, ["target"] = 66 });
    }

    private static void TempestLightning()
    {
        var game = SkillField("TEMPEST");
        var sky = game.Entities[63];
        Check(sky.Definition!.Active == null && !game.Submit(0, Skill(sky.Id, 66)).Ok,
            "the keeper has only a passive");
        Check(sky.PassiveUses == 1 && (int?)game.View(1)["entities"]!["63"]!["passiveUses"] == 1,
            "the keeper starts with one charge, visible to both players");
        var guard = Place(game, "G51", 1, 5);
        Cast(game, "B10");
        var first = game.EventLog.OfType<JsonObject>().Where(e => (int?)e["source"] == sky.Id);
        Check(guard.ArmorLeft == 0 && guard.Damage == 0 && game.Entities[66].Damage == 0 &&
            sky.PassiveUses == 2 && sky.PassiveCooldown == 1 &&
            first.Select(e => (string?)e["name"]).SequenceEqual(["skill_triggered", "armor_absorbed"]),
            "the guard absorbs the first point of lightning before the charge rises to two");
        game.Bounce(sky.Id, sky);
        game.DeployHero(sky, 4);
        Check(sky.PassiveCooldown == 1 && sky.PassiveUses == 2, "recall preserves the cooldown and count");
        Cast(game, "B18", sky.Id);
        Check(sky.PassiveCooldown == 1 && sky.PassiveUses == 3 && game.Entities[66].Damage == 2,
            "refreshing a passive-only hero triggers lightning again with its match count intact");

        game = SkillField("TEMPEST");
        sky = game.Entities[63];
        game.Move(66, "board", 2);
        var nexus = game.Entities[game.Players[1].BaseId];
        for (int round = 1; round <= 4; round++)
        {
            if (round > 1)
            {
                Pass(game);
                Pass(game);
                for (int seat = 0; seat < 2; seat++)
                    if (!game.Deployed[seat]) Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            }
            if (game.Priority == 1) Pass(game);
            int charge = round;
            Check(game.Round == round && sky.PassiveCooldown == 0 && sky.PassiveUses == charge,
                "only the cooldown resets at the start of a round");
            int before = nexus.Damage;
            var spell = game.Create(0, "PF1_B10", "hand");
            var forecast = GameMatch.Predict(game.View(0), spell.Id)!;
            var hit = forecast.BeforeCombat.Single(e => (string?)e["name"] == "damaged");
            Check(sky.PassiveUses == charge && (int?)hit["target"] == nexus.Id && (int?)hit["amount"] == charge,
                "the forecast uses the existing charge without spending the trigger");
            Step(game, 0, new() { ["t"] = "play_card", ["card"] = spell.Id });
            Play(game, "B10");
            Check(sky.PassiveCooldown == 1 && sky.PassiveUses == charge + 1 && nexus.Damage == before + charge,
                "without a refresh a second spell cannot trigger lightning during cooldown");
        }
        sky.Damage = sky.MaxHealth;
        game.ResolveDeaths();
        Check(sky.Slot == null && sky.PassiveUses == 5, "death preserves the match counter");
    }
}
