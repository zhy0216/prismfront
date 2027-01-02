using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void Rising()
    {
        ScarsAndHealing();
        SpringBath();
        MeteorRain();
        MovingHeroesAndMinions();
        DevouringEagle();
        DevourOnPlacement();
        ChargeOrder();
        SacrificialSiege();
        HoldingTheLine();
        SiegeDamage();
        MoltenShieldBash();
        OneAgainstAThousand();
        SpentArmorAuras();
        SeedsAndLightning();
        FullRowSeeds();
        StrikeFirst();
        ClearingALane();
        LateGameSpells();
    }

    private static void ScarsAndHealing()
    {
        var game = SkillField("TIGER", "HERBALIST");
        var tiger = game.Entities[63];
        Cast(game, "R40", tiger.Id);
        Check(tiger.Attack == tiger.BaseStats.Attack + 4 && tiger.Damage == 1 && tiger.MaxHealth == tiger.BaseStats.Health + 1,
            "the pact's piercing wound activates the tiger's aura");
        Cast(game, "R69", tiger.Id);
        Check(game.Entities[66].Slot == null && tiger.Damage == 4, "the lethal duel still gets a reply");
        Use(game, tiger.Id, 64);
        Check(tiger.Damage == 2 && tiger.Attack == tiger.BaseStats.Attack + 4, "partial healing preserves rage");
        Cast(game, "G35");
        Check(tiger.Damage == 0 && tiger.Attack == tiger.BaseStats.Attack + 2,
            "full healing ends rage, keeping the pact");
        var patient = Place(game, "G37", 0, 1);
        patient.Damage = 1;
        game.Effects.TriggerEvent("combat_ended");
        Check(patient.Damage == 0 && patient.Attack == patient.BaseStats.Attack + 1,
            "the herbalist grows the bear before it heals");

        game = SkillField("ECLIPSE");
        var victim = Place(game, "G02", 1, 3);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "B38", victim.Id);
        Check(hand.Count == before && victim.Damage == 2, "a new wound cannot pay for its own draw");
        var preview = GameMatch.Predict(game.View(0))!;
        game.Effects.TriggerEvent("combat_began");
        Check(!preview.Fallen.Contains(victim.Id) && victim.Damage == 2,
            "a new wound does not trigger eclipse in combat or its preview");
        var other = Place(game, "G03", 1, 2);
        var armored = Place(game, "G13", 1, 6);
        other.Damage = armored.Damage = 1;
        game.Effects.TriggerEvent("pre_round");
        Check(victim.Slot == null && other.Damage == 2 && game.Entities[66].Damage == 0 &&
            armored.Damage == 1 && armored.ArmorLeft == 2,
            "pre-round eclipse hits all wounded enemies once, respecting armor and sparing healthy units");
    }

    private static void SpringBath()
    {
        foreach (bool supported in new[] { false, true })
        {
            var game = SkillField("HERBALIST", supported ? "RED" : "STAR");
            var ally = Place(game, "G03", 0, 1);
            ally.Damage = 2;
            game.Players[0].Crystals = 4;
            Play(game, "G42");
            Check(game.Players[0].Crystals == 0 && game.PendingInput == null && ally.Damage == 2,
                "spring bath costs four mana, needs no target and preserves wounds");
            game.Effects.Expire("end_of_round");
            foreach (var unit in new[] { game.Entities[63], game.Entities[64], ally })
                Check(unit.MaxHealth == unit.BaseStats.Health + 2 && unit.Attack == unit.BaseStats.Attack + (supported ? 1 : 0),
                    "all friendly heroes and minions keep the health bonus and only red support adds attack");
            foreach (var unit in new[] { game.Entities[65], game.Entities[66] })
                Check(unit.MaxHealth == unit.BaseStats.Health && unit.Attack == unit.BaseStats.Attack,
                    "spring bath skips reserves and enemies");
        }
    }

    private static void MeteorRain()
    {
        var game = SkillField("ECLIPSE");
        var shield = Place(game, "G07", 0, 3);
        var target = Place(game, "G03", 1, 3);
        game.Players[0].Crystals = 3;
        Play(game, "B39");
        Check(Options(game).ToHashSet().SetEquals([shield.Id, 63, 64, target.Id, 66, 67]),
            "meteor rain can target heroes and minions on either side, but not bases");
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = target.Id });
        var hits = events.Where(e => (string?)e!["name"] == "damaged").ToArray();
        Check(game.Players[0].Crystals == 0 && target.Damage == 4 && hits.Length == 4 &&
            hits.All(e => (int?)e!["target"] == target.Id && (int?)e["amount"] == 1),
            "three mana buys four separate hits on the chosen unit");

        Cast(game, "B39", shield.Id);
        Check(!shield.HasDivineShield && shield.Slot == null && shield.Damage == 2 && target.Damage == 4,
            "the shield stops one hit and the remaining hits do not retarget after lethal damage");
    }

    private static void MovingHeroesAndMinions()
    {
        var game = SkillField("RIDER", "MOON");
        var rider = game.Entities[63];
        var wolf = Place(game, "WOLF", 0, 2);
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = rider.Id, ["slot"] = wolf.Slot });
        Check(game.Priority == 1 && rider.Slot == 2 && wolf.Slot == 4 && wolf.ArmorLeft == 1,
            "the wolf keeps its armor aura when swapped with the vanguard");
        Place(game, "G01", 0, 3);
        Cast(game, "R46", rider.Id);
        Check(rider.Slot == 2 && rider.ArmorLeft == 1, "a blocked shift still grants armor");
        game.Effects.Expire("end_of_round");
        Check(rider.ArmorLeft == 0 && wolf.ArmorLeft == 1, "only the spell armor expires");
    }

    private static void DevouringEagle()
    {
        var game = SkillField("RIDER");
        var turtle = Place(game, "G13", 0, 1);
        turtle.Damage = 2;
        Play(game, "R45");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = turtle.Id });
        Play(game, "R44", 3);
        var eagle = game.Entities[game.Slots[0][3]!.Value];
        Check(game.Players[0].Crystals == 0 && Options(game).SequenceEqual([turtle.Id, 63, 64]) &&
            game.Submit(0, new() { ["t"] = "respond", ["chosen"] = eagle.Id }).Reason == "invalid_choice" &&
            game.Submit(0, new() { ["t"] = "respond" }).Reason == "invalid_choice",
            "the eagle must devour a different friendly unit");
        var preview = GameMatch.Predict(game.View(0), choice: turtle.Id)!;
        Check(preview.Fallen.Contains(turtle.Id) && preview.Resources[0].Drawn == 1 &&
            preview.Attacks.Any(a => a is { Seat: 0, Slot: 3, Amount: 8, Open: true }),
            "the preview includes the sacrifice, support draw and empowered frontal attack");
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = turtle.Id });
        game.Effects.Expire("end_of_round");
        Check(turtle.Zone == "p0:graveyard" && eagle is { Attack: 8, CurrentHealth: 6, Armor: 0, Direction: 0 } &&
            events.Count(e => (string?)e!["name"] == "card_drawn") == 1,
            "the eagle keeps current attack and remaining health, excluding armor");
        var copy = new GameMatch(game.View(1)).Entities[eagle.Id];
        Check(copy.Attack == 8 && copy.MaxHealth == 6, "the opponent sees the permanent growth");
        var silence = game.Create(1, "PF1_B03", "graveyard");
        game.Effects.Play(silence.Id);
        game.Effects.Respond(eagle.Id);
        Check(eagle.Attack == 2 && eagle.MaxHealth == 2, "silence removes devoured stats");

        game = SkillField("RIDER");
        Play(game, "R44", 3);
        events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 64 });
        Check(game.Entities[64].RespawnAt == 3 && !events.Any(e => (string?)e!["name"] == "card_drawn"),
            "devouring the only blue hero loses support before the draw");

        game = SkillField("RIDER");
        Play(game, "R44", 3);
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(game.Entities[63].RespawnAt == 2 && game.Entities[63].DeploymentBuff != null,
            "devouring the vanguard triggers rapid return");
    }

    private static void DevourOnPlacement()
    {
        var game = SkillField("RIDER");
        var turtle = Place(game, "G13", 0, 1);
        turtle.Damage = 2;
        Place(game, "G09", 0, 2);
        Play(game, "R45");
        Answer(game, turtle.Id);
        var eagle = game.Create(0, "PF1_R44", "hand");
        int attack = turtle.Attack, health = turtle.CurrentHealth;
        var preview = GameMatch.Predict(game.View(0), eagle.Id, 1)!;
        Check(preview.Landing == 1 && preview.Fallen.Contains(turtle.Id) && preview.Resources[0].Drawn == 1 &&
            preview.Attacks.Any(line => line is { Seat: 0, Slot: 1 } && line.Amount == eagle.BaseStats.Attack + attack + 1),
            "devour on placement captures the victim's live buffs before applying the new unit's aura");
        var events = Step(game, 0, new() { ["t"] = "play_card", ["card"] = eagle.Id, ["slot"] = 1 });
        Check(game.PendingInput == null && game.Priority == 1 && game.Players[0].Crystals == 0 &&
            turtle.Zone == "p0:graveyard" && eagle.Slot == 1 && eagle.Armor == 0 &&
            events.Count(e => (string?)e!["name"] == "unit_died") == 1 &&
            events.Count(e => (string?)e!["name"] == "buffed") == 1 &&
            events.Count(e => (string?)e!["name"] == "card_drawn") == 1 &&
            (string?)events.Single(e => (string?)e!["name"] == "destroyed")!["reason"] == "devour" &&
            (int?)events.Single(e => (string?)e!["name"] == "support_activated")!["target"] == turtle.Id,
            "the occupant is the only target and blue support draws once without a prompt");
        Check(JsonNode.DeepEquals(preview.PreviewUnits[eagle.Id], game.View(1)["entities"]![eagle.Id.ToString()]),
            "the preview and the opponent see the same devoured stats");
        game.Effects.Expire("end_of_round");
        Check(eagle.Attack == eagle.BaseStats.Attack + attack + 1 && eagle.CurrentHealth == eagle.BaseStats.Health + health,
            "the devoured attack and remaining health persist");

        game = SkillField("RIDER");
        var rider = game.Entities[63];
        rider.Damage = 2;
        int remaining = rider.CurrentHealth;
        events = Play(game, "R44", 4);
        eagle = game.Entities[game.Slots[0][4]!.Value];
        Check(game.PendingInput == null && rider.DeploymentBuff != null && rider.RespawnAt == 2 &&
            eagle.Attack == eagle.BaseStats.Attack + rider.Attack && eagle.MaxHealth == eagle.BaseStats.Health + remaining &&
            events.Any(e => (string?)e!["name"] == "hero_died") && !events.Any(e => (string?)e!["name"] == "unit_bounced"),
            "automatic devour takes precedence over bouncing a hero and triggers rapid deployment");
    }

    private static void ChargeOrder()
    {
        var game = SkillField("RIDER");
        var minion = Place(game, "G03", 0, 1);
        Play(game, "R45");
        Check(Options(game).SequenceEqual([minion.Id, 63, 64]), "charge can target any friendly unit");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = minion.Id });
        Check(game.Players[0].Crystals == 3 && game.Priority == 0 && minion.Attack == 7 && game.Entities[63].Attack == 4,
            "two mana grants four attack to the selected unit and keeps priority");
        game.Effects.Expire("end_of_round");
        Check(minion.Attack == 3, "charge expires at round end");
    }

    private static void SacrificialSiege()
    {
        var game = SkillField("RIDER");
        var rider = game.Entities[63];
        var nexus = game.Entities[game.Players[1].BaseId];
        var guard = Place(game, "G07", 0, 1);
        nexus.Damage = nexus.MaxHealth - 8;
        game.Players[0].Crystals = game.Players[0].CrystalCap = 6;
        Play(game, "R45");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = rider.Id });
        Play(game, "R47");
        Check(Options(game).SequenceEqual([guard.Id, rider.Id, 64]) &&
            game.Submit(0, new() { ["t"] = "respond" }).Reason == "invalid_choice" &&
            game.Submit(0, new() { ["t"] = "respond", ["chosen"] = 66 }).Reason == "invalid_choice",
            "siege requires a friendly sacrifice");
        var preview = GameMatch.Predict(game.View(0), choice: rider.Id)!;
        Check(preview.Fallen.Contains(rider.Id) && preview.BaseDamage[1] == 8 && preview.Attacks.Count == 0,
            "the buffed sacrifice predicts lethal before combat");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = rider.Id });
        Check(game.Players[0].Crystals == 0 && rider.RespawnAt == 2 && nexus.IsDead && game.Winner is 0,
            "the vanguard dies and triggers rapid return even on lethal siege");

        game = SkillField("RIDER");
        guard = Place(game, "G07", 0, 1);
        Place(game, "G09", 0, 2);
        Cast(game, "R47", guard.Id);
        nexus = game.Entities[game.Players[1].BaseId];
        Check(guard.Zone == "p0:graveyard" && guard.Attack == 3 && nexus.Damage == 4,
            "sacrifice bypasses shields and captures the aura bonus before leaving the lane");
        var echo = Place(game, "ECHO", 0, 0);
        Cast(game, "R47", echo.Id);
        Check(echo.Slot == null && nexus.Damage == 4, "zero attack still pays the sacrifice and deals no damage");
    }

    private static void HoldingTheLine()
    {
        var game = SkillField("BULL", "SHELL", 5, "CLOCK");
        game.Move(65, "board", 3);
        Place(game, "G01", 1, 3);
        Place(game, "G01", 1, 5);
        var bull = game.Entities[63];
        Cast(game, "B56", bull.Id);
        Use(game);
        Check(bull.ArmorLeft == bull.BaseStats.Armor + 6 && bull.HasTaunt, "watch, shell and skill armor stack");
        var preview = GameMatch.Predict(game.View(0))!;
        game.ResolveRound();
        Check(bull.Damage == 0 && !bull.HasTaunt && game.Entities[game.Players[1].BaseId].Damage == 6 &&
            preview.BaseDamage[1] == 6, "three blocked attacks still trigger siege three times");
        Check(bull.SkillCooldown == 1, "the adjacent keeper cools the skill before natural recovery");
        Cast(game, "B52", bull.Id);
        Check(!bull.SkillUsed && bull.SkillCooldown == 0, "the hourglass clears the last round without banking a charge");
    }

    private static void SiegeDamage()
    {
        var game = SkillField("BULL");
        var bull = game.Entities[63];
        var nexus = game.Entities[game.Players[1].BaseId];
        Check(bull.Attack == 4 && bull.CurrentHealth == 6 && bull.Armor == 0, "bronzehorn starts at 4/0/6");
        Cast(game, "R52", bull.Id);
        game.Players[0].Crystals = 1;
        Play(game, "R40");
        var preview = GameMatch.Predict(game.View(0), choice: bull.Id)!;
        Check(preview.BeforeCombat.Count(e => (string?)e["name"] == "damaged" &&
            (int?)e["target"] == nexus.Id && (int?)e["amount"] == 2) == 1 && nexus.Damage == 0,
            "the pact previews one siege before combat without changing the real base");
        Answer(game, bull.Id);
        Check(game.Players[0].Crystals == 0 && bull.Attack == 6 && bull.MaxHealth == 7 &&
            bull.Damage == 1 && bull.ArmorLeft == 6 && nexus.Damage == 2,
            "one mana buys the pact's full buff and its piercing wound triggers siege through armor");
        Cast(game, "B39", bull.Id);
        Check(bull.ArmorLeft == 2 && nexus.Damage == 2, "fully absorbed spell hits cause no wounds");
        Cast(game, "B39", bull.Id);
        Check(bull.Damage == 3 && nexus.Damage == 6, "each unblocked spell hit triggers once");
        game.Effects.ResolveStrikes([new(66, bull.Id, 1)]);
        Check(nexus.Damage == 8 && game.Entities[66].Damage == 3,
            "an unblocked attack triggers siege and granted retaliation exactly once each");
        Cast(game, "B39", bull.Id);
        Check(bull.Slot == null && nexus.Damage == 14, "the lethal third hit earns siege, the fourth misses");

        game = new GameMatch();
        bull = Place(game, "HERO_BULL", 1, 3);
        nexus = game.Entities[game.Players[0].BaseId];
        var thorns = Place(game, "G06", 0, 3);
        game.Effects.ResolveStrikes([new(bull.Id, thorns.Id, bull.Attack)]);
        Check(bull.Damage == 2 && nexus.Damage == 2, "retaliation wounds trigger siege on the other side");
        Cast(game, "B03", bull.Id);
        Cast(game, "B38", bull.Id);
        Check(bull.Damage == 4 && nexus.Damage == 2, "silence prevents siege on direct damage");

        game = new GameMatch();
        bull = Place(game, "HERO_BULL", 1, 1);
        var scout = Place(game, "R01", 1, 3);
        nexus = game.Entities[game.Players[0].BaseId];
        nexus.Damage = nexus.MaxHealth - 2;
        bull.Damage = 3;
        Cast(game, "B09");
        Check(bull.Slot == null && scout.Slot == null && game.Winner is 1,
            "the whole area spell resolves before lethal siege from the fallen khan ends the match");
    }

    private static void MoltenShieldBash()
    {
        var empty = new GameMatch();
        Place(empty, "HERO_BULL", 0, 4);
        Check(!empty.Effects.HasTargets(empty.Create(0, "PF1_R50", "hand").Id),
            "a shield bash cannot be played just for armor without an enemy");

        var game = SkillField("BULL");
        var khan = game.Entities[63];
        var enemy = Place(game, "G13", 1, 7);
        Place(game, "G01", 0, 0);
        Cast(game, "G16", khan.Id);
        khan.SpendArmor(1);
        Play(game, "R50");
        Check(Options(game).SequenceEqual([63, 64]), "only friendly heroes can supply armor");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = khan.Id });
        Check(Options(game).SequenceEqual([66, enemy.Id, 67]) && khan.ArmorLeft == 2,
            "choose an enemy unit before granting armor");
        var preview = GameMatch.Predict(game.View(0), choice: enemy.Id)!;
        Check(preview.BeforeCombat.Any(e => (string?)e["name"] == "damaged" &&
            (int?)e["target"] == enemy.Id && (int?)e["amount"] == 1) && enemy.Damage == 0,
            "preview uses two unspent armor plus two against three armor");
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = enemy.Id });
        Check(enemy.Damage == 1 && enemy.ArmorLeft == 0 && khan.ArmorLeft == 4 &&
            game.Players[0].Crystals == 3 && game.Priority == 1 && !events.Any(e => (string?)e!["name"] == "struck"),
            "the bash is spell damage and spends no armor");
        game.Effects.Expire("end_of_round");
        Check(khan.Armor == 0, "bash armor lasts one round");
    }

    private static void OneAgainstAThousand()
    {
        var game = SkillField("BULL");
        var khan = game.Entities[63];
        var left = Place(game, "G03", 1, 3);
        var right = Place(game, "G02", 1, 5);
        var wall = game.Create(0, "PF1_R52", "hand");
        var forecast = GameMatch.Predict(game.View(0), wall.Id, choice: khan.Id)!;
        Check(forecast.BaseDamage[1] == 6 && forecast.Fallen.Contains(right.Id) && !forecast.Fallen.Contains(left.Id),
            "taunt draws both flanks and the center, retaliation kills the smaller flanker");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = wall.Id });
        Check(Options(game).SequenceEqual([63, 64]), "any friendly hero can hold the line");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = khan.Id });
        Check(khan.ArmorLeft == 6 && khan.HasTaunt && game.Players[0].Crystals == 0 &&
            GameMatch.Predict(game.View(1))!.Fallen.SetEquals(forecast.Fallen),
            "the opening five crystals fund the wall and the opposing preview reconstructs the enchanted hero");
        game.ResolveRound();
        Check(khan.Armor == 0 && !khan.HasTaunt && khan.Damage == 3 && left.Damage == 3 && right.Slot == null &&
            game.Entities[game.Players[1].BaseId].Damage == 6 &&
            game.EventLog.Count(e => (string?)e!["name"] == "skill_triggered" && (int?)e["source"] == khan.Id) == 3,
            "each attacker suffers three damage, only the khan's own passive announces a skill");
        game.Effects.ResolveStrikes([new(left.Id, khan.Id, 1)]);
        Check(left.Damage == 3, "temporary retaliation expires with the armor");

        game = new GameMatch();
        var hero = Place(game, "HERO_FROST", 0, 0);
        var attacker = Place(game, "G04", 1, 0);
        hero.PassiveCooldown = 1;
        Cast(game, "R52", hero.Id);
        game.Effects.ResolveStrikes([new(attacker.Id, hero.Id, hero.CurrentHealth + hero.ArmorLeft)]);
        Check(hero.Slot == null && attacker.Damage == 3, "lethal attacks still trigger the grant during passive cooldown");
        var other = Place(game, "HERO_RED", 0, 1);
        Cast(game, "R52", other.Id);
        var silence = game.Create(1, "PF1_B03", "graveyard");
        game.Effects.Play(silence.Id);
        game.Effects.Respond(other.Id);
        game.Effects.ResolveStrikes([new(attacker.Id, other.Id, 1)]);
        Check(other.Damage == 1 && !other.HasTaunt && attacker.Damage == 3, "silence dispels armor and retaliation");
    }

    private static void SeedsAndLightning()
    {
        var game = SkillField("STAG", "TEMPEST");
        Play(game, "G61");
        var buds = game.Slots[0].Take(2).Select(id => game.Entities[id!.Value]).ToArray();
        Check(buds.All(b => b.CardId == "PF1_BUD" && b.Attack == 1) && game.Entities[67].Damage == 1 &&
            game.Entities[64].PassiveUses == 2, "one spell summons two saplings and triggers lightning once");
        Pass(game);
        Use(game, buds[0].Id);
        var tree = game.Entities[game.Slots[0][0]!.Value];
        Check(tree.CardId == "PF1_TREE" && tree.HasTaunt && tree.Attack == 3 && tree.MaxHealth == 5 &&
            buds[0].Slot == null && buds[1].Slot == 1, "rooting replaces only the chosen sapling");

        game = SkillField("TEMPEST");
        var left = Place(game, "G03", 1, 2);
        var center = Place(game, "G03", 1, 3);
        game.Players[0].Crystals = game.Players[0].CrystalCap = 6;
        Play(game, "B58", 3);
        Check(game.Players[0].Crystals == 0 && left.Damage == 3 && center.Damage == 0 && game.Entities[66].Damage == 3,
            "the six-crystal giant hits only the neighbors of the opposite enemy");
        Place(game, "B58", 0, 1);
        Check(left.Damage == 3, "the giant cannot hit an adjacent enemy across an empty lane");
    }

    private static void SpentArmorAuras()
    {
        var game = SkillField("BULL", "SHELL", 5);
        var bull = game.Entities[63];
        game.Move(66, "board", 1);
        Place(game, "HERO_RIDER", 1, 4);
        Pass(game);
        var spark = game.Create(1, "PF1_R55", "hand");
        Step(game, 1, new() { ["t"] = "play_card", ["card"] = spark.Id });
        Step(game, 1, new() { ["t"] = "respond", ["chosen"] = bull.Id });
        Check(bull.CurrentHealth == 4 && bull.ArmorLeft == 0, "spark spends the formation armor");
        game.Move(bull.Id, "board", 2);
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        var preview = GameMatch.Predict(game.View(0), bull.Id, 4)!;
        Check(preview.Fallen.Contains(bull.Id) && (int)preview.PreviewUnits[bull.Id]["armorLeft"]! == 0,
            "the preview remembers a spent grant while the recipient is out of range");
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = bull.Id, ["slot"] = 4 });
        Check(bull.Armor == 1 && bull.ArmorLeft == 0, "the same formation cannot block twice");
        Pass(game);
        Pass(game);
        Check(bull.Slot == null, "the four-point attack remains lethal after the round trip");

        game = SkillField("MOON", "SHELL", 5);
        var wolf = Place(game, "WOLF", 0, 2);
        game.Effects.ResolveStrikes([new(66, wolf.Id, 1)]);
        game.Move(wolf.Id, "board", 6);
        game.Effects.RefreshStats();
        Check(wolf.Armor == 2 && wolf.ArmorLeft == 1, "a different aura grants usable armor immediately");
        game.Effects.ResolveStrikes([new(66, wolf.Id, 1)]);
        game.Move(wolf.Id, "board", 7);
        game.Effects.RefreshStats();
        Cast(game, "G22", wolf.Id);
        game.Move(wolf.Id, "board", 6);
        game.Effects.RefreshStats();
        Check(wolf.ArmorLeft == 1 && new GameMatch(game.View(1)).Entities[wolf.Id].ArmorLeft == 1,
            "both auras stay spent while the new enchantment remains usable");
        game.Effects.ResolveStrikes([new(66, wolf.Id, 1)]);
        Check(wolf.Damage == 0 && new GameMatch(game.View(0)).Entities[wolf.Id].ArmorLeft == 0,
            "a planning copy preserves personal and aura armor spent together");
        Pass(game);
        Pass(game);
        Check(wolf.ArmorLeft == 3, "round start restores both auras and personal armor");

        game = SkillField("MIRROR", "SHELL", 5);
        game.Effects.ResolveStrikes([new(66, 63, 1)]);
        Use(game, new JsonObject { ["slot"] = 0 });
        var copy = game.Entities[game.Slots[0][0]!.Value];
        Check(copy.Armor == 1 && copy.ArmorLeft == 0, "mirror copies the spent armor as a printed stat");
    }

    private static void FullRowSeeds()
    {
        var game = SkillField("STAG", "MOON");
        for (int i = 0; i < 9; i++)
            if (game.Slots[0][i] == null) Place(game, "BUD", 0, i);
        var seed = game.Create(0, "PF1_G63", "hand");
        var offer = game.Legal(0)["playCard"]!.AsArray().Single(p => (int)p!["card"]! == seed.Id)!;
        var before = game.View(0);
        Check((string?)offer["reason"] == "no_target" && GameMatch.Predict(before, seed.Id) == null &&
            game.Submit(0, offer["intent"]!.AsObject()).Reason == "no_target" &&
            JsonNode.DeepEquals(before, game.View(0)), "a full row without blue support cannot pay for seed");

        game.Move(game.Slots[0][0]!.Value, "graveyard");
        Check(GameMatch.Predict(game.View(0), seed.Id)!.Summons.Count == 1, "one vacancy still permits a seed");
        var star = Place(game, "HERO_STAR", 0, 0);
        star.BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        var preview = GameMatch.Predict(game.View(0), seed.Id)!;
        var events = Step(game, 0, offer["intent"]!.AsObject());
        Check(preview.Resources[0].Drawn == 1 && preview.Summons.Count == 0 &&
            events.Count(e => (string?)e!["name"] == "card_drawn") == 1 &&
            !events.Any(e => (string?)e!["name"] == "unit_summoned"),
            "a stunned blue hero still enables the draw on a full row");

        Pass(game);
        game.Players[0].Crystals = game.Players[0].CrystalCap = 7;
        events = Play(game, "G60", 1);
        Check(events.Where(e => (string?)e!["name"] == "unit_summoned")
            .Select(e => (string?)e!["cardId"]).SequenceEqual(["PF1_G60"]),
            "replacing a minion on a full row leaves no space for the keeper's entry bud");
    }

    private static void StrikeFirst()
    {
        var game = SkillField("LIONESS");
        var ally = Place(game, "G02", 0, 2);
        var enemy = Place(game, "G02", 1, 2);
        game.Players[0].Crystals = 2;
        Play(game, "R65");
        Check(Options(game).ToHashSet().SetEquals([63, 64, ally.Id]),
            "Strike First offers only friendly heroes and minions");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = ally.Id });
        Check(game.Players[0].Crystals == 0 && game.Priority == 0 && ally.HasQuickstrike &&
            !game.Entities[63].HasQuickstrike && !game.Entities[64].HasQuickstrike && !enemy.HasQuickstrike,
            "two mana grants quickstrike to just the chosen ally and retains priority");
        game.ResolveRound();
        Check(enemy.Slot == null && ally.Slot == 2 && ally.Damage == 0 && !ally.HasQuickstrike,
            "the minion kills its opponent before it can hit back and loses quickstrike at round end");
    }

    private static void ClearingALane()
    {
        var game = SkillField("LIONESS");
        var scout = Place(game, "R64", 0, 1);
        Check(scout.Attack == 3, "the lion gains attack in an open lane");
        var blocker = Place(game, "G03", 1, 1);
        Check(scout.Attack == 2, "a blocker interrupts the open-lane aura");
        Cast(game, "R68", blocker.Id);
        Check(blocker.Zone == "p1:hand" && scout.Attack == 3 && game.Entities[2].Damage == 3,
            "bouncing the blocker restores the aura and damages the enemy base");
    }

    private static void LateGameSpells()
    {
        var pages = Field();
        pages.Players[0].CrystalCap = pages.Players[0].Crystals = 6;
        var armored = Place(pages, "G13", 1, 1);
        var shield = Place(pages, "G07", 1, 2);
        var spell = pages.Create(0, "PF1_B54", "hand");
        var preview = GameMatch.Predict(pages.View(0), spell.Id)!;
        var events = Step(pages, 0, new() { ["t"] = "play_card", ["card"] = spell.Id });
        Check(pages.PendingInput == null && preview.Resources[0].Drawn == 2 &&
            events.Count(e => (string?)e!["name"] == "card_drawn") == 2 &&
            preview.BeforeCombat.Count(e => (bool?)e["piercing"] == true && (int?)e["amount"] == 3) == 3 &&
            armored.Damage == 3 && armored.ArmorLeft == 3 && shield.Damage == 0 && !shield.HasDivineShield &&
            pages.Entities[66].Damage == 3 && pages.Entities[67].Damage == 3 &&
            pages.Entities[63].Damage == 0 && pages.Entities[2].Damage == 0,
            "Loose Leaves draws twice and pierces each enemy unit while shields still block the hit");

        var game = Field();
        var ally = Place(game, "G02", 0, 1);
        var tortoise = Place(game, "G13", 1, 1);
        var token = Place(game, "WOLF", 1, 2);
        game.Players[0].CrystalCap = 7;
        game.Players[0].Crystals = 6;
        Play(game, "B10");
        Check(game.Players[0].Crystals == 7 && game.Priority == 0 && (bool)game.Legal(0)["pass"]!["legal"]!,
            "quick tide lets the caster pass or spend the restored mana on another spell");
        Play(game, "B62");
        Check(game.Players[0].Crystals == 0 && game.Priority == 1 && tortoise.Damage == 4 &&
            tortoise.ArmorLeft == 3 && token.Slot == null && ally.Damage == 0,
            "the seven-crystal storm pierces enemy armor, spares allies and passes priority");
    }
}
