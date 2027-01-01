using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void HeroSkills()
    {
        HeroSkillOffers();
        SkillRestrictions();
        Khan();
        BreachAndPiercing();
        GrowthAndDuel();
        ThornsAndWolves();
        RefractionAndStars();
        CrystalEconomy();
        SilenceAndPiercing();
        FrostAndRevival();
        CooldownAndRefresh();
        PassiveCooldownAndRefresh();
        NaturalRecovery();
        SpellResolution();
    }

    private static GameMatch SkillField(string lead, string partner = "STAR", int secondSlot = 8, string? third = null)
    {
        third ??= new[] { "RED", "GREEN", "STAR" }.First(id => id != lead && id != partner);
        var deck = GameMatch.BuildDeck("PF1_HERO_" + lead, "PF1_HERO_" + partner, "PF1_HERO_" + third);
        // Leave space for the multi-unit skill combinations on a nine-lane custom board.
        var game = new GameMatch(deck: deck, opponentDeck: GameMatch.BuildDeck(
            "PF1_HERO_GREEN", "PF1_HERO_STAR", "PF1_HERO_BREACH"), settings: MatchSettings.Standard with { Slots = 9 });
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
        // These fixtures exercise casting and recasting after the opening cooldown.
        foreach (var hero in game.Entities.Values.Where(unit => unit.IsHero)) hero.SkillCooldown = 0;
        return game;
    }

    private static JsonObject Skill(int id, JsonNode? choice = null) =>
        new() { ["t"] = "use_skill", ["hero"] = id, ["chosen"] = choice };

    private static JsonArray Use(GameMatch game, JsonNode? choice = null, int hero = 63) =>
        Step(game, 0, Skill(hero, choice));

    private static void HeroSkillOffers()
    {
        var names = new HashSet<string>();
        foreach (var key in GameMatch.HeroColors.Keys)
        {
            var script = GameMatch.Cards.GetProperty(key).GetProperty("script");
            foreach (var type in new[] { "active", "passive" })
            {
                if (!script.TryGetProperty(type, out var skill)) continue;
                Check(names.Add(skill.GetProperty("name").GetString()!) && skill.GetProperty("text").GetString()!.Length > 0,
                    $"{key} distinct named {type} with rules text");
            }

            var game = Recording.SkillBoard(key);
            var legal = game.Legal(0);
            var actions = legal["actions"]!.AsArray().Where(row => (string?)row!["t"] == "use_skill" &&
                (int)row["intent"]!["hero"]! == 63).Select(row => row!["intent"]!.AsObject()).ToArray();
            var offers = legal["useSkill"]!.AsArray().Where(r => (int)r!["hero"]! == 63);
            if (!script.TryGetProperty("active", out var active))
            {
                Check(!offers.Any() && actions.Length == 0 && !game.Submit(0, Skill(63)).Ok,
                    $"{key} has no active skill to offer or cast");
                continue;
            }
            var offer = offers.Single()!;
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
                game.Players[0].Crystals == 5 - cost + events.Where(e => (string?)e!["name"] == "crystal_gained")
                    .Sum(e => (int)e!["amount"]!) && game.PendingInput == null && game.Entities[63].SkillUsed &&
                game.Priority == (quick ? 0 : 1), $"{key} atomic execution and cost");
            Check((bool)game.View(1)["entities"]!["63"]!["skillUsed"]! &&
                (int)game.View(1)["entities"]!["63"]!["skillCooldown"]! == active.GetProperty("cooldown").GetInt32() &&
                new GameMatch(game.View(0)).Entities[63].SkillUsed, $"{key} visible cooldown in both projections");
        }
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
        game.Move(66, "board", 5);
        game.Move(67, "board", 7);
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63));
        Reject(game, "no_target", Skill(64));
        var ally = Place(game, "R02", 0, 3);
        Check(ally.ArmorLeft == 0 && game.Entities[63].ArmorLeft == 1 && game.Entities[64].ArmorLeft == 0,
            "the fighter grants armor only to an adjacent hero");
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63, ally.Id));
        game.Move(67, "board", 8);
        game.EventLog.Clear();
        game.Entities[64].BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        Reject(game, "no_target", Skill(63, 64));
        game.Move(66, "board", 4);
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63, 63));
        Place(game, "G03", 1, 3);
        game.EventLog.Clear();
        Reject(game, "not_hero", Skill(ally.Id));
        Reject(game, "invalid_choice", Skill(63));
        Reject(game, "invalid_choice", Skill(63, "63"));
        Reject(game, "invalid_choice", Skill(63, 63));
        Reject(game, "invalid_choice", Skill(63, 66));
        Reject(game, "invalid_choice", Skill(63, 64));
        game.Players[0].Crystals = 0;
        Reject(game, "not_enough_crystals", Skill(63, ally.Id));
        game.Players[0].Crystals = 5;
        Play(game, "R07");
        Reject(game, "awaiting_input", Skill(63, ally.Id));

        game = SkillField("FROST", "BRIAR");
        Reject(game, "invalid_choice", Skill(63, "up"));
        Reject(game, "invalid_choice", Skill(63, 1));
        Reject(game, "no_target", Skill(64));
        Place(game, "G06", 0, 1);
        game.EventLog.Clear();
        Reject(game, "invalid_choice", Skill(64, 63));
        game = SkillField("MOON");
        for (int slot = 0; slot < 9; ++slot)
            if (game.Slots[0][slot] == null) Place(game, "G05", 0, slot);
        game.EventLog.Clear();
        Reject(game, "no_target", Skill(63));
    }

    private static void Khan()
    {
        var squad = SkillField("RED", "DUEL");
        var soldier = Place(squad, "G03", 0, 3);
        var defender = Place(squad, "G04", 1, 3);
        var choices = squad.Legal(0)["useSkill"]!.AsArray().Single(s => (int?)s!["hero"] == 63)!["options"]!;
        Check(choices.AsArray().Select(id => (int)id!).SequenceEqual([soldier.Id, 64]),
            "the khan can order other blocked allies of either kind but never himself");
        var preview = GameMatch.Predict(squad.View(0), skill: 63, choice: soldier.Id)!;
        Check(preview.BeforeCombat.Any(e => (string?)e["name"] == "struck" &&
            (int?)e["source"] == soldier.Id && (int?)e["target"] == defender.Id), "preview the chosen minion's strike");
        Use(squad, soldier.Id);
        Check(defender.Damage == soldier.BaseStats.Attack && soldier.Damage == 0 &&
            soldier.Attack == soldier.BaseStats.Attack + 1 && squad.Entities[63].Attack == 5,
            "the minion attacks without a reply and earns the duelist's growth, not the khan's");

        var game = SkillField("RED");
        var khan = game.Entities[63];
        var scout = Place(game, "R01", 0, 3);
        Check(khan.Attack == 7 && scout.Attack == 1, "the scout empowers the hero");
        Cast(game, "R17", khan.Id);
        Use(game, 64);
        Check(game.Entities[67].Damage == game.Entities[64].Attack && game.Entities[64].Damage == 0 &&
            game.Priority == 1 && game.Players[0].Crystals == 2 && khan.SkillCooldown == 3,
            "another hero strikes without a return hit, spending three mana and passing priority");
        game.Effects.ResolveStrikes([new(khan.Id, 66, khan.Attack)]);
        Check(khan.Attack == 10 && khan.MaxHealth == khan.BaseStats.Health + 2, "the surviving attacker grows");
        Pass(game);
        Check(game.Submit(0, Skill(63, 64)).Reason == "skill_used" && !game.Entities[64].SkillUsed,
            "only the khan has spent his skill this round");
        Use(game, hero: 64);
        Check(game.Entities[64].SkillUsed, "another hero can act in the same round");
        game.Effects.Expire("end_of_round");
        Check(khan.Attack == 8, "scout expires, drum and growth remain");
        game.Effects.ResolveStrikes([new(63, 2, 8)]);
        Check(khan.Attack == 8, "an open lane never triggers growth");
    }

    private static void BreachAndPiercing()
    {
        var game = SkillField("BREACH");
        var left = Place(game, "G03", 0, 3);
        var right = Place(game, "G03", 0, 5);
        Check(game.Entities[66].IsFeeble, "the opposing hero is feeble while facing the rhino");
        Use(game, 66);
        Check(game.Entities[66].HasTaunt && game.Entities[66].Damage == 0, "encirclement grants taunt without damage");
        var arrows = GameMatch.Predict(game.View(1))!.Attacks.Where(a => a.Seat == 0 && a.Slot is >= 3 and <= 5);
        int attack = left.Attack + game.Entities[63].Attack + right.Attack;
        Check(arrows.Select(a => a.Direction).SequenceEqual([1, 0, -1]) &&
            arrows.Sum(a => a.Overflow) == attack - game.Entities[66].MaxHealth,
            "encirclement focuses three lanes on the feeble target");
        game.Move(63, "board", 2);
        game.Effects.RefreshStats();
        Check(!game.Entities[66].IsFeeble && game.Entities[66].HasTaunt,
            "only the passive follows the rhino");
        game.Effects.Expire("end_of_combat");
        Check(!game.Entities[66].HasTaunt, "temporary enemy taunt expires");

        game = SkillField("ECLIPSE", "TEMPEST");
        var guard = Place(game, "G51", 1, 1);
        game.EventLog.Clear();
        Check(game.Submit(0, Skill(63, 2)).Reason == "invalid_choice", "piercing ray cannot target a base");
        Use(game, guard.Id);
        Check(guard.Damage == 1 && guard.ArmorLeft == 1 && game.Entities[64].PassiveUses == 1,
            "the active pierces armor and does not count as a spell");
    }

    private static void GrowthAndDuel()
    {
        var game = SkillField("GREEN", "SPRING", 5);
        var left = Place(game, "G03", 0, 3);
        var right = Place(game, "G03", 0, 6);
        left.Damage = 3;
        game.Entities[64].Damage = 2;
        Check(game.Submit(0, Skill(63, left.Id)).Reason == "no_target", "recruitment needs an opposing minion");
        var enemy = Place(game, "G03", 1, 1);
        game.Effects.TriggerEvent("combat_ended");
        Check(left.Damage == 1 && game.Entities[64].Damage == 2, "the keeper heals only adjacent minions");
        Check(new[] { left, right }.All(m => m.Attack == m.BaseStats.Attack + 1 && m.MaxHealth == m.BaseStats.Health + 1),
            "spring grows friendly minions both near and far");
        Check(new[] { enemy, game.Entities[63], game.Entities[64] }.All(u =>
            u.Attack == u.BaseStats.Attack && u.MaxHealth == u.BaseStats.Health),
            "spring excludes enemy minions and friendly heroes");
        Check(game.Submit(0, Skill(64, right.Id)).Reason == "invalid_choice", "cannot waste dew on a healthy ally");
        Use(game, left.Id, 64);
        Check(left.Damage == 0 && game.Entities[game.Slots[0][0]!.Value].CardId == "PF1_BUD",
            "dew heals up to maximum and seedlings immediately fill a slot");
        game.Effects.Expire("end_of_round");
        game.ResolveRound();
        Check(left.Attack == left.BaseStats.Attack + 2 && left.MaxHealth == left.BaseStats.Health + 2,
            "spring's permanent growth stacks after the next combat");

        game = SkillField("SPRING");
        for (int i = 0; i < 9; ++i)
            if (game.Slots[0][i] == null) Place(game, "G03", 0, i);
        game.Entities[63].Damage = 4;
        game.EventLog.Clear();
        Check(!Use(game, 63).Any(e => (string?)e!["name"] == "unit_summoned") && game.Entities[63].Damage == 1,
            "dew heals without displacing a unit on a full board");

        game = SkillField("DUEL");
        var pupil = Place(game, "G03", 0, 2);
        var monster = Place(game, "G03", 1, 2);
        Use(game, pupil.Id);
        Check(game.Priority == 0 && pupil.Attack == pupil.BaseStats.Attack + 2 && pupil.ArmorLeft == 0,
            "quick stance grants only attack before a duel");
        Cast(game, "G11", pupil.Id, monster.Id);
        Check(monster.Slot == 2 && monster.CurrentHealth == 2 && monster.Damage == pupil.BaseStats.Attack + 2 &&
            pupil.Damage == monster.BaseStats.Attack &&
            pupil.Attack == pupil.BaseStats.Attack + 3 && pupil.MaxHealth == pupil.BaseStats.Health + 1 &&
            game.Entities[63].Attack == game.Entities[63].BaseStats.Attack,
            "the seven-health behemoth survives the duel and only the pupil earns growth");
        game.Effects.Expire("end_of_round");
        Check(pupil.Attack == pupil.BaseStats.Attack + 1 && pupil.Armor == 0, "stance ends and growth remains");

        game = SkillField("DUEL");
        pupil = Place(game, "G03", 0, 3);
        var thorns = Place(game, "G06", 1, 3);
        pupil.Damage = pupil.MaxHealth - 4;
        // A paid duel gives the opponent priority, so their thorns resolve first.
        Play(game, "G11");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = pupil.Id });
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = thorns.Id });
        Check(pupil.Slot == null && pupil.Enchantments.Count == 0,
            "lethal retaliation before growth cannot buff a fallen minion");
    }

    private static void ThornsAndWolves()
    {
        var game = SkillField("BRIAR");
        var attacker = Place(game, "G04", 1, 3);
        var guard = Place(game, "G06", 0, 3);
        Use(game, guard.Id);
        var lady = game.Entities[63];
        Check(guard.ArmorLeft == 3 && guard.HasTaunt && !lady.HasTaunt,
            "a guarding minion draws fire away from the hero");
        var lines = GameMatch.Predict(game.View(1))!.Attacks;
        Check(lines.Any(a => a is { Seat: 1, Slot: 4, Direction: -1 }), "taunt redirects the sage");
        game.ResolveRound();
        Check(lady.Damage == 0 && guard.Slot == null && game.EventLog.Any(e => (string?)e!["name"] == "damaged" &&
                (int?)e["source"] == guard.Id && (int)e["target"]! == attacker.Id && (int)e["amount"]! == 2),
            "the guard retaliates even when the second attacker kills it");
        game = SkillField("BRIAR");
        lady = game.Entities[63];
        game.Effects.ResolveStrikes([new(66, lady.Id, 3)]);
        Check(lady.Damage == 2 && game.Entities[66].Damage == 2, "the lady retains her own thorns");

        game = SkillField("MOON");
        var forecast = GameMatch.Predict(game.View(0), skill: 63)!;
        var spawn = Use(game).Single(e => (string?)e!["name"] == "unit_summoned")!;
        var pup = game.Entities[(int)spawn["target"]!];
        Check((int)spawn["source"]! == 63 && forecast.Summons.Single().Key == pup.Id &&
            forecast.Summons[pup.Id] is { Slot: 0, Attack: 2, Armor: 1 } && pup.Slot == 0 &&
            pup.IsFeeble && pup.ArmorLeft == 1, "the summoned wolf immediately has moon armor");
        Cast(game, "G17");
        var wolves = game.Entities.Values.Where(e => e.CardId == "PF1_WOLF").ToList();
        Check(wolves.Count == 3 && wolves.All(e => e.ArmorLeft == 1), "the aura also applies to wolves from cards");
        game.Move(63, "fountain");
        game.Effects.RefreshStats();
        Check(wolves.All(e => e.ArmorLeft == 0), "moon armor ends when its source leaves");

        game = SkillField("MOON");
        Cast(game, "G17");
        Use(game);
        Check(game.Zones["p0:board"].Select(id => game.Entities[id]).Where(e => e.CardId == "PF1_WOLF")
            .Select(e => e.Attack).SequenceEqual([4, 4, 2]), "howl empowers only wolves already present");
        game = SkillField("MOON");
        var wolf = Place(game, "WOLF", 0, 0);
        for (int i = 1; i < 9; i++) if (game.Slots[0][i] == null) Place(game, "G03", 0, i);
        game.EventLog.Clear();
        Check(!Use(game).Any(e => (string?)e!["name"] == "unit_summoned") && wolf.Attack == 4,
            "howl can rally an existing pack on a full board");
    }

    private static void RefractionAndStars()
    {
        var game = SkillField("BLUE");
        var mage = game.Entities[63];
        var keeper = game.Entities[64];
        bool EchoAt(int slot) => game.Slots[0][slot] is int id && game.Entities[id].CardId == "PF1_ECHO";
        Check(game.Submit(0, Skill(63, new JsonObject { ["slot"] = 8 })).Reason == "invalid_choice",
            "cannot blink onto an ally");
        game.Move(66, "board", 5);
        Use(game, new JsonObject { ["slot"] = 5 });
        Check(mage.Slot == 5 && game.Entities[66].Damage == 2 && EchoAt(4) &&
            game.Players[0].TowerUses == 0, "blink damages the new opponent and leaves an afterimage without spending shift");
        Pass(game);
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = 63, ["slot"] = 3 });
        Check(mage.Slot == 3 && mage.PassiveCooldown == 0 && EchoAt(4) && EchoAt(5),
            "moving again in the same round leaves a second afterimage");
        Pass(game);
        int hand = game.Zones["p0:hand"].Count;
        var events = Use(game, hero: 64);
        var draws = game.ProjectEvents(1, events).Where(e => (string?)e!["name"] == "card_drawn").ToList();
        Check(game.Players[0].Crystals == 4 && game.Zones["p0:hand"].Count == hand + 1 && draws.Count == 1 &&
            draws.All(draw => draw!["cardId"] == null && (int)draw["target"]! < 0) &&
            game.FirstPasser == 1 && game.Priority == 0 && game.ConsecutivePasses == 0,
            "the quick star skill hides the draw, retains priority and breaks the pass streak");
        game.Effects.ResolveStrikes([new(66, 64, 8)]);
        Check(keeper.Slot == null && game.Zones["p0:hand"].Count == hand + 2,
            "even a lethal strike triggers the archivist's passive draw");
    }

    private static void CrystalEconomy()
    {
        foreach (int before in new[] { 1, 4, 5 })
        {
            var game = SkillField("STAR", "BLUE");
            var player = game.Players[0];
            var tide = game.Create(0, "PF1_B10", "hand");
            var play = new JsonObject { ["t"] = "play_card", ["card"] = tide.Id };
            player.Crystals = 0;
            Check(game.Submit(0, play).Reason == "not_enough_crystals" &&
                game.Submit(0, Skill(63)).Reason == "not_enough_crystals" &&
                GameMatch.Predict(game.View(0), tide.Id) == null, "a refill still needs its upfront cost");

            player.Crystals = before;
            int gained = Math.Min(2, 5 - before + 1);
            var view = game.View(0);
            var preview = GameMatch.Predict(view, tide.Id)!;
            var expected = preview.BeforeCombat.Single(e => (string?)e["name"] == "crystal_gained");
            Check((int)expected["amount"]! == gained && preview.Resources[0] == new ResourcePreview(0, gained, before - 1 + gained)
                && JsonNode.DeepEquals(view, game.View(0)),
                "hover accounts for both the payment and the current cap");
            var events = Step(game, 0, play);
            var actual = events.Single(e => (string?)e!["name"] == "crystal_gained")!;
            Check(JsonNode.DeepEquals(expected, actual) && (int)actual["source"]! == tide.Id &&
                (int)actual["player"]! == player.BaseId && player.Crystals == before - 1 + gained &&
                player.CrystalCap == 5 && game.Players[1].Crystals == 5 && game.Priority == 0,
                "quick tide restores up to two crystals for its owner and retains priority");
            Check((int)game.View(1)["players"]![0]!["crystals"]! == player.Crystals,
                "remaining crystals are public");
        }

        var field = SkillField("STAR", "BLUE");
        int hand = field.Zones["p0:hand"].Count;
        Check(GameMatch.Predict(field.View(0), skill: 63)!.Resources[0] == new ResourcePreview(1, 1, 5),
            "a skill at full crystals previews a draw and just the cost refunded");
        var draw = Play(field, "B02");
        Check(field.Players[0].Crystals == 4 && field.Priority == 1 && field.Zones["p0:hand"].Count == hand + 2 &&
            draw.Count(e => (string?)e!["name"] == "card_drawn") == 2, "ordinary draw and refill passes priority");
        Pass(field);
        var pull = Play(field, "B08");
        Check(field.Players[0].Crystals == 2 && !pull.Any(e => (string?)e!["name"] == "crystal_gained"),
            "the targeted spell pays immediately and waits to refund");
        Check(GameMatch.Predict(field.View(0), choice: 66)!.Resources[0] == new ResourcePreview(1, 1, 3),
            "previewing the pull target does not charge twice");
        var response = Step(field, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Check(field.Players[0].Crystals == 3 && field.Entities[66].Slot == 3 &&
            field.Zones["p0:hand"].Count == hand + 3 && response.Count(e => (string?)e!["name"] == "crystal_gained") == 1,
            "the final choice moves, draws and refunds exactly once");
    }

    private static void SilenceAndPiercing()
    {
        var game = SkillField("VOID");
        var guardian = game.Entities[66];
        var armor = Place(game, "G15", 1, 3);
        Check(guardian.ArmorLeft == 1, "enemy enchantment fixture");
        Use(game, 66);
        Check(guardian.IsSilenced && guardian.ArmorLeft == 0 &&
            game.Submit(1, Skill(66)).Reason == "silenced", "silence disables active and clears enchantments");
        armor.Damage = 2;
        game.Effects.TriggerEvent("pre_round");
        game.Effects.TriggerEvent("combat_began");
        game.Effects.TriggerEvent("combat_ended");
        Check(guardian.Damage == 0 && armor.Damage == 2,
            "the arbiter has no passive damage and the silenced guardian cannot heal");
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
        var row = new[] { Place(game, "G05", 1, 3), game.Entities[66], Place(game, "G05", 1, 5) };
        Play(game, "B13");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Check(game.Priority == 0 && row.All(unit => unit.IsFeeble) &&
            !game.Entities[67].IsFeeble, "prism marks exactly three lanes and retains priority");
        game.Effects.TriggerEvent("combat_began");
        Check(game.Entities[66].Damage == 1, "mirror no longer deals passive damage to a feeble opponent");
        game.Effects.Expire("end_of_round");
        Check(row.All(unit => !unit.IsFeeble), "all three prism marks expire together");
    }

    private static void FrostAndRevival()
    {
        var game = SkillField("FROST");
        Play(game, "B25");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Use(game, 66);
        Check(game.Entities[66].IsStunned && game.Entities[66].Damage == 4 &&
            game.Entities[63].PassiveCooldown == 1 && game.Players[0].Crystals == 3,
            "quick frost pays for itself and sets up four damage");
        game = SkillField("FROST");
        var frost = game.Entities[63];
        var foe = game.Entities[66];
        Use(game, 66);
        Check(foe.IsStunned && frost.PassiveCooldown == 0 && game.Submit(1, Skill(66)).Reason == "stunned",
            "stun locks actives without consuming the spell trigger");
        Place(game, "G03", 1, 3);
        Cast(game, "B24", 66);
        Check(frost.PassiveCooldown == 1 && game.Players[0].Crystals == 5, "one refund for an area spell");
        Pass(game);
        Pass(game);
        Check(!foe.IsStunned && frost.PassiveCooldown == 0 && !frost.SkillUsed, "new round resets the refund and stun");
        for (int i = 0; i < 2; ++i) Step(game, i, MatchBot.Fallback(game.View(i), game.Legal(i)));
        Check(game.Priority == 1, "passer now has priority");
        var silence = game.Create(1, "PF1_B03", "graveyard");
        game.Effects.Play(silence.Id);
        game.Effects.Respond(63);
        Pass(game);
        Check(game.Submit(0, Skill(63, 66)).Reason == "silenced", "silence blocks the cast this round");
        frost.Damage = frost.MaxHealth;
        game.ResolveDeaths();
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
        Cast(game, "B02");
        Check(frost.Slot != null && !frost.IsSilenced && frost.PassiveCooldown == 1 && frost.SkillUsed,
            "both skills work again after redeployment");
    }

    private static void CooldownAndRefresh()
    {
        var game = SkillField("STAR", "FROST");
        var star = game.Entities[63];
        Use(game);
        Check(star.SkillCooldown == 3 && star.SkillUsed, "long cooldown begins immediately");
        star.Damage = star.MaxHealth;
        game.ResolveDeaths();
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
            (string?)row["reason"] == "skill_cooldown" && !game.Submit(0, Skill(63)).Ok &&
            GameMatch.Trial(view, skill: 63) == null && JsonNode.DeepEquals(game.View(0), view),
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
        Use(game);
        Check(star.SkillCooldown == 3 && game.Players[0].Crystals == Math.Min(mana + 2, game.Players[0].CrystalCap),
            "a refreshed star pays before refilling");

        foreach (string flag in new[] { "silenced", "stunned" })
        {
            game = SkillField("DUEL");
            Use(game, Place(game, "G03", 0, 3).Id);
            game.Entities[63].BaseFlags.Add(UnitFlags.Parse(flag));
            game.Effects.RefreshStats();
            Cast(game, "B18", 63);
            Check(game.Entities[63].SkillCooldown == 0 && game.Submit(0, Skill(63)).Reason == flag,
                $"refresh does not remove {flag}");
        }
    }

    private static void PassiveCooldownAndRefresh()
    {
        static GameMatch FrostOnCooldown()
        {
            var game = SkillField("FROST", "CLOCK");
            Play(game, "B25");
            Answer(game, 66);
            Use(game, 66);
            Pass(game);
            return game;
        }

        var game = FrostOnCooldown();
        var frost = game.Entities[63];
        var guide = game.Create(0, "PF1_B18", "hand");
        var preview = GameMatch.Predict(game.View(0), guide.Id, choice: frost.Id)!;
        Check(preview.Resources[0] == new ResourcePreview(1, 2, 3) &&
            frost.SkillUsed && frost.SkillCooldown == 2 && frost.PassiveCooldown == 1,
            "guidance previews a second refund without changing either cooldown");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = guide.Id });
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = frost.Id });
        var refreshed = events.OfType<JsonObject>().Where(e => (string?)e["name"] == "skill_refreshed").ToArray();
        Check(refreshed.Length == 2 && refreshed.All(e => (int)e["source"]! == guide.Id && (int)e["target"]! == frost.Id) &&
            refreshed.Any(e => (bool?)e["passive"] != true && (int)e["amount"]! == 2) &&
            refreshed.Any(e => (bool?)e["passive"] == true && (int)e["amount"]! == 1),
            "each skill reports the rounds actually saved");
        Check(!frost.SkillUsed && frost.SkillCooldown == 0 && frost.PassiveCooldown == 1 &&
            game.Players[0].Crystals == 3 && events.Count(e => (string?)e!["name"] == "skill_triggered") == 1,
            "the refresh spell itself triggers the refund once and restarts its cooldown");

        game = FrostOnCooldown();
        frost = game.Entities[63];
        events = Use(game, frost.Id, hero: 64);
        Check(frost.SkillUsed && frost.SkillCooldown == 1 && frost.PassiveCooldown == 0 &&
            events.Any(e => (string?)e!["name"] == "skill_cooled" && (bool?)e["passive"] != true) &&
            events.Any(e => (string?)e!["name"] == "skill_refreshed" && (bool?)e["passive"] == true),
            "a one-round reduction can refresh the passive while the active remains spent");
        Pass(game);
        Play(game, "B25");
        Answer(game, 67);
        Check(frost.PassiveCooldown == 1 && game.Players[0].Crystals == 2,
            "the refreshed passive refunds the next spell in the same round");
    }

    private static void NaturalRecovery()
    {
        foreach (var (hero, cooldown) in new[] { ("SPRING", 1), ("BULL", 2), ("STAR", 3) })
        {
            var game = SkillField(hero, "GREEN");
            game.Move(66, "board", 1);
            game.Move(67, "board", 2);
            game.Entities[63].Damage = 1;
            Use(game, hero == "SPRING" ? 63 : null);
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
            Use(game, hero == "SPRING" ? 63 : null);
            Check(game.Entities[63].SkillCooldown == cooldown, $"{hero} cooldown restarts on recast");
        }
    }

    private static void SpellResolution()
    {
        var game = SkillField("TEMPEST", "BLUE");
        var swap = game.Create(0, "PF1_B01", "hand");
        var view = game.View(0);
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = swap.Id });
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(game.Entities[63].PassiveUses == 1 && game.Entities[66].Damage == 0,
            "neither payment nor the first target charges the storm");
        var planned = GameMatch.Predict(view, swap.Id, choice: 64, firstTarget: 63)!;
        var pending = GameMatch.Predict(game.View(0), choice: 64)!;
        var events = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = 64 });
        Check(game.Entities[63].PassiveUses == 2 && game.Entities[63].Slot == 8 && game.Entities[67].Damage == 1 &&
            events.Count(e => (string?)e!["name"] == "skill_triggered" && (int?)e["source"] == 63) == 1 &&
            planned.BeforeCombat.Count(e => (string?)e["name"] == "damaged" && (int?)e["target"] == 67 && (int?)e["source"] == 63) == 1 &&
            planned.Attacks.SequenceEqual(pending.Attacks), "one trigger after the swap, from the new position");
        game = SkillField("TEMPEST", "MIRROR");
        Play(game, "B53");
        Check(game.Entities[63].PassiveUses == 1, "a branch is not a completed spell");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = "time" });
        Check(game.Entities[63].PassiveUses == 2, "a completed branch triggers exactly once");
        game = SkillField("TEMPEST");
        game.Effects.Play(game.Create(1, "PF1_B02", "graveyard").Id);
        Place(game, "R01", 0, 0);
        Check(game.Entities[63].PassiveUses == 1, "enemy spells and friendly minions never trigger lightning");
        game.Entities[63].BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        Cast(game, "B02");
        Check(game.Entities[63].PassiveUses == 1, "silence disables lightning");
    }
}
