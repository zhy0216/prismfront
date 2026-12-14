using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void Alliance()
    {
        foreach (bool supported in new[] { false, true })
        {
            RedSupport(supported);
            GreenSupport(supported);
            BlueSupport(supported);
        }
        SupportEligibility();
        SameColorPairs();
        PartialCooldown();
        AllianceLesson();
    }

    private static void SupportEligibility()
    {
        var game = SkillField("RED", "SUN");
        Place(game, "G01", 0, 1);
        Play(game, "R26", 2);
        var solo = game.Entities[game.Slots[0][2]!.Value];
        Check(solo.Tags["health"] == solo.Base["health"] && game.Priority == 0,
            "enemy hero, friendly minion and undeployed hero do not grant green support or prevent a solo play");
        var locked = game.Create(0, "PF1_G27", "hand");
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = locked.Id }).Reason == "color_locked",
            "red support cannot replace a missing green caster");
        var ally = game.Entities[65];
        game.Move(ally.Id, "board", 6);
        ally.BaseFlags.UnionWith(["silenced", "stunned"]);
        game.Effects.Refresh(game);
        var horse = Place(game, "R26", 0, 5);
        Check(horse.Tags["health"] == horse.Base["health"] + 1 && solo.Tags["health"] == solo.Base["health"],
            "silence and stun leave a hero's color active without retroactive growth");
        var other = Place(game, "HERO_DUEL", 0, 7);
        var next = Place(game, "R26", 0, 3);
        Check(next.Tags["health"] == next.Base["health"] + 1, "two matching heroes grant only one bonus");
        ally.Damage = ally.Tags["health"];
        other.Damage = other.Tags["health"];
        game.Deaths();
        var late = Place(game, "R26", 0, 6);
        Check(!game.HasHeroColor(0, "green") && late.Tags["health"] == late.Base["health"] &&
            horse.Tags["health"] == horse.Base["health"] + 1, "fountain heroes stop supporting future plays");

        game = SupportBoard(true);
        var victim = Place(game, "G01", 1, 3);
        var growth = game.Create(1, "PF1_G10", "graveyard");
        game.Effects.Play(game, growth.Id);
        game.Effects.Respond(game, victim.Id);
        victim.Damage = victim.Base["health"];
        game.EventLog.Clear();
        Cast(game, "R35", victim.Id);
        Check(victim.Slot == null && victim.Damage == victim.Base["health"] && !game.EventLog.Any(e => (string?)e!["name"] == "damaged"),
            "a target already lost to silence takes no damage in the graveyard");

        game = SupportBoard(true);
        for (int i = 2; i < 8; i++) Place(game, "G03", 0, i);
        var wounded = game.Entities[game.Slots[0][4]!.Value];
        wounded.Damage = 3;
        Cast(game, "G35");
        Check(wounded.Damage == 0 && !game.Zones["p0:board"].Any(id => game.Entities[id].CardId == "PF1_BUD"),
            "a full row blocks the bonus summon but not the healing spell");
    }

    private static void SameColorPairs()
    {
        var game = SkillField("RED", "FALCON", third: "SUN");
        Play(game, "R28", 3);
        var falcon = game.Entities[game.Slots[0][3]!.Value];
        Check(falcon.Tags["atk"] == falcon.Base["atk"] + 1 && falcon.Tags["direction"] == 1,
            "the marshal strengthens a diagonal attacker without blue support");

        game = SkillField("GREEN", "SPRING", 6, "DUEL");
        Play(game, "G28", 5);
        var mantis = game.Entities[game.Slots[0][5]!.Value];
        mantis.Damage = 3;
        game.Effects.Event(game, "combat_ended");
        Check(mantis.Damage == 1 && mantis.Tags["atk"] == mantis.Base["atk"] + 1 && mantis.Tags["health"] == mantis.Base["health"] + 1,
            "the same surviving neighbor is healed by the sage and grown by spring");

        game = SkillField("FROST", "BLUE", third: "STAR");
        Play(game, "B04");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Pass(game);
        Use(game, 66);
        Check(game.Entities[66].Slot == 5 && game.Entities[66].Damage == 4 && game.Entities[63].ArmorLeft == 2,
            "the mentor's stun gives the queen armor and sets up her damaging cast");
    }

    private static void PartialCooldown()
    {
        var game = SkillField("DUEL", "STAR");
        game.Move(65, "board", 0);
        var hero = game.Entities[63];
        var ally = Place(game, "G03", 0, 3);
        Use(game, ally.Id);
        var convergence = game.Create(0, "PF1_B29", "hand");
        var forecast = GameMatch.Predict(game.View(0), convergence.Id)!;
        Check(forecast.BeforeCombat.Count(e => (string?)e["name"] == "skill_cooled" && (int?)e["amount"] == 1) == 1 &&
            hero.SkillCooldown == 2, "preview counts the saved round without changing real cooldowns");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = convergence.Id });
        Check(game.Priority == 0 && hero.SkillUsed && hero.SkillCooldown == 1 &&
            game.Submit(0, Skill(63, ally.Id)).Reason == "skill_used" && GameMatch.Trial(game.View(0), skill: 63, choice: ally.Id) == null,
            "a partial reduction does not permit an early cast");
        foreach (int seat in new[] { 0, 1 })
        {
            var copy = new GameMatch(game.View(seat));
            Check(copy.Entities[63].SkillUsed && copy.Entities[63].SkillCooldown == 1,
                "used and remaining cooldown are independent in both public projections");
        }
        var events = Play(game, "B29");
        Check(!hero.SkillUsed && hero.SkillCooldown == 0 && events.Count(e =>
            (string?)e!["name"] == "skill_refreshed" && (int?)e["amount"] == 1) == 1,
            "saving the last round grants one refresh and no charges on ready heroes");
        int crystals = game.Players[0].Crystals;
        Use(game, ally.Id);
        Check(hero.SkillUsed && hero.SkillCooldown == 2 && game.Players[0].Crystals == crystals - 1,
            "recast still pays the skill cost and starts the full cooldown");
    }

    // Isolate the two branches of each card. The support heroes stand out of
    // range of the units under test, so their auras never supply the bonus.
    private static GameMatch SupportBoard(bool supported)
    {
        var game = new GameMatch();
        if (supported)
        {
            Place(game, "HERO_RED", 0, 0);
            Place(game, "HERO_GREEN", 0, 1);
            Place(game, "HERO_STAR", 0, 8);
        }
        return game;
    }

    private static void RedSupport(bool supported)
    {
        var game = SupportBoard(supported);
        int bonus = supported ? 1 : 0;
        var horse = Place(game, "R26", 0, 4);
        int hand = game.Zones["p0:hand"].Count;
        var captain = Place(game, "HERO_BREACH", 0, 6);
        Cast(game, "R27", captain.Id);
        Check(captain.Tags["atk"] == captain.Base["atk"] + 2 && horse.Tags["atk"] == horse.Base["atk"] + bonus && horse.Tags["health"] == horse.Base["health"] + bonus &&
            game.Zones["p0:hand"].Count == hand + bonus, "courser grows with green, horn draws with blue");
        game.Effects.Expire(game, "end_of_round");
        Check(horse.Tags["atk"] == horse.Base["atk"] + bonus, "only the horn wears off");

        var enemy = Place(game, "G04", 1, 3);
        var falcon = Place(game, "R28", 0, 3);
        Check(falcon.Tags["direction"] == 1 && enemy.Flags.Contains("stunned") == supported,
            "right wing stuns the opposite slot, not the diagonal");
        var wing = game.Create(0, "PF1_R29", "graveyard");
        game.Effects.Play(game, wing.Id);
        Check(!Options(game).Contains(falcon.Id) && !Options(game).Contains(horse.Id) && Options(game).Contains(captain.Id), "pinions require a straight attacker");
        game.Effects.Respond(game, captain.Id);
        Check(captain.Tags["direction"] == 1 && captain.Tags["atk"] == captain.Base["atk"] + 2 * bonus,
            "green supplies extra attack on the new diagonal");
        game.Effects.Expire(game, "end_of_round");
        Check(captain.Tags["direction"] == 0 && captain.Tags["atk"] == captain.Base["atk"],
            "both parts of the flight order expire together");

        game = SupportBoard(supported);
        var ram = Place(game, "R30", 0, 4);
        var left = Place(game, "G03", 1, 3);
        var center = Place(game, "G01", 1, 4);
        var right = Place(game, "G03", 1, 5);
        Cast(game, "R31", center.Id);
        var support = game.EventLog.SingleOrDefault(e => (string?)e!["name"] == "support_activated" &&
            (string?)e["cardId"] == "PF1_R31");
        Check(supported ? (int?)support?["target"] == center.Id && (string?)support["color"] == "blue" : support == null,
            "blue support records the chosen target before hitting its neighbors");
        Check(center.Slot == null && left.Damage == 2 * bonus && right.Damage == 2 * bonus,
            "blue burst hits both neighbors even around a lethal center");
        game.Effects.Strikes(game, [new(ram.Id, left.Id, ram.Tags["atk"])]);
        Check(ram.Tags["armor"] == bonus && game.Entities[game.Players[1].BaseId].Damage == 1,
            "ram has siege regardless of green armor");
        var bison = Place(game, "R32", 0, 5);
        Cast(game, "R33", right.Id);
        Check(bison.Flags.Contains("taunt") && bison.Tags["atk"] == bison.Base["atk"] + bonus &&
            bison.Tags["health"] == bison.Base["health"] + bonus && right.Flags.Contains("feeble") &&
            right.Flags.Contains("stunned") == supported, "bison gets green growth and rift adds blue stun");

        game = SupportBoard(supported);
        var fox = Place(game, "R34", 0, 4);
        var shield = Place(game, "G07", 1, 4);
        Cast(game, "R35", shield.Id);
        Check(fox.Tags["health"] == fox.Base["health"] + 2 * bonus && game.Entities[game.Players[1].BaseId].Damage == 1 &&
            (shield.Slot == null) == supported, "fox reacts once, blue silence precedes the shielded hit");
    }

    private static void GreenSupport(bool supported)
    {
        var game = SupportBoard(supported);
        int bonus = supported ? 1 : 0;
        int hand = game.Zones["p0:hand"].Count;
        var left = Place(game, "G03", 0, 3);
        var right = Place(game, "G03", 0, 5);
        var bird = Place(game, "G26", 0, 4);
        Check(left.ArmorLeft == 1 && right.ArmorLeft == 1 && bird.ArmorLeft == 0 &&
            game.Zones["p0:hand"].Count == hand + bonus, "hummingbird helps both neighbors and draws with blue");
        Cast(game, "G27", bird.Id);
        Entity[] trio = [left, bird, right];
        Check(trio.All(u => u.Tags["atk"] == u.Base["atk"] + 2 * bonus) && left.ArmorLeft == 2 &&
            right.ArmorLeft == 2 && bird.ArmorLeft == 1, "ivy dance covers all three allies");
        game.Effects.Expire(game, "end_of_round");
        Check(trio.All(u => u.Tags["atk"] == u.Base["atk"]) && left.ArmorLeft == 2 && bird.ArmorLeft == 1,
            "the armor lasts longer than the red attack bonus");

        game = SupportBoard(supported);
        var mantis = Place(game, "G28", 0, 4);
        var enemy = Place(game, "G04", 1, 4);
        game.Effects.Strikes(game, [new(mantis.Id, enemy.Id, 3)]);
        game.Effects.Strikes(game, [new(mantis.Id, game.Players[1].BaseId, 4)]);
        Check(mantis.ArmorLeft == bonus && mantis.Tags["atk"] == mantis.Base["atk"] + 1 &&
            mantis.Tags["health"] == mantis.Base["health"] + 1, "mantis grows against a unit but never a base");
        var hero = Place(game, "HERO_DUEL", 0, 5);
        hero.SkillCooldown = 2;
        var spring = game.Create(0, "PF1_G29", "graveyard");
        game.Effects.Play(game, spring.Id);
        Check(!Options(game).Contains(hero.Id) && Options(game).Contains(mantis.Id) && !Options(game).Contains(enemy.Id),
            "moonlit spring only targets allied minions");
        var far = Place(game, "HERO_BRIAR", 0, 6);
        far.SkillCooldown = 2;
        game.Effects.Respond(game, mantis.Id);
        Check(mantis.Tags["health"] == mantis.Base["health"] + 3 && hero.Tags["health"] == hero.Base["health"] &&
            hero.SkillCooldown == 2 - bonus && far.SkillCooldown == 2,
            "spring grows the minion and blue cools only neighboring heroes");

        var drake = Place(game, "G30", 0, 3);
        game.Effects.Strikes(game, [new(enemy.Id, drake.Id, 1)]);
        Check(drake.Flags.Contains("taunt") == supported && enemy.Damage == 5, "drake retaliates even without taunt");
        Cast(game, "G31", mantis.Id);
        game.Effects.Expire(game, "end_of_round");
        Check(!drake.Flags.Contains("taunt") && mantis.Flags.Contains("taunt") && mantis.ArmorLeft == 1 + bonus &&
            mantis.Tags["atk"] == mantis.Base["atk"] + 1 + bonus, "crown grants permanent taunt, armor and red growth");

        game = SupportBoard(supported);
        hand = game.Zones["p0:hand"].Count;
        Place(game, "WOLF", 0, 3);
        var tracker = Place(game, "G32", 0, 4);
        var wolves = game.Entities.Values.Where(u => u.CardId == "PF1_WOLF" && u.Slot != null).ToList();
        Check(wolves.Count == 2 && wolves.All(w => w.Tags["atk"] == 2 + 2 * bonus) &&
            tracker.Tags["atk"] == tracker.Base["atk"], "red buffs both old and newly summoned wolves");
        Cast(game, "G33");
        Check(wolves.All(w => w.ArmorLeft == 2) && tracker.ArmorLeft == 2 && game.Zones["p0:hand"].Count == hand + bonus,
            "vigil protects the team and draws with blue");
        game.Effects.Expire(game, "end_of_round");
        Check(wolves.All(w => w.ArmorLeft == 0 && w.Tags["atk"] == 2), "wolf attack and armor expire together");

        game = SupportBoard(supported);
        left = Place(game, "G05", 0, 3);
        right = Place(game, "G03", 0, 5);
        var bear = Place(game, "G34", 0, 4);
        Check(bear.Tags["atk"] == bear.Base["atk"] + 2 * bonus, "red bear receives its own attack bonus");
        game.Effects.Event(game, "combat_ended");
        left.Damage = 5;
        right.Damage = 2;
        Cast(game, "G35");
        Check(left.Tags["health"] == left.Base["health"] + 1 && right.Tags["health"] == right.Base["health"] + 1 && left.Damage == 2 && right.Damage == 0 &&
            game.Entities.Values.Count(u => u.CardId == "PF1_BUD" && u.Slot != null) == bonus,
            "bear grows its neighbors, rain heals up to three and blue summons a bud");
    }

    private static void BlueSupport(bool supported)
    {
        var game = SupportBoard(supported);
        int bonus = supported ? 1 : 0;
        var enemy = Place(game, "G04", 1, 4);
        var marten = Place(game, "B26", 0, 4);
        Check(enemy.Slot == 3 && enemy.Damage == 2 * bonus, "marten hits with red before pulling left");
        var friend = Place(game, "G03", 0, 5);
        Cast(game, "B27", marten.Id, friend.Id);
        Check(marten.Slot == 5 && friend.Slot == 4 && marten.Tags["atk"] == marten.Base["atk"] + bonus &&
            friend.Tags["health"] == friend.Base["health"] + bonus, "green grows both targets after the swap");

        game = SupportBoard(supported);
        var first = Place(game, "HERO_STAR", 0, 3);
        var second = Place(game, "HERO_VOID", 0, 5);
        var other = Place(game, "HERO_MIRROR", 0, 6);
        first.SkillCooldown = 1;
        second.SkillCooldown = 3;
        other.SkillCooldown = 2;
        var owl = Place(game, "B28", 0, 4);
        Check(owl.ArmorLeft == bonus && first.SkillCooldown == 0 && second.SkillCooldown == 2 &&
            other.SkillCooldown == 2, "owl reduces only adjacent hero cooldowns, green protects the owl");
        int hand = game.Zones["p0:hand"].Count;
        Cast(game, "B29");
        Check(game.Zones["p0:hand"].Count == hand + 1 && first.SkillCooldown == 0 &&
            second.SkillCooldown == 2 - bonus && other.SkillCooldown == 2 - bonus,
            "convergence draws once and red reduces every active cooldown without banking charges");

        game = SupportBoard(supported);
        enemy = Place(game, "G03", 1, 3);
        Place(game, "B30", 0, 3);
        Check(enemy.Flags.Contains("silenced") && enemy.Damage == 2 * bonus, "red adds damage to the cat's silence");
        var center = Place(game, "G04", 1, 4);
        var right = Place(game, "G13", 1, 5);
        Cast(game, "B31", center.Id);
        Check(center.Flags.Contains("silenced") &&
            game.Entities.Values.Count(u => u.CardId == "PF1_BUD" && u.Slot != null) == bonus,
            "veil silences first, then summons with green");
        var seahorse = Place(game, "B32", 0, 4);
        Check(center.Flags.Contains("feeble") && seahorse.ArmorLeft == bonus &&
            game.Entities[game.Slots[0][3]!.Value].ArmorLeft == bonus, "seahorse weakens opposite and protects with green");
        Cast(game, "B33", right.Id);
        Check(right.Damage == 2 && right.ArmorLeft == 3 && right.Flags.Contains("feeble") == supported,
            "shattertide pierces armor with or without red weakness");
        game.Effects.Expire(game, "end_of_round");
        Check(!center.Flags.Contains("feeble") && !right.Flags.Contains("feeble") && seahorse.ArmorLeft == 0,
            "seahorse and shattertide effects last one round");

        game = SupportBoard(supported);
        var left = Place(game, "G03", 1, 3);
        center = Place(game, "G04", 1, 4);
        right = Place(game, "G03", 1, 5);
        var hare = Place(game, "B34", 0, 3);
        Check(left.Flags.Contains("stunned") && hare.Tags["atk"] == hare.Base["atk"] + bonus &&
            hare.Tags["health"] == hare.Base["health"] + bonus, "hare stuns and grows with green");
        Cast(game, "B35", center.Id);
        Check(center.Flags.Contains("stunned") && left.Damage == bonus && right.Damage == bonus && center.Damage == 0,
            "frostfire stuns the target and red burns just its neighbors");
    }

    private static void AllianceLesson()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            var frames = Recording.Alliance(seat).Frames;
            JsonNode Hero(int frame) => frames[frame].View["entities"]!["64"]!;
            JsonNode Mantis(int frame) => frames[frame].View["entities"]!["14"]!;
            Check(frames.All(f => !string.IsNullOrEmpty(f.Caption) && (int)f.Legal["player"]! == seat),
                "alliance lesson has a caption and legal projection at every step");
            Check((int)Mantis(2)["armorLeft"]! == 1 && (int)Mantis(4)["armorLeft"]! == 3 && (int)Mantis(6)["damage"]! == 0 &&
                (int)Mantis(6)["tags"]!["atk"]! == 6 && (int)Hero(6)["tags"]!["atk"]! == 3,
                "red support and stance prevent the hit, the mantis grows twice");
            Check((int)Hero(8)["skillCooldown"]! == 1 && (int)Hero(10)["skillCooldown"]! == 0 &&
                (int)Mantis(10)["tags"]!["health"]! == 9 && (int)Mantis(12)["tags"]!["atk"]! == 8 &&
                (int)Hero(12)["skillCooldown"]! == 2 &&
                (int)Hero(13)["skillCooldown"]! == 1 && (bool)Hero(13)["skillUsed"]! &&
                (int)Hero(15)["skillCooldown"]! == 0 && (int)frames[^1].View["round"]! == 3,
                "blue support restores the skill, red support saves one round after the recast");
        }
    }
}
