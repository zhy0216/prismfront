using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void ShadowfireLesson()
    {
        foreach (int seat in new[] { 0, 1 })
        {
            var lesson = Recording.Shadowfire(seat);
            var frames = lesson.Frames;
            JsonNode Unit(int step, int id) => frames[step - 1].View["entities"]![id.ToString()]!;
            Check(lesson.Opening == ("shadowfire", 212) && frames.Count == 20 &&
                frames.All(f => !string.IsNullOrEmpty(f.Caption) && (int)f.Legal["player"]! == seat),
                "both seats can replay the entire ice, flame and quickstrike lesson");
            Check((int)Unit(4, 67)["damage"]! == 1 && (int)frames[3].View["players"]![0]!["crystals"]! == 5 &&
                (int)Unit(9, 64)["passiveUses"]! == 3 && (int)Unit(9, 64)["tags"]!["atk"]! == 6 &&
                (int)Unit(11, 2)["damage"]! == 14,
                "the three flames and the round-one refund match the captions");
            Check((int)Unit(15, 65)["slot"]! == 6 && (bool)Unit(15, 65)["flags"]!["quickstrike"]! &&
                (int)Unit(18, 65)["damage"]! == 0 && Unit(18, 68)["slot"] == null &&
                frames[17].Events.Single(e => (string?)e!["name"] == "struck") is { } strike &&
                (int)strike["amount"]! == 8 && (bool)strike["quickstrike"]! &&
                (int)frames[17].View["players"]![0]!["crystals"]! == 5 &&
                (int)Unit(17, 64)["passiveUses"]! == 3 && (int)Unit(18, 64)["passiveUses"]! == 4 &&
                (int)Unit(18, 2)["damage"]! == 18, "the first spell in round two triggers the fourth flame");
            Check((int)Unit(20, 2)["damage"]! == 29 && Unit(20, 65)["flags"]!["quickstrike"] == null,
                "normal attack against a base and end-of-round expiry");
        }
    }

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

    private static void SpellCounters()
    {
        var game = SkillField("FROST", "SUN");
        var frost = game.Entities[63];
        var sun = game.Entities[64];
        var spell = game.Create(0, "PF1_B01", "hand");
        var view = game.View(0);
        var prediction = GameMatch.Predict(view, spell.Id, firstTarget: 63, choice: 64)!;
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = spell.Id });
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(sun.PassiveUses == 0 && frost.PassiveCooldown == 0 &&
            game.Players[0].Crystals == 5 - spell.Cost, "no partial trigger while targeting");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 64 });
        Check(sun.PassiveUses == 1 && frost.PassiveCooldown == 1 && game.Entities[66].Damage == 1 &&
            prediction.Resources[0].Restored == Math.Min(spell.Cost, 2) && prediction.Resources[0].Crystals == game.Players[0].Crystals,
            "refund capped at available room, flame uses post-swap aim");
        var guard = Place(game, "G51", 1, 5);
        Play(game, "B02");
        Pass(game);
        Play(game, "B02");
        Pass(game);
        var fourth = game.Create(0, "PF1_B02", "hand");
        var preview = GameMatch.Predict(game.View(0), fourth.Id)!;
        Check(preview.BeforeCombat.Any(e => (string?)e["name"] == "damaged" &&
            (int?)e["source"] == sun.Id && (int?)e["target"] == guard.Id && (int?)e["amount"] == 4) &&
            sun.PassiveUses == 3 && guard.Damage == 4, "fourth flame preview uses the count without advancing it");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = fourth.Id });
        var copy = new GameMatch(game.View(1));
        Check(guard.ArmorLeft == 0 && guard.Damage == 8 && sun.PassiveUses == 4 && game.Players[0].Crystals == 2 &&
            copy.Entities[63].PassiveCooldown == 1 && copy.Entities[64].PassiveUses == 4,
            "taunt redirects all three follow-up flames, including the fourth in one round");

        void NextRound()
        {
            Pass(game);
            Pass(game);
            for (int seat = 0; seat < 2; seat++)
                if (!game.Deployed[seat]) Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            if (game.Priority == 1) Pass(game);
        }
        NextRound();
        Check(frost.PassiveCooldown == 0 && sun.PassiveUses == 4 && sun.Slot == null,
            "the refund resets but the fallen dancer keeps her flames in the fountain");
        Play(game, "B02");
        Check(sun.PassiveUses == 4, "off-board casts do not add flames");
        NextRound();
        int before = game.Entities[2].Damage;
        Play(game, "B10");
        Check(sun.PassiveUses == 5 && game.Entities[2].Damage == before + 5,
            "the first spell on return hits the new combat target for five");
        Pass(game);
        Play(game, "B16");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = sun.Id });
        Check(sun.Slot == null && sun.PassiveUses == 5, "return current removes the dancer before its spell trigger");
        NextRound();
        before = game.Entities[2].Damage;
        Play(game, "B02");
        Check(sun.PassiveUses == 6 && game.Entities[2].Damage == before + 6,
            "bouncing a hero also preserves the match counter");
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
        game.ResolveRound();
        Check(game.Entities[echo].Zone == "p0:graveyard" && game.Slots[0][4] == null,
            "a surviving silenced echo still disappears");

        game = SkillField("GREEN");
        var victim = Place(game, "BUD", 0, 3);
        var costly = Place(game, "G51", 1, 3);
        Check(game.Submit(0, Skill(63, victim.Id)).Reason == "no_target", "expensive minions stay on the far side");
        game.Move(costly.Id, "graveyard");
        var minion = Place(game, "G02", 1, 3);
        minion.Damage = 1;
        game.Entities[63].Damage = 2;
        game.EventLog.Clear();
        int hand = game.Zones["p0:hand"].Count;
        var before = game.View(0);
        var forecast = GameMatch.Predict(before, skill: 63, choice: victim.Id)!;
        Check(forecast.Fallen.Contains(victim.Id) && (int)forecast.PreviewUnits[minion.Id]["owner"]! == 0 &&
            minion.Owner == 1 && game.Slots[1][3] == minion.Id, "ownership changes in the preview only");
        var result = Use(game, victim.Id);
        Check(game.Entities[63].Damage == 2 && minion.Damage == 1 && minion.Owner == 0 && minion.Zone == "p0:board" && game.Slots[0][3] == minion.Id &&
            game.Slots[1][3] == null && victim.Zone == "p0:graveyard" &&
            !result.Any(e => (string?)e!["name"] is "unit_summoned" or "card_played"), "change control without replaying entry effects");
        game.Bounce(63, minion);
        Check(minion.Zone == "p0:hand" && game.Zones["p0:hand"].Count == hand + 1 &&
            game.View(1)["entities"]![minion.Id.ToString()] == null, "return to the new owner's private hand");
    }

    private static void RapidDeployment()
    {
        var game = SkillField("RIDER");
        var rider = game.Entities[63];
        var ally = Place(game, "BUD", 0, 1);
        var enemy = Place(game, "G02", 1, 1);
        rider.Damage = 1;
        Use(game, ally.Id);
        Check(ally.Slot == 4 && enemy.Slot == null && rider.Slot == null && rider.RespawnAt == 2 &&
            rider.PassiveCooldown == 2 && rider.DeploymentBuff != null && rider.SkillCooldown == 2,
            "the exchange and duel kill both combatants, starting independent cooldowns");
        Pass(game);
        Pass(game);
        var copy = new GameMatch(game.View(0));
        var arrival = copy.CopyVisible(game.View(0), rider.Id);
        copy.DeployHero(arrival, 1);
        copy.ResolveDeaths();
        Check(arrival.Attack == 6 && arrival.PassiveCooldown == 1, "deployment planning sees the same arrival bonus");
        for (int seat = 0; seat < 2; seat++)
            if (!game.Deployed[seat]) Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        Check(rider.Attack == 6 && rider.CurrentHealth == 4 && rider.SkillCooldown == 1 && rider.DeploymentBuff == null,
            "next-round arrival grants the buff once and preserves active cooldown");
        game.Effects.Expire("end_of_round");
        Check(rider.Attack == 4, "the arrival grant lasts only one round");
        rider.Damage = 4;
        game.ResolveDeaths();
        Check(rider.RespawnAt == 4 && rider.DeploymentBuff == null, "second death during passive cooldown has normal timing");

        game = SkillField("RIDER");
        game.Entities[63].BaseFlags.Add(UnitFlag.Silenced);
        game.Entities[63].Damage = 4;
        game.ResolveDeaths();
        Check(game.Entities[63].RespawnAt == 3 && game.Entities[63].PassiveCooldown == 0, "silence prevents a rapid return");
    }

    private static void RootsAndAmbush()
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

        game = SkillField("PANTHER");
        var hunter = Place(game, "G02", 0, 0);
        var rival = Place(game, "G03", 1, 6);
        var pick = new JsonObject { ["target"] = hunter.Id, ["second"] = rival.Id };
        Check(hunter.HasQuickstrike && GameMatch.Predict(game.View(0), skill: 63, choice: pick)!.BeforeCombat
            .Count(e => (string?)e["name"] == "struck") == 1, "the ambush has no return attack");
        Use(game, pick);
        Check(hunter.Slot == 6 && rival.Damage == hunter.Attack && !hunter.HasQuickstrike && hunter.Damage == 0,
            "cross-lane strike closes the previously open lane");
        Cast(game, "G69", hunter.Id);
        Check(rival.Slot == 5 && hunter.Direction == -1 && hunter.HasQuickstrike,
            "a diagonal order can exploit the open-lane quickstrike aura");
        game.ResolveRound();
        Check(rival.Slot == null && hunter.Slot == 6, "a lethal diagonal quickstrike stops the enemy's original attack");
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
        game = SkillField("PANTHER");
        var scout = Place(game, "G02", 0, 1);
        game.Move(67, "board", 5);
        Invalid(game, scout.Id, new JsonObject { ["target"] = scout.Id, ["second"] = 66 },
            new JsonObject { ["target"] = 64, ["second"] = 67 });
        scout.BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        Check(game.Submit(0, Skill(63)).Reason == "no_target", "stunned minions cannot initiate a hunt");

        game = SkillField("TEMPEST");
        var sky = game.Entities[63];
        var neighbor = Place(game, "G03", 1, 3);
        var isolated = Place(game, "G02", 1, 1);
        for (int round = 1; round <= 4; round++)
        {
            Cast(game, "B02");
            Cast(game, "B02");
            Check(sky.Charges == Math.Min(3, round) && game.Entities[66].Damage == round,
                "the first spell per round earns a spark even at the storage cap");
            sky.PassiveCooldown = 0;
        }
        Invalid(game, 66, new JsonObject { ["target"] = 66, ["direction"] = 0 },
            new JsonObject { ["target"] = 66, ["direction"] = -2 });
        var left = new JsonObject { ["target"] = 66, ["direction"] = -1 };
        var forecast = GameMatch.Predict(game.View(0), skill: 63, choice: left)!;
        Check(forecast.BeforeCombat.Count(e => (string?)e["name"] == "damaged") == 2 && sky.Charges == 3,
            "a gap blocks the forecast without spending any charges");
        Use(game, left);
        Check(sky.Charges == 0 && game.Entities[66].Slot == null && neighbor.Damage == 2 && isolated.Damage == 0,
            "a lethal first hit still chains to the adjacent unit, stopping at the gap");
        game = SkillField("TEMPEST");
        Use(game, 66);
        Check(game.Entities[66].Damage == 2, "an uncharged storm needs just one target");
    }
}
