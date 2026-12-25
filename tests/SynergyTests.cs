using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void Synergy()
    {
        ShattertideLanes();
        BoughsAndRecruitment();
        ApprenticeAndEcho();
        WoundsAndClaw();
        FirstLight();
        VigilAndTortoise();
        JadeBough();
    }

    private static JsonArray Answer(GameMatch game, int? id) =>
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = id });

    private static void ShattertideLanes()
    {
        var game = SkillField("MIRROR", "TEMPEST");
        Entity Copy(int n, int slot)
        {
            var unit = game.Create(0, "PF1_HERO_MIRROR", "hand", new(n, new(3, 4, 0, 0)));
            Check(game.Move(unit.Id, "board", slot), "deploy a copy");
            return unit;
        }
        Copy(1, 2).Order = new(1, "end_of_combat");
        Copy(2, 5);
        Copy(3, 6);
        var other = Place(game, "G03", 1, 3);
        var turtle = Place(game, "G13", 1, 6);
        var spell = game.Create(0, "PF1_B33", "hand");
        var preview = GameMatch.Predict(game.View(0), spell.Id)!;
        var events = Step(game, 0, new() { ["t"] = "play_card", ["card"] = spell.Id });
        Check(game.PendingInput == null && game.Entities[2].Damage == 4 &&
            events.Count(e => (int?)e!["target"] == 2 && (int?)e["amount"] == 2) == 2 &&
            preview.BeforeCombat.Count(e => (int?)e["target"] == 2 && (int?)e["amount"] == 2) == 2 &&
            other.Damage == 0 && game.Entities[66].Damage == 2 && turtle.ArmorLeft == 1 &&
            game.Entities[64].PassiveUses == 2, "every lane hits straight ahead and empty lanes hit the base separately");
        game = SkillField("MIRROR", "RED");
        Play(game, "B33");
        Check(game.Entities[66].Damage == 2 && game.Entities[66].IsFeeble && game.Entities[2].Damage == 0,
            "the original needs no copy");
        game.Move(63, "fountain");
        Check(!game.Effects.HasTargets(game.Create(0, "PF1_B33", "hand").Id), "no cast without a mirror");
        Copy(1, 3);
        Copy(2, 4);
        var ally = Place(game, "G03", 1, 3);
        Cast(game, "B33");
        Check(ally.IsFeeble && game.Entities[66].IsFeeble && ally.Damage == 2 && game.Entities[66].Damage == 4,
            "all copies fire with red support even in the absence of the original");
    }

    private static void BoughsAndRecruitment()
    {
        var game = SkillField("GREEN");
        var giant = Place(game, "G51", 1, 1);
        giant.ArmorSpent = 1;
        var spell = game.Create(0, "PF1_G18", "hand");
        var preview = GameMatch.Predict(game.View(0), spell.Id, choice: 1)!;
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = spell.Id });
        Check((string?)game.PendingInput!["kind"] == "select_slot" && !Options(game).Contains(4) &&
            game.Submit(0, new() { ["t"] = "respond", ["chosen"] = 4 }).Reason == "invalid_choice",
            "a summon cannot overwrite a hero");
        Answer(game, 1);
        int bud = game.Slots[0][1]!.Value;
        Check(game.Players[0].Crystals == 3 && game.Priority == 0 &&
            preview.Summons.Single().Value.Slot == 1 && game.Entities[bud].CurrentHealth == 2,
            "the two-mana quick spell leaves enough for immediate recruitment");
        var pick = new JsonObject { ["target"] = 63, ["second"] = giant.Id };
        Check(game.Submit(0, Skill(63, pick.DeepClone())).Reason == "invalid_choice", "cannot sacrifice a friendly hero");
        pick["target"] = giant.Id;
        Check(game.Submit(0, Skill(63, pick.DeepClone())).Reason == "invalid_choice", "cannot sacrifice an enemy minion");
        pick["target"] = bud;
        Use(game, pick);
        Check(giant.Slot == 1 && giant.Owner == 0 && giant.ArmorSpent == 1 &&
            game.Slots[1][1] == null && game.Players[0].Crystals == 0 && game.Entities[63].SkillCooldown == 2,
            "a distant bud recruits a healthy minion with spent armor and starts a two-round cooldown");

        game = SkillField("GREEN");
        var sacrifice = Place(game, "BUD", 0, 5);
        var wolf = Place(game, "WOLF", 1, 0);
        Use(game, new JsonObject { ["target"] = sacrifice.Id, ["second"] = wolf.Id });
        Check(wolf.Owner == 0 && wolf.Slot == 5 && wolf.IsFeeble, "tokens can also change sides");
        foreach (int i in Enumerable.Range(0, 9).Where(i => game.Slots[0][i] == null))
            Place(game, "BUD", 0, i);
        Check(!game.Effects.HasTargets(game.Create(0, "PF1_G18", "hand").Id), "no place for a bud on a full row");
    }

    private static void ApprenticeAndEcho()
    {
        var game = SkillField("BLUE");
        var ally = Place(game, "BUD", 0, 6);
        Play(game, "B06", 3);
        Check(Options(game).Contains(ally.Id) && !Options(game).Contains(66), "the apprentice can move any friendly unit");
        var trial = GameMatch.Predict(game.View(0), choice: 63)!;
        Answer(game, 63);
        int echo = game.Slots[0][4]!.Value;
        Check(game.Entities[63].Slot == 0 && game.Entities[echo].CardId == "PF1_ECHO" &&
            trial.Summons.Single().Value.Slot == 4, "moving the walker leaves an echo at its origin");
        Pass(game);
        int hand = game.Zones["p0:hand"].Count;
        Play(game, "B16");
        var preview = GameMatch.Predict(game.View(0), choice: echo)!;
        var result = Answer(game, echo);
        Check(game.Entities[echo].Slot == null && game.Entities[66].Damage == 2 && game.Priority == 0 &&
            game.Zones["p0:hand"].Count == hand + 1 && preview.Resources[0].Drawn == 1 &&
            result[0]!["name"]!.ToString() == "unit_bounced", "bounce first, then hit the old lane and retain priority");
        var empty = Place(game, "ECHO", 0, 1);
        Cast(game, "B16", empty.Id);
        Check(game.Entities[2].Damage == 0, "an empty echo lane never hits the base");
        for (int i = 0; i < 8; i++)
            if (game.Slots[0][i] == null && i != 7) Place(game, "BUD", 0, i);
        var last = Place(game, "B06", 0, 7);
        Check(last.Slot == 7 && game.PendingInput == null, "filling the last spot skips movement");
    }

    private static void WoundsAndClaw()
    {
        var game = SkillField("TIGER");
        var tiger = game.Entities[63];
        var claw = game.Create(0, "PF1_R39", "hand");
        Check(claw.Cost == 2 && !game.Effects.HasTargets(claw.Id), "no healthy target for the claw");
        var enemy = Place(game, "G13", 1, 2);
        enemy.ArmorSpent = 1;
        Check(!game.Effects.HasTargets(claw.Id), "armor loss alone is not a wound");
        enemy.Damage = 1;
        game.Players[0].CrystalCap = game.Players[0].Crystals = 10;
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = claw.Id });
        Check(Options(game).SequenceEqual([enemy.Id]), "only injured opponents can be hit");
        var result = Answer(game, enemy.Id);
        Check(enemy.ArmorLeft == 0 && enemy.Damage == 4 && !result.Any(e => (string?)e!["name"] == "struck"),
            "five ordinary spell damage, no fight");
        Pass(game);
        tiger.Damage = 2;
        game.Effects.RefreshStats();
        Play(game, "R37", 2);
        var fighter = game.Entities[game.Slots[0][2]!.Value];
        Check(game.Players[0].Crystals == 1 && Options(game).SequenceEqual([63]) && (bool)game.PendingInput!["optional"]!,
            "the seven-crystal fighter can opt into helping a wounded hero");
        Answer(game, 63);
        Check(Options(game).SequenceEqual([1, 2]) &&
            game.Submit(0, new() { ["t"] = "respond", ["chosen"] = 3 }).Reason == "invalid_choice",
            "cannot take more than the hero's wounds");
        var prediction = GameMatch.Predict(game.View(0), choice: 2)!;
        Answer(game, 2);
        Check(tiger.Damage == 0 && tiger.Attack == 5 && fighter.Damage == 2 && fighter.Attack == 9 &&
            prediction.BeforeCombat.Any(e => (string?)e["name"] == "healed" && (int?)e["amount"] == 2),
            "full recovery ends rage and activates the fighter's aura");
        tiger.Damage = 4;
        Place(game, "R37", 0, 6);
        Answer(game, null);
        Check(tiger.Damage == 4 && game.PendingInput == null, "can decline the transfer");
        var third = Place(game, "R37", 0, 7);
        Answer(game, 63);
        Check(Options(game).SequenceEqual([1, 2, 3]), "transfer is capped at three");
        Answer(game, 1);
        Check(tiger.Damage == 3 && tiger.Attack == 7 && third.Damage == 1, "partial transfer preserves rage");
    }

    private static void FirstLight()
    {
        var game = SkillField("LIONESS", "STAR");
        game.Move(66, "board", 3);
        var friend = Place(game, "R64", 0, 3);
        Play(game, "R70");
        Check(Options(game).Contains(63) && !Options(game).Contains(66), "first light allows friendly heroes too");
        Answer(game, friend.Id);
        Check(friend.Zone == "p0:hand" && game.Players[0].Crystals == 4 && game.Priority == 0 &&
            game.Entities[2].Damage == 0, "quick bounce with blue refund and no base damage");
        Use(game, 66);
        Check(game.Entities[63].Slot == 3, "the huntress can immediately take the vacated lane");
        game = SkillField("LIONESS", "STAR");
        Play(game, "R70");
        Answer(game, 64);
        Check(game.Entities[64].Zone == "p0:fountain" && game.Players[0].Crystals == 3 &&
            game.Priority == 0, "returning the only blue hero leaves no support when the refund resolves");
    }

    private static void VigilAndTortoise()
    {
        const int armorPerVigil = 3;
        var game = SkillField("MOON");
        int hand = game.Zones["p0:hand"].Count;
        Play(game, "G33");
        Check(game.PendingInput == null && game.Zones["p0:hand"].Count == hand + 1, "vigil works before the first minion");
        var mother = Place(game, "G14", 0, 3);
        var turtle = Place(game, "G13", 0, 1);
        var enemy = Place(game, "G03", 1, 0);
        Check(mother.Armor == armorPerVigil && turtle.Armor == turtle.BaseStats.Armor + armorPerVigil &&
            GameMatch.Predict(game.View(1))!.Summons.Count == 0,
            "vigil covers later minions but the new matriarch does not summon yet");
        game.Effects.TriggerEvent("combat_began");
        Check(!turtle.HasTaunt && enemy.Direction == 0 && game.Slots[0][0] == null,
            "without a wolf there is no combat taunt");
        game.Move(mother.Id, "board", 2);
        game.Effects.RefreshStats();
        Check(mother.Armor == armorPerVigil, "movement does not renew the grant");
        Cast(game, "G33");
        Check(mother.Armor == 2 * armorPerVigil && game.Entities[63].Armor == 1, "different vigils stack on minions only");
        game.Effects.Expire("end_of_round");
        game.Effects.TriggerEvent("pre_round");
        var wolf = game.Entities[game.Slots[0][0]!.Value];
        Check(wolf.Armor == 1 && !turtle.HasTaunt,
            "the new wolf gets moon armor but arrived after the tortoise checked its neighbors");
        Cast(game, "G33");
        var forecast = GameMatch.Predict(game.View(1))!;
        Check(wolf.Armor == 1 + armorPerVigil && forecast.Attacks.Any(a => a is { Seat: 1, Slot: 0, Direction: 0 }),
            "vigil protects the wolf without a late taunt in the combat preview");
        game.Effects.TriggerEvent("combat_began");
        Check(!turtle.HasTaunt && enemy.Direction == 0, "combat does not recheck the adjacent wolf");
        turtle.Damage = 3;
        game.Effects.TriggerEvent("combat_ended");
        game.Effects.Expire("end_of_round");
        Check(turtle.Damage == 1 && Place(game, "BUD", 0, 7).Armor == 0, "healing remains and later rounds receive no armor");
        game.Effects.TriggerEvent("pre_round");
        Check(turtle.HasTaunt && enemy.Direction == 1 && turtle.Armor == 3,
            "the wolf already present at the next pre-round enables taunt before actions");
    }

    private static void JadeBough()
    {
        foreach (bool silenced in new[] { false, true })
        {
            var game = SkillField("STAG");
            var bud = Place(game, "BUD", 0, 3);
            Cast(game, "G62");
            Cast(game, "G62");
            Cast(game, "G25");
            bud.Damage = 1;
            if (silenced)
            {
                var silence = game.Create(1, "PF1_B03", "graveyard");
                game.Effects.Play(silence.Id);
                game.Effects.Respond(bud.Id);
            }
            var prediction = GameMatch.Predict(game.View(0), skill: 63, choice: bud.Id)!;
            Use(game, bud.Id);
            var tree = game.Entities[game.Slots[0][3]!.Value];
            int bonus = silenced ? 0 : 1;
            Check(tree.CardId == "PF1_TREE" && tree.Attack == 3 + bonus && tree.CurrentHealth == 5 + bonus &&
                prediction.Summons.Single().Value.Attack == tree.Attack &&
                prediction.Summons.Single().Value.Health == tree.CurrentHealth && tree.HasTaunt,
                "only one active Jade Bough survives rooting, not wounds or unrelated growth");
        }
    }
}
