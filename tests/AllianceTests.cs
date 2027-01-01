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
        SameColorCardChoices();
        PartialCooldown();
        AllianceLesson();
    }

    private static void SupportEligibility()
    {
        var game = SkillField("RED", "STAR");
        Place(game, "G01", 0, 1);
        Play(game, "R26", 2);
        var solo = game.Entities[game.Slots[0][2]!.Value];
        Check(solo.MaxHealth == solo.BaseStats.Health && game.Priority == 0,
            "enemy hero, friendly minion and undeployed hero do not grant green support or prevent a solo play");
        var locked = game.Create(0, "PF1_G27", "hand");
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = locked.Id }).Reason == "color_locked",
            "red support cannot replace a missing green caster");
        var ally = game.Entities[65];
        game.Move(ally.Id, "board", 6);
        ally.BaseFlags.UnionWith([UnitFlag.Silenced, UnitFlag.Stunned]);
        game.Effects.RefreshStats();
        var horse = Place(game, "R26", 0, 5);
        Check(horse.MaxHealth == horse.BaseStats.Health + 1 && solo.MaxHealth == solo.BaseStats.Health,
            "a stunned and silenced hero still grants support without retroactive growth");
        var other = Place(game, "HERO_DUEL", 0, 7);
        var next = Place(game, "R26", 0, 3);
        Check(next.MaxHealth == next.BaseStats.Health + 1, "two matching heroes grant only one bonus");
        ally.Damage = ally.MaxHealth;
        other.Damage = other.MaxHealth;
        game.ResolveDeaths();
        var late = Place(game, "R26", 0, 6);
        Check(!game.HasHeroColor(0, "green") && late.MaxHealth == late.BaseStats.Health &&
            horse.MaxHealth == horse.BaseStats.Health + 1, "fountain heroes stop supporting future plays");

        game = SupportBoard(true);
        var victim = Place(game, "G01", 1, 3);
        var growth = game.Create(1, "PF1_G10", "graveyard");
        game.Effects.Play(growth.Id);
        game.Effects.Respond(victim.Id);
        victim.Damage = victim.BaseStats.Health;
        game.EventLog.Clear();
        Place(game, "B30", 0, 3);
        Check(victim.Slot == null && victim.Damage == victim.BaseStats.Health && !game.EventLog.Any(e => (string?)e!["name"] == "damaged"),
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
        var game = SkillField("GREEN", "SPRING", 6, "DUEL");
        Play(game, "G28", 5);
        var mantis = game.Entities[game.Slots[0][5]!.Value];
        mantis.Damage = 3;
        game.Effects.TriggerEvent("combat_ended");
        Check(mantis.Damage == 1 && mantis.Attack == mantis.BaseStats.Attack + 1 && mantis.MaxHealth == mantis.BaseStats.Health + 1,
            "the same surviving neighbor is healed by the sage and grown by spring");

        game = SkillField("FROST", "BLUE", third: "STAR");
        Play(game, "B04");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Check(game.Players[0].Crystals == 4 && game.Entities[63].PassiveCooldown == 1,
            "the three-mana shove refunds two mana");
        Pass(game);
        Use(game, 66);
        Check(game.Entities[66].Slot == 5 && game.Entities[66].Damage == 4 && game.Players[0].Crystals == 2,
            "the follow-up skill damages the stunned target without a second refund");
    }

    private static void SameColorCardChoices()
    {
        foreach (var (code, attack, heroBonus, minionBonus) in new[] { ("R01", 1, 2, 0), ("R43", 2, 1, 1) })
        {
            var game = new GameMatch();
            var hero = Place(game, "HERO_RED", 0, 1);
            var minion = Place(game, "G03", 0, 3);
            var rider = Place(game, code, 0, 2);
            Check(rider.Attack == attack && hero.Attack == hero.BaseStats.Attack + heroBonus &&
                minion.Attack == minion.BaseStats.Attack + minionBonus, $"{code} flanked by a hero and a minion");
            game.Effects.Expire("end_of_round");
            Check(hero.Attack == hero.BaseStats.Attack && minion.Attack == minion.BaseStats.Attack,
                $"{code} bonuses last one round");
        }

        var field = SkillField("DUEL", "SPRING");
        var wounded = Place(field, "G03", 0, 2);
        wounded.Damage = 4;
        Play(field, "G10");
        Step(field, 0, new() { ["t"] = "respond", ["chosen"] = wounded.Id });
        Check(field.Priority == 0 && field.Players[0].Crystals == 3 && wounded.Damage == 4 &&
            wounded.Attack == wounded.BaseStats.Attack + 2 && wounded.MaxHealth == wounded.BaseStats.Health + 2,
            "quick blessing retains priority and leaves existing wounds");
        Play(field, "G12");
        Step(field, 0, new() { ["t"] = "respond", ["chosen"] = wounded.Id });
        Check(field.Priority == 1 && field.Players[0].Crystals == 1 && wounded.Damage == 0 &&
            wounded.Attack == wounded.BaseStats.Attack + 4 && wounded.MaxHealth == wounded.BaseStats.Health + 4,
            "prayer also heals four and gives the opponent a turn");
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
        var game = new GameMatch(settings: MatchSettings.Standard with { Slots = 9 });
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
        Check(captain.Attack == captain.BaseStats.Attack + 2 && captain.ArmorLeft == captain.BaseStats.Armor &&
            horse.Attack == horse.BaseStats.Attack + bonus && horse.MaxHealth == horse.BaseStats.Health + bonus &&
            game.Zones["p0:hand"].Count == hand + bonus, "courser grows with green, horn draws with blue");
        game.Effects.Expire("end_of_round");
        Check(captain.Attack == captain.BaseStats.Attack && horse.Attack == horse.BaseStats.Attack + bonus,
            "only the horn wears off");
        Cast(game, "R07", captain.Id);
        Check(captain.Attack == captain.BaseStats.Attack + 2 && captain.ArmorLeft == captain.BaseStats.Armor + 1 &&
            game.Zones["p0:hand"].Count == hand + bonus, "stance protects the hero without drawing, even with blue support");
        var thorns = Place(game, "G06", 1, 6);
        game.Effects.ResolveStrikes([new(captain.Id, thorns.Id, captain.Attack)]);
        Check(captain.ArmorLeft == 0 && captain.Damage == 0, "the extra armor absorbs the second point of retaliation");

        game = SupportBoard(supported);
        var right = Place(game, "G03", 1, 5);
        var herald = Place(game, "R14", 0, 5);
        Check(right.IsFeeble && herald.ArmorLeft == herald.BaseStats.Armor + bonus,
            "the herald weakens its opponent and gains armor with green support");
        var flanker = Place(game, "G03", 1, 3);
        Cast(game, "R33", flanker.Id);
        Check(flanker.IsFeeble && flanker.IsStunned == supported, "rift adds blue stun");
        game.Effects.Expire("end_of_round");
        Check(herald.Armor == herald.BaseStats.Armor + bonus && !right.IsFeeble,
            "the herald keeps its support armor after the weakness expires");

        var guard = Place(game, "R51", 0, 6);
        var hero = Place(game, "HERO_BULL", 0, 7);
        game.Effects.ResolveStrikes([new(right.Id, hero.Id, 1)]);
        game.Effects.Expire("end_of_round");
        Check(guard.Armor == guard.BaseStats.Armor + bonus && hero.Armor == 0 && right.Damage == 1,
            "green permanently armors the companion, which retaliates with or without support");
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
        Check(trio.All(u => u.Attack == u.BaseStats.Attack + 2 * bonus) && left.ArmorLeft == 2 &&
            right.ArmorLeft == 2 && bird.ArmorLeft == 1, "ivy dance covers all three allies");
        game.Effects.Expire("end_of_round");
        Check(trio.All(u => u.Attack == u.BaseStats.Attack) && left.ArmorLeft == 2 && bird.ArmorLeft == 1,
            "the armor lasts longer than the red attack bonus");

        game = SupportBoard(supported);
        var mantis = Place(game, "G28", 0, 4);
        var enemy = Place(game, "G04", 1, 4);
        game.Effects.ResolveStrikes([new(mantis.Id, enemy.Id, 3)]);
        game.Effects.ResolveStrikes([new(mantis.Id, game.Players[1].BaseId, 4)]);
        Check(mantis.ArmorLeft == bonus && mantis.Attack == mantis.BaseStats.Attack + 1 &&
            mantis.MaxHealth == mantis.BaseStats.Health + 1, "mantis grows against a unit but never a base");
        var hero = Place(game, "HERO_DUEL", 0, 5);
        hero.SkillCooldown = 2;
        var spring = game.Create(0, "PF1_G29", "graveyard");
        game.Effects.Play(spring.Id);
        Check(!Options(game).Contains(hero.Id) && Options(game).Contains(mantis.Id) && !Options(game).Contains(enemy.Id),
            "moonlit spring only targets allied minions");
        var far = Place(game, "HERO_BRIAR", 0, 6);
        far.SkillCooldown = 2;
        game.Effects.Respond(mantis.Id);
        Check(mantis.MaxHealth == mantis.BaseStats.Health + 3 && hero.MaxHealth == hero.BaseStats.Health &&
            hero.SkillCooldown == 2 - bonus && far.SkillCooldown == 2,
            "spring grows the minion and blue cools only neighboring heroes");

        var drake = Place(game, "G30", 0, 3);
        game.Effects.ResolveStrikes([new(enemy.Id, drake.Id, 1)]);
        Check(drake.HasTaunt == supported && enemy.Damage == 5, "drake retaliates even without taunt");
        Cast(game, "G31", mantis.Id);
        Check(mantis.HasTaunt, "crown taunts on cast");
        game.Effects.Expire("end_of_combat");
        game.Effects.Expire("end_of_round");
        Check(!drake.HasTaunt && !mantis.HasTaunt && mantis.ArmorLeft == 1 + bonus &&
            mantis.Attack == mantis.BaseStats.Attack + 1 + bonus, "only the armor and red growth persist");

        game = SupportBoard(supported);
        hand = game.Zones["p0:hand"].Count;
        Place(game, "WOLF", 0, 3);
        var tracker = Place(game, "G32", 0, 4);
        var wolves = game.Entities.Values.Where(u => u.CardId == "PF1_WOLF" && u.Slot != null).ToList();
        Check(wolves.Count == 2 && wolves.All(w => w.Attack == 2 + 2 * bonus) &&
            tracker.Attack == tracker.BaseStats.Attack, "red buffs both old and newly summoned wolves");
        Cast(game, "G33");
        Check(wolves.All(w => w.ArmorLeft == 3) && tracker.ArmorLeft == 3 && game.Zones["p0:hand"].Count == hand + bonus,
            "vigil protects the team and draws with blue");
        game.Effects.Expire("end_of_round");
        Check(wolves.All(w => w.ArmorLeft == 0 && w.Attack == 2), "wolf attack and armor expire together");

        game = SupportBoard(supported);
        left = Place(game, "G05", 0, 3);
        right = Place(game, "G03", 0, 5);
        var bear = Place(game, "G34", 0, 4);
        Check(bear.Cost == 5 && bear.Attack == bear.BaseStats.Attack + 2 * bonus,
            "the five-crystal bear receives its own red support bonus");
        game.Effects.TriggerEvent("combat_ended");
        left.Damage = 5;
        right.Damage = 2;
        Cast(game, "G35");
        Check(left.MaxHealth == left.BaseStats.Health + 1 && right.MaxHealth == right.BaseStats.Health + 1 &&
            left.Damage == 1 && right.Damage == 0 &&
            game.Entities.Values.Count(u => u.CardId == "PF1_BUD" && u.Slot != null) == bonus,
            "bear grows its neighbors, rain heals up to four and blue summons a bud");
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
        Check(marten.Slot == 5 && friend.Slot == 4 && marten.Attack == marten.BaseStats.Attack + bonus &&
            friend.MaxHealth == friend.BaseStats.Health + bonus, "green grows both targets after the swap");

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
        var cat = Place(game, "B30", 0, 3);
        Check(enemy.IsSilenced && enemy.Damage == 2 * bonus, "red adds damage to the cat's silence");
        var center = Place(game, "G04", 1, 4);
        var right = Place(game, "G13", 1, 5);
        Cast(game, "B31", center.Id);
        Check(center.IsSilenced &&
            game.Entities.Values.Count(u => u.CardId == "PF1_BUD" && u.Slot != null) == bonus,
            "veil silences first, then summons with green");
        var seahorse = Place(game, "B32", 0, 4);
        Check(center.IsFeeble && seahorse.ArmorLeft == bonus && cat.ArmorLeft == bonus,
            "seahorse weakens opposite and protects with green");
        var envoy = Place(game, "HERO_MIRROR", 0, 5);
        Check(envoy.Armor == envoy.BaseStats.Armor, "seahorse armor only covers allies present on play");
        Cast(game, "B33");
        Check(right.Damage == 0 && right.ArmorLeft == 1 && right.IsFeeble == supported,
            "shattertide deals normal damage to each envoy's lane with optional red weakness");
        game.Effects.Expire("end_of_round");
        Check(!center.IsFeeble && !right.IsFeeble && seahorse.Armor == 0 && cat.Armor == 0,
            "seahorse and shattertide effects last one round");

        game = SupportBoard(supported);
        var left = Place(game, "G03", 1, 3);
        center = Place(game, "G04", 1, 4);
        right = Place(game, "G03", 1, 5);
        var hare = Place(game, "B34", 0, 3);
        Check(left.IsStunned && hare.Attack == hare.BaseStats.Attack + bonus &&
            hare.MaxHealth == hare.BaseStats.Health + bonus, "hare stuns and grows with green");
        Cast(game, "B35", center.Id);
        Check(center.IsStunned && left.Damage == bonus && right.Damage == bonus && center.Damage == 0,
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
            Check((int)Mantis(2)["armorLeft"]! == 1 && (int)Hero(3)["skillCooldown"]! == 1 &&
                (int)Mantis(5)["damage"]! == 2 && (int)Mantis(5)["tags"]!["atk"]! == 6 && (int)Hero(5)["tags"]!["atk"]! == 3,
                "red support absorbs one damage and the mantis grows twice during the opening cooldown");
            Check((int)Hero(7)["skillCooldown"]! == 0 && (int)Hero(8)["skillCooldown"]! == 2 &&
                (int)Mantis(8)["tags"]!["atk"]! == 8 && (int)Mantis(10)["tags"]!["health"]! == 9 &&
                (int)Hero(10)["skillCooldown"]! == 1 && (bool)Hero(10)["skillUsed"]! &&
                (int)Hero(12)["skillCooldown"]! == 0 && !(bool)Hero(12)["skillUsed"]! &&
                (int)frames[^1].View["round"]! == 3,
                "the skill is ready on round two, then blue and red support refresh it together");
            Check((int?)frames[12].View["priority"] == 0 && (int?)frames[13].View["priority"] == 1 &&
                (int?)frames[14].View["initiative"] == 0, "the opponent passes last after the quickcast chain");
        }
    }
}
