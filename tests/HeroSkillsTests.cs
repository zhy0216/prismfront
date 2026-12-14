using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void HeroSkills()
    {
        EveryHeroCanAct();
        SkillRestrictions();
        KhanAndFalcon();
        SiegeBreachAndFire();
        GrowthAndDuel();
        ThornsAndWolves();
        RefractionAndStars();
        SilenceAndPiercing();
        FrostAndRevival();
        CooldownAndRefresh();
        NaturalRecovery();
        SpellResolution();
        SignatureLesson();
    }

    private static GameMatch SkillField(string lead, string partner = "STAR", int secondSlot = 8, string? third = null)
    {
        third ??= new[] { "RED", "GREEN", "STAR" }.First(id => id != lead && id != partner);
        var deck = GameMatch.BuildDeck("PF1_HERO_" + lead, "PF1_HERO_" + partner, "PF1_HERO_" + third);
        var game = new GameMatch(deck: deck, opponentDeck: GameMatch.BuildDeck(
            "PF1_HERO_GREEN", "PF1_HERO_STAR", "PF1_HERO_FALCON"));
        for (int side = 0; side < 2; side++)
        {
            var heroes = game.Zones[$"p{side}:fountain"];
            Step(game, side, new()
            {
                ["t"] = "deploy", ["picks"] = new JsonArray(
                    new JsonObject { ["hero"] = heroes[0], ["slot"] = 4 },
                    new JsonObject { ["hero"] = heroes[1], ["slot"] = side == 0 ? secondSlot : 8 })
            });
        }
        return game;
    }

    private static JsonObject Skill(int id, JsonNode? choice = null) =>
        new() { ["t"] = "use_skill", ["hero"] = id, ["chosen"] = choice };

    private static JsonArray Use(GameMatch game, JsonNode? choice = null, int hero = 63) =>
        Step(game, 0, Skill(hero, choice));

    private static void EveryHeroCanAct()
    {
        var names = new HashSet<string>();
        foreach (var key in GameMatch.HeroColors.Keys)
        {
            var script = GameMatch.Cards.GetProperty(key).GetProperty("script");
            foreach (var type in new[] { "active", "passive" })
            {
                var skill = script.GetProperty(type);
                Check(names.Add(skill.GetProperty("name").GetString()!) && skill.GetProperty("text").GetString()!.Length > 0,
                    $"{key} distinct named {type} with rules text");
            }

            var game = SkillField(key["PF1_HERO_".Length..], key == "PF1_HERO_STAR" ? "GREEN" : "STAR");
            Place(game, "G02", 0, 3).Damage = 1;
            Place(game, "G05", 1, 2);
            Place(game, "G05", 1, 3);
            game.EventLog.Clear();
            var legal = game.Legal(0);
            var actions = legal["actions"]!.AsArray().Where(row => (string?)row!["t"] == "use_skill" &&
                (int)row["intent"]!["hero"]! == 63).Select(row => row!["intent"]!.AsObject()).ToArray();
            var offer = legal["useSkill"]!.AsArray().Single(r => (int)r!["hero"]! == 63)!;
            var active = script.GetProperty("active");
            int cost = active.GetProperty("cost").GetInt32();
            bool quick = active.TryGetProperty("quick", out var speed) && speed.GetBoolean();
            Check((bool)offer["legal"]! && (int)offer["cost"]! == cost &&
                actions.Length == (offer["options"]?.AsArray().Count ?? 1) && actions.Length > 0, $"{key} skill offer");
            var view = game.View(0);
            foreach (var action in actions)
                Check(GameMatch.Predict(view, skill: 63, choice: action["chosen"]) != null, $"{key} forecast every choice");
            Check(JsonNode.DeepEquals(game.View(0), view), $"{key} isolated skill previews");
            var events = Step(game, 0, JsonNode.Parse(actions[0].ToJsonString())!.AsObject());
            Check((string?)events[0]!["kind"] == "use_skill" && (string?)events[1]!["name"] == "skill_used" &&
                (int)events[1]!["source"]! == 63 && (string?)events[1]!["cardId"] == key &&
                game.Players[0].Crystals == 5 - cost && game.PendingInput == null && game.Entities[63].SkillUsed &&
                game.Priority == (quick ? 0 : 1), $"{key} atomic execution and cost");
            Check((bool)game.View(1)["entities"]!["63"]!["skillUsed"]! &&
                (int)game.View(1)["entities"]!["63"]!["skillCooldown"]! == active.GetProperty("cooldown").GetInt32() &&
                new GameMatch(game.View(0)).Entities[63].SkillUsed, $"{key} visible cooldown in both projections");
        }
        Check(names.Count == 30, "all thirty hero skills");
    }

    private static void SkillRestrictions()
    {
        static void Reject(GameMatch game, string reason, JsonObject skill, int seat = 0)
        {
            var before = game.View(0);
            var result = game.Submit(seat, skill);
            Check(!result.Ok && result.Reason == reason && result.Events.Count == 0 &&
                JsonNode.DeepEquals(before, game.View(0)) && game.EventLog.Count == 0, $"reject skill: {reason}");
        }
        Reject(new GameMatch(), "wrong_phase", Skill(63));
        var game = SkillField("RED", "GREEN");
        Reject(game, "wrong_player", Skill(66), 1);
        Reject(game, "unknown_entity", Skill(-1));
        Reject(game, "wrong_zone", Skill(66));
        Reject(game, "wrong_zone", Skill(65));
        Reject(game, "no_target", Skill(63));
        Reject(game, "no_target", Skill(64));
        var ally = Place(game, "R02", 0, 3);
        Check(ally.ArmorLeft == 1 && Place(game, "R02", 0, 1).ArmorLeft == 0,
            "the fighter gains armor only on entry next to a hero");
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63, ally.Id));
        Place(game, "G03", 1, 3);
        game.EventLog.Clear();
        ally.BaseFlags.Add("stunned");
        game.Effects.Refresh(game);
        Reject(game, "no_target", Skill(63, ally.Id));
        ally.BaseFlags.Clear();
        game.Effects.Refresh(game);
        Reject(game, "not_hero", Skill(ally.Id));
        Reject(game, "invalid_choice", Skill(63));
        Reject(game, "invalid_choice", Skill(63, ally.Id.ToString()));
        Reject(game, "invalid_choice", Skill(63, 66));
        Reject(game, "invalid_choice", Skill(63, 64));
        game.Players[0].Crystals = 0;
        Reject(game, "not_enough_crystals", Skill(63, ally.Id));
        game.Players[0].Crystals = 5;
        Play(game, "R07");
        Reject(game, "awaiting_input", Skill(63, ally.Id));

        game = SkillField("FALCON", "BRIAR");
        Reject(game, "invalid_choice", Skill(63, "up"));
        Reject(game, "invalid_choice", Skill(63, 1));
        Reject(game, "invalid_choice", Skill(64, 63));
        game = SkillField("MOON");
        for (int slot = 0; slot < 9; ++slot)
            if (game.Slots[0][slot] == null) Place(game, "G05", 0, slot);
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63));
    }

    private static void KhanAndFalcon()
    {
        var game = SkillField("RED");
        var scout = Place(game, "R01", 0, 3);
        var brute = Place(game, "R03", 0, 5);
        var guard = Place(game, "G05", 1, 3);
        Check(scout.Tags["atk"] == 4 && brute.Tags["atk"] == 4, "only cheap neighbors gain the khan's aura");
        Cast(game, "R17", 63);
        Use(game, scout.Id);
        Check(guard.Damage == 6 && scout.Damage == 0 && game.Priority == 0 && !game.Entities[64].SkillUsed &&
            game.Submit(0, Skill(63, scout.Id)).Reason == "skill_used", "charge uses aura and drum with no return hit");
        game.Move(scout.Id, "board", 1);
        game.Effects.Refresh(game);
        Check(scout.Tags["atk"] == 5, "leaving the khan retains only the drum");
        Use(game, scout.Id, 64);
        Check(game.Entities[64].SkillUsed, "another hero can act in the same round");
        game.Effects.Expire(game, "end_of_round");
        Check(scout.Tags["atk"] == 3, "drum expires");

        game = SkillField("FALCON");
        var bird = Place(game, "R18", 0, 0);
        var plain = Place(game, "R01", 0, 1);
        var wing = Place(game, "R01", 0, 3);
        var left = Place(game, "R18", 0, 5);
        Check(bird.Tags["atk"] == 6 && plain.Tags["atk"] == 3, "aura rewards diagonal allies only");
        Use(game, "right");
        var forecast = GameMatch.Predict(game.View(1))!;
        Check(wing.Tags["direction"] == 1 && wing.Tags["atk"] == 4 && left.Tags["direction"] == -1,
            "a formation redirects only adjacent straight attackers");
        Check(forecast.Attacks.Any(a => a is { Seat: 0, Slot: 4, Direction: 1, Amount: 6, Open: true }),
            "falcon diagonally attacks once in the reconstructed position");
        game.Effects.Expire(game, "end_of_round");
        Check(game.Entities[63].Tags["direction"] == 0 && game.Entities[63].Tags["atk"] == 5 &&
            wing.Tags["direction"] == 0 && bird.Tags["atk"] == 6, "only temporary diagonal aim expires");
    }

    private static void SiegeBreachAndFire()
    {
        var game = SkillField("FORGE");
        var target = Place(game, "G01", 1, 2);
        var left = Place(game, "G03", 1, 1);
        var right = Place(game, "G03", 1, 3);
        Use(game, target.Id);
        Check(left.Damage == 1 && right.Damage == 1 && target.Slot == null, "lava reaches both sides of lethal target");
        Cast(game, "G11", 63, 66);
        Check(game.Entities[2].Damage == 0, "attacking heroes does not trigger siege");
        var giant = Place(game, "R06", 0, 1);
        Cast(game, "G11", giant.Id, right.Id);
        Check(game.Entities[2].Damage == 2, "the giant and castellan both siege in a duel");

        game = SkillField("BREACH");
        Place(game, "G03", 0, 3);
        Place(game, "G03", 0, 5);
        Check(game.Entities[66].Flags.Contains("feeble"), "the opposing hero is feeble while facing the rhino");
        Use(game, 66);
        var arrows = GameMatch.Predict(game.View(1))!.Attacks.Where(a => a.Seat == 0 && a.Slot is >= 3 and <= 5);
        Check(arrows.Select(a => a.Direction).SequenceEqual([1, 0, -1]) && arrows.Sum(a => a.Overflow) == 8,
            "encirclement focuses three lanes on the feeble target");
        game.Move(63, "board", 2);
        game.Effects.Refresh(game);
        Check(!game.Entities[66].Flags.Contains("feeble") && game.Entities[66].Flags.Contains("taunt"),
            "only the passive follows the rhino");
        game.Effects.Expire(game, "end_of_round");
        Check(!game.Entities[66].Flags.Contains("taunt"), "temporary enemy taunt expires");

        game = SkillField("SUN");
        Cast(game, "B02");
        Check(game.Entities[66].Damage == 1, "even a draw spell sets up scorch");
        Use(game, 66);
        Check(game.Entities[66].Damage == 5 && game.Entities[2].Damage == 0,
            "scorch deals four to wounded units and is not itself a spell");
        game = SkillField("SUN");
        game.Entities[2].Damage = 34;
        Use(game, 2);
        Check(game.Winner is 0, "scorch can finish a base immediately");
    }

    private static void GrowthAndDuel()
    {
        var game = SkillField("GREEN", "SPRING", 5);
        var left = Place(game, "G03", 0, 3);
        var right = Place(game, "G03", 0, 6);
        left.Damage = 3;
        game.Entities[64].Damage = 2;
        Use(game);
        Check(left.Tags["atk"] == 5 && game.Entities[64].Tags["atk"] == 4 && right.Tags["atk"] == 4,
            "the sage buffs both neighboring allies, including heroes");
        game.Effects.Event(game, "combat_ended");
        Check(left.Damage == 1 && game.Entities[64].Damage == 0 && right.Tags["atk"] == 5 &&
            game.Entities[63].Tags["atk"] == 4, "sage heals neighbors and spring grows only minions");
        Pass(game);
        Check(game.Submit(0, Skill(64, right.Id)).Reason == "invalid_choice", "cannot waste dew on a healthy ally");
        Use(game, left.Id, 64);
        Check(left.Damage == 0 && game.Entities[game.Slots[0][0]!.Value].CardId == "PF1_BUD",
            "dew heals up to maximum and seedlings immediately fill a slot");

        game = SkillField("SPRING");
        for (int i = 0; i < 9; ++i)
            if (game.Slots[0][i] == null) Place(game, "G03", 0, i);
        game.Entities[63].Damage = 4;
        game.EventLog.Clear();
        Check(!Use(game, 63).Any(e => (string?)e!["name"] == "unit_summoned") && game.Entities[63].Damage == 1,
            "dew heals without displacing a unit on a full board");

        game = SkillField("DUEL");
        var monster = Place(game, "G03", 1, 2);
        Use(game);
        Check(game.Priority == 0 && game.Entities[63].ArmorLeft == 2, "quick stance before duel");
        Cast(game, "G11", 63, monster.Id);
        Check(monster.Slot == null && monster.Damage == 6 && game.Entities[63].Damage == 2 &&
            game.Entities[63].Tags["atk"] == 7 && game.Entities[63].Tags["health"] == 7,
            "lethal duel still trades blows, stance absorbs two and a survivor grows");
        game.Effects.Expire(game, "end_of_round");
        Check(game.Entities[63].Tags["atk"] == 5 && game.Entities[63].Tags["armor"] == 0,
            "stance ends and growth remains");
        var thorns = Place(game, "G06", 1, 3);
        game.Entities[63].Damage = 4;
        // A paid duel gives the opponent priority, so their thorns resolve first.
        Play(game, "G11");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = thorns.Id });
        Check(game.Entities[63].Slot == null && game.Entities[63].Enchantments.Count == 1,
            "lethal retaliation before growth cannot buff a fallen champion");
    }

    private static void ThornsAndWolves()
    {
        var game = SkillField("BRIAR");
        var attacker = Place(game, "G03", 1, 3);
        Use(game);
        var lady = game.Entities[63];
        Check(lady.ArmorLeft == 4 && lady.Flags.Contains("taunt"), "thorn armor upgrades printed armor");
        game.ResolveRound();
        Check(lady.Damage == 4 && game.Entities[66].Damage == 5 && !lady.Flags.Contains("taunt") &&
            lady.Tags["armor"] == 1 && game.EventLog.Any(e => (string?)e!["name"] == "damaged" &&
                (int?)e["source"] == 63 && (int)e["target"]! == attacker.Id && (int)e["amount"]! == 2) &&
            attacker.Damage == 0, "both attackers take thorns before the opposing sage heals its neighbor");

        game = SkillField("MOON");
        var forecast = GameMatch.Predict(game.View(0), skill: 63)!;
        var spawn = Use(game).Single(e => (string?)e!["name"] == "unit_summoned")!;
        var pup = game.Entities[(int)spawn["target"]!];
        Check((int)spawn["source"]! == 63 && forecast.Summons.Single().Key == pup.Id &&
            forecast.Summons[pup.Id] is { Slot: 0, Attack: 2, Armor: 1 } && pup.Slot == 0 &&
            pup.Flags.Contains("feeble") && pup.ArmorLeft == 1, "the summoned wolf immediately has moon armor");
        Cast(game, "G17");
        var wolves = game.Entities.Values.Where(e => e.CardId == "PF1_WOLF").ToList();
        Check(wolves.Count == 3 && wolves.All(e => e.ArmorLeft == 1), "the aura also applies to wolves from cards");
        game.Move(63, "fountain");
        game.Effects.Refresh(game);
        Check(wolves.All(e => e.ArmorLeft == 0), "moon armor ends when its source leaves");

        game = SkillField("MOON");
        Cast(game, "G17");
        Use(game);
        Check(game.Zones["p0:board"].Select(id => game.Entities[id]).Where(e => e.CardId == "PF1_WOLF")
            .Select(e => e.Tags["atk"]).SequenceEqual([4, 4, 2]), "howl empowers only wolves already present");
        game = SkillField("MOON");
        var wolf = Place(game, "WOLF", 0, 0);
        for (int i = 1; i < 9; i++) if (game.Slots[0][i] == null) Place(game, "G03", 0, i);
        game.EventLog.Clear();
        Check(!Use(game).Any(e => (string?)e!["name"] == "unit_summoned") && wolf.Tags["atk"] == 4,
            "howl can rally an existing pack on a full board");
    }

    private static void RefractionAndStars()
    {
        var game = SkillField("BLUE");
        var mage = game.Entities[63];
        var keeper = game.Entities[64];
        Check(game.Submit(0, Skill(63, 63)).Reason == "invalid_choice", "swap excludes the caster");
        Use(game, 64);
        Check(mage.Slot == 8 && keeper.Slot == 4 && mage.ArmorLeft == 1 && keeper.ArmorLeft == 1 && keeper.Tags["atk"] == 5 &&
            !game.Players[0].Shifted, "skill swap protects both units without spending shift");
        Pass(game);
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = 64, ["slot"] = 3 });
        Check(keeper.ArmorLeft == 2, "normal movement triggers the cloak");
        Pass(game);
        int hand = game.Zones["p0:hand"].Count;
        var events = Use(game, 64, 64);
        var draws = game.ProjectEvents(1, events).Where(e => (string?)e!["name"] == "card_drawn").ToList();
        Check(keeper.ArmorLeft == 3 && game.Zones["p0:hand"].Count == hand + 2 && draws.Count == 2 &&
            draws.All(draw => draw!["cardId"] == null && (int)draw["target"]! < 0) &&
            game.FirstPasser == 1 && game.ConsecutivePasses == 0,
            "star skill preserves draw privacy and initiative but breaks the pass streak");
        game.Effects.Expire(game, "end_of_round");
        Check(keeper.ArmorLeft == 1, "starlight armor lasts after the movement bonuses expire");
        game.Effects.Strikes(game, [new(66, 64, 8)]);
        Check(keeper.Slot == null && game.Zones["p0:hand"].Count == hand + 3,
            "even a lethal strike triggers the archivist's passive draw");
    }

    private static void SilenceAndPiercing()
    {
        var game = SkillField("VOID");
        var guardian = game.Entities[66];
        var armor = Place(game, "G15", 1, 3);
        Check(guardian.ArmorLeft == 1, "enemy enchantment fixture");
        Use(game, 66);
        Check(guardian.Flags.Contains("silenced") && guardian.ArmorLeft == 0 &&
            game.Submit(1, Skill(66)).Reason == "silenced", "silence disables active and clears enchantments");
        armor.Damage = 2;
        game.Effects.Event(game, "combat_began");
        game.Effects.Event(game, "combat_ended");
        Check(guardian.Damage == 3 && armor.Damage == 2, "condemnation hits a silenced enemy whose passive cannot heal");
        int card = game.Create(1, "PF1_G01", "hand").Id;
        Check((bool)game.Legal(1)["playCard"]!.AsArray().Single(e => (int)e!["card"]! == card)!["legal"]!,
            "the silenced hero still unlocks green cards");

        game = SkillField("VOID");
        Cast(game, "B21", 66);
        Check(GameMatch.Predict(game.View(0), skill: 63, choice: 66)!.Fallen.Contains(66),
            "the judge previews a kill on an already silenced hero");
        Use(game, 66);
        Check(game.Entities[66].RespawnAt == 3, "a second silence from judgment removes the hero immediately");

        game = SkillField("MIRROR");
        var enemy = game.Entities[66];
        Place(game, "G15", 1, 5);
        Use(game, 66);
        Check(enemy.Flags.Contains("feeble") && enemy.ArmorLeft == 1 && enemy.Damage == 2, "mirror fracture pierces");
        game.Effects.Event(game, "combat_began");
        Check(enemy.ArmorLeft == 1 && enemy.Damage == 4, "shatter follows the mark before combat and pierces armor");
        game = SkillField("MIRROR");
        var row = new[] { Place(game, "G05", 1, 3), game.Entities[66], Place(game, "G05", 1, 5) };
        Play(game, "B13");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Check(game.Priority == 0 && row.All(unit => unit.Flags.Contains("feeble")) &&
            !game.Entities[67].Flags.Contains("feeble"), "prism marks exactly three lanes and retains priority");
        game.Effects.Expire(game, "end_of_round");
        Check(row.All(unit => !unit.Flags.Contains("feeble")), "all three prism marks expire together");
    }

    private static void FrostAndRevival()
    {
        var game = SkillField("FROST");
        Play(game, "B25");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Use(game, 66);
        Check(game.Entities[66].Flags.Contains("stunned") && game.Entities[66].Damage == 4 &&
            game.Entities[63].ArmorLeft == 2 && game.Players[0].Crystals == 1,
            "quick frost sets up four damage without applying stun or granting frost armor twice");
        game = SkillField("FROST");
        var frost = game.Entities[63];
        var foe = game.Entities[66];
        Use(game, 66);
        Check(foe.Flags.Contains("stunned") && frost.ArmorLeft == 2 && game.Submit(1, Skill(66)).Reason == "stunned",
            "ice armor and active lock");
        Place(game, "G03", 1, 3);
        Cast(game, "B24", 66);
        Check(frost.ArmorLeft == 3, "only newly stunned enemies trigger armor, including from cards");
        Pass(game);
        Pass(game);
        Check(!foe.Flags.Contains("stunned") && frost.ArmorLeft == 1 && !frost.SkillUsed, "new round resets usage and armor");
        for (int i = 0; i < 2; ++i) Step(game, i, MatchBot.Fallback(game.View(i), game.Legal(i)));
        Check(game.Priority == 1, "passer now has priority");
        var silence = game.Create(1, "PF1_B03", "graveyard");
        game.Effects.Play(game, silence.Id);
        game.Effects.Respond(game, 63);
        Pass(game);
        Check(game.Submit(0, Skill(63, 66)).Reason == "silenced", "silence persists until death");
        frost.Damage = frost.Tags["health"];
        game.Deaths();
        Check(game.Submit(0, Skill(63, 66)).Reason == "wrong_zone", "the fountain cannot cast");
        while (game.Round < 4 && game.Winner == null)
        {
            if (game.Phase == "deploy")
            {
                int actor = MatchBot.Actor(game);
                Step(game, actor, MatchBot.Fallback(game.View(actor), game.Legal(actor)));
            }
            else Pass(game);
        }
        Check(game.Winner == null, "the game reaches the redeployment round");
        while (game.Phase == "deploy")
        {
            int actor = MatchBot.Actor(game);
            Step(game, actor, MatchBot.Fallback(game.View(actor), game.Legal(actor)));
        }
        if (game.Priority == 1) Pass(game);
        var target = game.Zones["p1:board"].First();
        Use(game, target);
        Check(frost.Slot != null && !frost.Flags.Contains("silenced") && frost.ArmorLeft == 2 && frost.SkillUsed,
            "both skills work again after redeployment");
    }

    private static void CooldownAndRefresh()
    {
        var game = SkillField("STAR", "FROST");
        var star = game.Entities[63];
        Use(game, 64);
        Check(star.SkillCooldown == 3 && star.SkillUsed, "long cooldown begins immediately");
        star.Damage = star.Tags["health"];
        game.Deaths();
        while (game.Round < 3 || game.Phase == "deploy")
        {
            int seat = MatchBot.Actor(game);
            Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            Check(star.SkillCooldown == 4 - game.Round, "cooldown counts down once per round, including the fountain");
        }
        if (game.Priority == 1) Pass(game);
        var view = game.View(0);
        var row = game.Legal(0)["useSkill"]!.AsArray().Single(e => (int?)e!["hero"] == 63)!;
        Check(star.Slot != null && !star.SkillUsed && (int)row["cooldown"]! == 1 &&
            (string?)row["reason"] == "skill_cooldown" && !game.Submit(0, Skill(63, 63)).Ok &&
            GameMatch.Trial(view, skill: 63, choice: 63) == null && JsonNode.DeepEquals(game.View(0), view),
            "cooldown survives death and blocks both real and projected casts after returning");
        var guide = game.Create(0, "PF1_B18", "hand");
        var preview = GameMatch.Predict(game.View(0), guide.Id, choice: 63)!;
        Check(preview.BeforeCombat.Count(e => (string?)e["name"] == "skill_refreshed") == 1 &&
            star.SkillCooldown == 1, "refresh preview never resets the real caster");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = guide.Id });
        Check(game.PendingInput != null && star.SkillCooldown == 1, "refresh waits for its final target");
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(game.Priority == 0 && star.SkillCooldown == 0 && star.ArmorLeft == 2 &&
            events.Count(e => (string?)e!["name"] == "skill_refreshed" && (string?)e["cardId"] == star.CardId &&
                (int?)e["source"] == guide.Id && (int?)e["target"] == star.Id) == 1 &&
            (int)game.View(1)["entities"]!["63"]!["skillCooldown"]! == 0, "quick refresh is public");
        int mana = game.Players[0].Crystals;
        Use(game, 63);
        Check(star.SkillCooldown == 3 && game.Players[0].Crystals == mana - 2, "recasting costs mana again");

        game = SkillField("FALCON");
        Use(game, "left");
        Pass(game);
        Play(game, "B18");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Use(game, "right");
        Check(game.Entities[63].Tags["direction"] == 1 && game.Entities[63].Tags["atk"] == 6,
            "a second order changes direction without stacking it");

        foreach (string flag in new[] { "silenced", "stunned" })
        {
            game = SkillField("DUEL");
            Use(game);
            game.Entities[63].BaseFlags.Add(flag);
            game.Effects.Refresh(game);
            Cast(game, "B18", 63);
            Check(game.Entities[63].SkillCooldown == 0 && game.Submit(0, Skill(63)).Reason == flag,
                $"refresh does not remove {flag}");
        }
    }

    private static void NaturalRecovery()
    {
        foreach (var (hero, cooldown) in new[] { ("SPRING", 1), ("BRIAR", 2), ("STAR", 3) })
        {
            var game = SkillField(hero, "GREEN");
            game.Move(66, "board", 1);
            game.Move(67, "board", 2);
            game.Entities[63].Damage = 1;
            Use(game, hero == "BRIAR" ? null : 63);
            for (int round = 2; round <= 1 + cooldown; ++round)
            {
                while (game.Round < round || game.Phase == "deploy")
                {
                    int seat = MatchBot.Actor(game);
                    Step(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
                }
                if (game.Priority == 1) Pass(game);
                game.Entities[63].Damage = 1;
                var row = game.Legal(0)["useSkill"]!.AsArray().Single(r => (int)r!["hero"]! == 63)!;
                Check((int)row["cooldown"]! == cooldown + 1 - round &&
                    (bool)row["legal"]! == (round == 1 + cooldown), $"{hero} recovers on round {1 + cooldown}");
            }
            Use(game, hero == "BRIAR" ? null : 63);
            Check(game.Entities[63].SkillCooldown == cooldown, $"{hero} cooldown restarts on recast");
        }
    }

    private static void SpellResolution()
    {
        var game = SkillField("SUN", "BLUE");
        var swap = game.Create(0, "PF1_B01", "hand");
        var view = game.View(0);
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = swap.Id });
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(game.Entities[66].Damage == 0 && game.Entities[67].Damage == 0,
            "neither paying nor choosing a first target triggers embers");
        var planned = GameMatch.Predict(view, swap.Id, choice: 64, firstTarget: 63)!;
        var pending = GameMatch.Predict(game.View(0), choice: 64)!;
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 64 });
        Check(game.Entities[66].Damage == 0 && game.Entities[67].Damage == 1 &&
            events.Count(e => (string?)e!["name"] == "skill_triggered" && (int?)e["source"] == 63) == 1 &&
            planned.BeforeCombat.Count(e => (string?)e["name"] == "damaged" && (int?)e["target"] == 67) == 1 &&
            planned.Attacks.SequenceEqual(pending.Attacks), "one trigger after the swap, from the new position");
        Play(game, "B15");
        Check(game.Entities[67].Damage == 1, "a branch is not a completed spell");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = "guard" });
        Check(game.Entities[67].Damage == 2, "a completed branch triggers exactly once");
        game.Effects.Play(game, game.Create(1, "PF1_B02", "graveyard").Id);
        Place(game, "R01", 0, 0);
        Check(game.Entities[67].Damage == 2, "enemy spells and friendly minions never trigger embers");
        game.Entities[63].BaseFlags.Add("silenced");
        game.Effects.Refresh(game);
        Cast(game, "B02");
        Check(game.Entities[67].Damage == 2, "silence disables embers");
        game = SkillField("SUN", "FALCON");
        game.Move(66, "board", 2);
        var weak = Place(game, "G01", 1, 5);
        var wind = game.Create(0, "PF1_R20", "hand");
        var prediction = GameMatch.Predict(game.View(0), wind.Id, choice: weak.Id)!;
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = wind.Id });
        var batch = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = weak.Id });
        Check((int)batch.Single(e => (string?)e!["name"] == "unit_moved")!["toSlot"]! == 4 &&
            prediction.Fallen.Contains(weak.Id) && weak.Slot == null && game.Priority == 0,
            "the wind pulls the survivor into embers, removing it before combat");
    }

    private static void SignatureLesson()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            var frames = Recording.Signature(seat).Frames;
            Check(frames.All(f => !string.IsNullOrEmpty(f.Caption) && (int)f.Legal["player"]! == seat),
                "both seats have captions for every step of the duel lesson");
            var first = frames[5].View["entities"]!["64"]!;
            Check((int)first["damage"]! == 2 && (int)first["tags"]!["atk"]! == 7 &&
                (int)first["skillCooldown"]! == 2 && (int)frames[7].View["entities"]!["2"]!["damage"]! == 11,
                "the first duel clears the lane and grows the champion before combat");
            Check((int)frames[10].View["entities"]!["64"]!["skillCooldown"]! == 1 &&
                frames[12].Events.Any(e => (string?)e!["name"] == "skill_refreshed") &&
                (int)frames[12].View["entities"]!["64"]!["skillCooldown"]! == 0 &&
                (int)frames[13].View["entities"]!["64"]!["armorLeft"]! == 4,
                "the second signature refreshes stance and stacks armor");
            Check((int)frames[16].View["entities"]!["64"]!["tags"]!["atk"]! == 8 &&
                (int)frames[^1].View["entities"]!["64"]!["tags"]!["atk"]! == 7 &&
                (int)frames[^1].View["round"]! == 3, "two duels and one ordinary attack grant three permanent buffs");
        }
    }
}
