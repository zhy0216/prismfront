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
    }

    private static GameMatch SkillField(string lead, string partner = "STAR", int secondSlot = 8)
    {
        string third = new[] { "RED", "GREEN", "STAR" }.First(id => id != lead && id != partner);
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
            game.EventLog.Clear();
            var legal = game.Legal(0);
            var actions = legal["actions"]!.AsArray().Where(row => (string?)row!["t"] == "use_skill" &&
                (int)row["intent"]!["hero"]! == 63).Select(row => row!["intent"]!.AsObject()).ToArray();
            var offer = legal["useSkill"]!.AsArray().Single(r => (int)r!["hero"]! == 63)!;
            int cost = script.GetProperty("active").GetProperty("cost").GetInt32();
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
                game.Priority == (key == "PF1_HERO_RED" ? 0 : 1), $"{key} atomic execution and cost");
            Check((bool)game.View(1)["entities"]!["63"]!["skillUsed"]! &&
                new GameMatch(game.View(0)).Entities[63].SkillUsed, $"{key} visible usage in both projections");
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
        game.EventLog.Clear();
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
        Check(scout.Tags["atk"] == 4 && brute.Tags["atk"] == 4, "only cheap neighbors gain the khan's aura");
        Use(game, scout.Id);
        Check(scout.Tags["atk"] == 6 && game.Priority == 0 && !game.Entities[64].SkillUsed &&
            game.Submit(0, Skill(63, scout.Id)).Reason == "skill_used", "quick charge and per-hero limit");
        game.Move(scout.Id, "board", 1);
        game.Effects.Refresh(game);
        Check(scout.Tags["atk"] == 5, "leaving the khan retains only the paid buff");
        Use(game, scout.Id, 64);
        Check(game.Entities[64].SkillUsed, "another hero can act in the same round");
        game.Effects.Expire(game, "end_of_round");
        Check(scout.Tags["atk"] == 3, "charge expires");

        game = SkillField("FALCON");
        var bird = Place(game, "R18", 0, 0);
        var plain = Place(game, "R01", 0, 1);
        Check(bird.Tags["atk"] == 6 && plain.Tags["atk"] == 3, "aura rewards diagonal allies only");
        Use(game, "right");
        var forecast = GameMatch.Predict(game.View(1))!;
        Check(forecast.Attacks.Any(a => a is { Seat: 0, Slot: 4, Direction: 1, Amount: 6, Open: true }),
            "falcon diagonally attacks once in the reconstructed position");
        game.Effects.Expire(game, "end_of_round");
        Check(game.Entities[63].Tags["direction"] == 0 && game.Entities[63].Tags["atk"] == 5 &&
            bird.Tags["atk"] == 6, "only temporary diagonal aim expires");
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
        Cast(game, "G11", 63, right.Id);
        Check(game.Entities[2].Damage == 2, "siege also fires in duels");

        game = SkillField("BREACH");
        Place(game, "G03", 0, 3);
        Place(game, "G03", 0, 5);
        Check(game.Entities[66].Flags.Contains("feeble"), "the opposing hero is feeble while facing the rhino");
        Use(game, 66);
        var arrows = GameMatch.Predict(game.View(1))!.Attacks.Where(a => a.Seat == 0 && a.Slot is >= 3 and <= 5);
        Check(arrows.Select(a => a.Direction).SequenceEqual([1, 0, -1]) && arrows.Sum(a => a.Overflow) == 7,
            "encirclement focuses three lanes on the feeble target");
        game.Move(63, "board", 2);
        game.Effects.Refresh(game);
        Check(!game.Entities[66].Flags.Contains("feeble") && game.Entities[66].Flags.Contains("taunt"),
            "only the passive follows the rhino");
        game.Effects.Expire(game, "end_of_round");
        Check(!game.Entities[66].Flags.Contains("taunt"), "temporary enemy taunt expires");

        game = SkillField("SUN");
        Check(GameMatch.Predict(game.View(0))!.BaseDamage[1] == 0, "no embers on a healthy defender");
        Use(game, 66);
        Check(game.Entities[66].Damage == 2 && game.Entities[2].Damage == 0 &&
            GameMatch.Predict(game.View(1))!.BaseDamage[1] == 2, "scorch sets up a separate pre-combat burn");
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
        left.Damage = 2;
        game.Entities[64].Damage = 2;
        Use(game);
        Check(left.Tags["atk"] == 5 && game.Entities[64].Tags["atk"] == 4 && right.Tags["atk"] == 4,
            "the sage buffs both neighboring allies, including heroes");
        game.Effects.Event(game, "combat_ended");
        Check(left.Damage == 1 && game.Entities[64].Damage == 1 && right.Tags["atk"] == 5 &&
            game.Entities[63].Tags["atk"] == 4, "sage heals neighbors and spring grows only minions");
        Pass(game);
        Check(game.Submit(0, Skill(64, right.Id)).Reason == "invalid_choice", "cannot waste dew on a healthy ally");
        Use(game, left.Id, 64);
        Check(left.Damage == 0, "healing is capped at maximum health");

        game = SkillField("DUEL");
        var monster = Place(game, "G05", 1, 2);
        Check(game.Submit(0, Skill(63, 66)).Reason == "invalid_choice", "challenge cannot select a hero");
        Use(game, monster.Id);
        Check(monster.Damage == 4 && game.Entities[63].Tags["atk"] == 5 && game.Entities[63].Tags["health"] == 6,
            "a successful duel grows the champion before normal combat");
        var thorns = Place(game, "G06", 1, 3);
        game.Entities[63].Damage = 5;
        Cast(game, "G11", 63, thorns.Id);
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
        Check(lady.Damage == 4 && game.Entities[66].Damage == 4 && !lady.Flags.Contains("taunt") &&
            lady.Tags["armor"] == 1 && game.EventLog.Any(e => (string?)e!["name"] == "damaged" &&
                (int?)e["source"] == 63 && (int)e["target"]! == attacker.Id && (int)e["amount"]! == 1) &&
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
    }

    private static void RefractionAndStars()
    {
        var game = SkillField("BLUE");
        var mage = game.Entities[63];
        var keeper = game.Entities[64];
        Check(game.Submit(0, Skill(63, 63)).Reason == "invalid_choice", "swap excludes the caster");
        Use(game, 64);
        Check(mage.Slot == 8 && keeper.Slot == 4 && mage.ArmorLeft == 1 && keeper.ArmorLeft == 1 &&
            !game.Players[0].Shifted, "skill swap protects both units without spending shift");
        Pass(game);
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = 64, ["slot"] = 3 });
        Check(keeper.ArmorLeft == 2, "normal movement triggers the cloak");
        Pass(game);
        int hand = game.Zones["p0:hand"].Count;
        var events = Use(game, 64, 64);
        var draw = game.ProjectEvents(1, events).Single(e => (string?)e!["name"] == "card_drawn")!;
        Check(keeper.ArmorLeft == 3 && game.Zones["p0:hand"].Count == hand + 1 && draw["cardId"] == null &&
            (int)draw["target"]! < 0 && game.FirstPasser == 1 && game.ConsecutivePasses == 0,
            "star skill preserves draw privacy and initiative but breaks the pass streak");
        game.Effects.Expire(game, "end_of_round");
        Check(keeper.ArmorLeft == 1, "starlight armor lasts after the movement bonuses expire");
        game.Effects.Strikes(game, [new(66, 64, 8)]);
        Check(keeper.Slot == null && game.Zones["p0:hand"].Count == hand + 2,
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

        game = SkillField("MIRROR");
        var enemy = game.Entities[66];
        Place(game, "G15", 1, 5);
        Use(game, 66);
        Check(enemy.Flags.Contains("feeble") && enemy.ArmorLeft == 1 && enemy.Damage == 2, "mirror fracture pierces");
        game.Effects.Event(game, "combat_began");
        Check(enemy.ArmorLeft == 1 && enemy.Damage == 4, "shatter follows the mark before combat and pierces armor");
    }

    private static void FrostAndRevival()
    {
        var game = SkillField("FROST");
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
}
