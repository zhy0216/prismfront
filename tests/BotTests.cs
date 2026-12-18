using System.Text.Json.Nodes;

namespace Prismfront;

internal static class BotTests
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException($"Bot: {label}");
    }

    private static JsonObject Choose(GameMatch game, int seed = 1) =>
        new MatchBot(seed: seed).Choose(game.View(0), game.Legal(0));

    private static GameMatch Start(string towerSkill, params string[] cards)
    {
        var game = new GameMatch(towerSkill: towerSkill);
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        foreach (var card in cards) game.Create(0, "PF1_" + card, "hand");
        return game;
    }

    private static GameMatch Position(params string[] cards) => PositionWithTower("shift", cards);

    private static GameMatch PositionWithTower(string skill, params string[] cards)
    {
        var game = Start(skill, cards);
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy fixture");
        // Both sides begin with red at 0 and green at 1.
        return game;
    }

    public static void Run()
    {
        var game = Start("shift", "B02", "B07", "G01");
        var plan = Choose(game);
        Check(JsonNode.DeepEquals(plan, Choose(game)), "seeded deployment");
        Check(plan["picks"]!.AsArray().Select(p => (int)p!["hero"]!).SequenceEqual([63, 64]),
            "bot follows deployment order even with blue cards in hand");
        Check(Enumerable.Range(1, 6).Any(seed => !JsonNode.DeepEquals(plan, Choose(game, seed))),
            "different seeds vary deployment");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_FALCON", "PF1_HERO_STAR"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        foreach (string code in new[] { "R01", "R03", "R04", "R18", "B17" })
            game.Create(0, "PF1_" + code, "hand");
        Check(Choose(game)["picks"]!.AsArray().Select(p => (int)p!["hero"]!).SequenceEqual([63, 64]),
            "both red heroes deploy before the star hero");
        var partial = MatchBot.CompleteDeployment(game.View(0), game.Legal(0), new Dictionary<int, int> { [5] = 64 });
        Check(partial.Count == 2 && partial.Any(p => (int)p!["hero"]! == 64 && (int)p["slot"]! == 5) &&
            partial.Any(p => (int)p!["hero"]! == 63 && (int)p["slot"]! != 5), "fill around a retained second hero");

        game = Position("R22", "G04");
        int enemyBase = game.Players[1].BaseId;
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].MaxHealth - 1;
        var cast = Choose(game);
        Check((string?)cast["t"] == "play_card" && game.Submit(0, cast).Ok && game.PendingInput != null,
            "prefer immediate lethal");
        Check(game.Submit(0, Choose(game)).Ok && game.Winner is 0, "target a friendly hero for lethal siege");

        game = Position();
        int guard = game.Slots[0][1]!.Value;
        game.Move(game.Slots[1][1]!.Value, "board", 8);
        var home = game.Entities[game.Players[0].BaseId];
        home.Damage = home.MaxHealth - 2;
        var move = Choose(game);
        Check((string?)move["t"] == "shift" && (int)move["unit"]! == guard && (int)move["slot"]! == 8
            && game.Submit(0, move).Ok, "shift across the row to block lethal without hand cards");

        game = PositionWithTower("purify");
        game.Move(66, "board", 8);
        game.Entities[63].BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        game.Players[0].Crystals = 1;
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].MaxHealth - game.Entities[63].Attack;
        var cleanse = Choose(game);
        Check((string?)cleanse["skill"] == "purify" && (int?)cleanse["unit"] == 63 &&
            game.Submit(0, cleanse).Ok && !game.Entities[63].IsStunned, "purify for an unblocked lethal attack");

        game = PositionWithTower("recall");
        foreach (int id in game.Zones["p0:board"]) game.Entities[id].Damage = game.Entities[id].MaxHealth;
        game.ResolveDeaths();
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].MaxHealth - 1;
        var recall = Choose(game);
        Check((string?)recall["skill"] == "recall" && (int?)recall["slot"] >= 2 &&
            game.Submit(0, recall).Ok && game.Players[0].Crystals == 0, "recall a fallen hero into an open lane for lethal");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_TIGER", "PF1_HERO_CLOCK", "PF1_HERO_FROST"),
            towerSkill: "initiative");
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy initiative fixture");
        game.Entities[63].SkillCooldown = 1;
        game.Move(game.Create(1, "PF1_WOLF", "hand").Id, "board", 3);
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].MaxHealth - 2;
        game.Effects.RefreshStats();
        var initiative = Choose(game);
        Check((string?)initiative["skill"] == "initiative" && game.Submit(0, initiative).Ok && game.Priority == 0,
            "buy one quick action for a guaranteed follow-up");
        var refresh = Choose(game);
        Check((int?)refresh["hero"] == 64 && game.Submit(0, refresh).Ok && game.Priority == 0 &&
            game.Submit(0, Choose(game)).Ok && game.Winner is 0, "refresh the tiger for lethal overflow in a duel");

        game = Position();
        var pupil = game.Create(0, "PF1_BUD", "hand");
        game.Move(pupil.Id, "board", 2);
        foreach (int id in game.Zones["p1:board"].ToArray()) game.Move(id, "graveyard");
        var recruit = game.Create(1, "PF1_G02", "hand");
        game.Move(recruit.Id, "board", 2);
        var growth = Choose(game);
        Check((string?)growth["t"] == "use_skill" && (int)growth["hero"]! == 64,
            "give up a sapling to recruit its opposing minion");
        Check(game.Submit(0, growth).Ok && recruit.Owner == 0 && game.Submit(1, new() { ["t"] = "pass" }).Ok,
            "opponent passes after a recruitment");
        Check((string?)Choose(game)["t"] == "pass", "end a winning round after gaining the open lane");

        game = PositionWithTower("draw");
        foreach (int id in game.Zones["p0:board"].ToArray()) game.Move(id, "graveyard");
        var draw = Choose(game);
        Check((string?)draw["skill"] == "draw" && game.Submit(0, draw).Ok && game.Zones["p0:hand"].Count == 1,
            "draw for options when nothing in hand or on board can help");

        game = Position("R11");
        int attacker = game.Slots[0][0]!.Value;
        int enemy = game.Slots[1][0]!.Value;
        game.Move(67, "fountain");
        game.Entities[enemy].BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        var duel = game.Zones["p0:hand"].Single();
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = duel, ["slot"] = 0 }).Ok, "duel");
        Check((int)Choose(game)["chosen"]! == attacker && game.Submit(0, Choose(game)).Ok, "duel attacker");
        Check((int)Choose(game)["chosen"]! == enemy && game.Submit(0, Choose(game)).Ok
            && game.Entities[enemy].Slot == null && game.Entities[attacker].Damage == 0,
            "duel removes a stunned threat without taking a return hit");

        game = Position("B33");
        game.Move(65, "board", 4);
        foreach (int id in game.Zones["p1:board"].ToArray()) game.Move(id, "graveyard");
        var tortoise = game.Create(1, "PF1_G13", "hand");
        game.Move(tortoise.Id, "board", 6);
        tortoise.Damage = 4;
        Check(game.Submit(0, Choose(game)).Ok && game.PendingInput != null &&
            game.Submit(0, Choose(game)).Ok && tortoise.Slot == null && tortoise.ArmorLeft == 3,
            "piercing can remove an armored unit");

        game = Position("G17");
        game.Move(66, "board", 5);
        Check(game.Submit(0, Choose(game)).Ok && game.Zones["p0:board"].Count(id =>
            game.Entities[id].CardId == "PF1_WOLF") == 2, "summon into open lanes");

        game = Position("B10", "B20", "R11");
        game.Move(63, "fountain");
        game.Move(64, "fountain");
        var archivist = game.Create(0, "PF1_HERO_STAR", "fountain");
        game.Move(archivist.Id, "board", 4);
        game.Players[0].Crystals = 4;
        var view = game.View(0);
        var tide = game.Zones["p0:hand"][0];
        var trial = GameMatch.Trial(view, skill: archivist.Id)!;
        Check(!trial.UnlocksAction(view, 0), "a refill cannot supply a missing color or a silenced target");
        game.Create(0, "PF1_B05", "hand");
        view = game.View(0);
        Check(!GameMatch.Trial(view, tide)!.UnlocksAction(view, 0), "tide hands priority to the opponent");
        trial = GameMatch.Trial(view, skill: archivist.Id)!;
        Check(trial.UnlocksAction(view, 0) && trial.UnlocksAction(view, 0) && JsonNode.DeepEquals(view, game.View(0)),
            "rechecking affordable actions only reads the known hand");
        var refill = Choose(game);
        Check((string?)refill["t"] == "use_skill" && (int)refill["hero"]! == archivist.Id &&
            game.Submit(0, refill).Ok && game.Players[0].Crystals == 5 && game.Priority == 0 &&
            (string?)Choose(game)["t"] == "play_card", "refill for a newly affordable removal spell");

        game = Position("B15");
        foreach (int id in game.Zones["p1:board"]) game.Entities[id].Damage = game.Entities[id].MaxHealth - 2;
        game.Entities[63].SkillCooldown = 1;
        game.Move(65, "board", 4);
        Check(game.Submit(0, Choose(game)).Ok && (string?)game.PendingInput?["kind"] == "choose_one" &&
            (string?)Choose(game)["chosen"] == "wave", "clear two wounded opponents");
        var branches = Enumerable.Range(1, 12).Select(seed =>
            (string)new MatchBot("random", seed).Choose(game.View(0), game.Legal(0))["chosen"]!).ToHashSet();
        Check(branches.SetEquals(["draw", "wave"]), "random games exercise both spell branches");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_STAR", "PF1_HERO_TIGER", "PF1_HERO_GREEN"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        game.Create(0, "PF1_B18", "hand");
        for (int seat = 0; seat < 2; seat++)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy refresh lineup");
        var tiger = game.Entities[64];
        tiger.SkillCooldown = 1;
        var nexus = game.Entities[game.Players[1].BaseId];
        game.Move(game.Create(1, "PF1_WOLF", "hand").Id, "board", 3);
        nexus.Damage = nexus.MaxHealth - 2;
        game.Players[0].Crystals = 4;
        Check(game.Submit(0, Choose(game)).Ok && game.PendingInput != null &&
            (int)Choose(game)["chosen"]! == tiger.Id && game.Submit(0, Choose(game)).Ok &&
            tiger.SkillCooldown == 0 && game.Priority == 0 && game.Players[0].Crystals == 2,
            "refresh the tiger for a guaranteed follow-up instead of just armoring the front line");
        Check(game.Submit(0, Choose(game)).Ok && game.Winner is 0 && tiger.SkillUsed, "recast for lethal");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_STAR", "PF1_HERO_TIGER", "PF1_HERO_GREEN"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        game.Create(0, "PF1_B29", "hand");
        for (int seat = 0; seat < 2; seat++)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy convergence lineup");
        game.Entities[63].SkillCooldown = game.Entities[64].SkillCooldown = 1;
        nexus = game.Entities[game.Players[1].BaseId];
        game.Move(game.Create(1, "PF1_WOLF", "hand").Id, "board", 3);
        nexus.Damage = nexus.MaxHealth - 2;
        var convergence = Choose(game);
        Check((string?)convergence["t"] == "play_card" && game.Submit(0, convergence).Ok &&
            game.Entities[63].SkillCooldown == 0 && game.Entities[64].SkillCooldown == 0 && game.Priority == 0 &&
            game.Submit(0, Choose(game)).Ok && game.Winner is 0 && game.Entities[64].SkillUsed,
            "convergence can win through the second refreshed hero");
    }
}
