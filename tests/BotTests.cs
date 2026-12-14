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

    private static GameMatch Start(params string[] cards)
    {
        var game = new GameMatch();
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        foreach (var card in cards) game.Create(0, "PF1_" + card, "hand");
        return game;
    }

    private static GameMatch Position(params string[] cards)
    {
        var game = Start(cards);
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy fixture");
        // Both sides begin with red at 0 and green at 1.
        return game;
    }

    public static void Run()
    {
        var game = Start("B02", "B07", "G01");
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

        game = Position("R09", "G04");
        int enemyBase = game.Players[1].BaseId;
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].Tags["health"] - 6;
        var cast = Choose(game);
        Check((string?)cast["t"] == "play_card" && game.Submit(0, cast).Ok && game.PendingInput != null,
            "prefer immediate lethal");
        Check(game.Submit(0, Choose(game)).Ok && game.Winner is 0, "target lethal burn");

        game = Position();
        int guard = game.Slots[0][1]!.Value;
        game.Move(game.Slots[1][1]!.Value, "board", 2);
        var home = game.Entities[game.Players[0].BaseId];
        home.Damage = home.Tags["health"] - 2;
        var move = Choose(game);
        Check((string?)move["t"] == "shift" && (int)move["unit"]! == guard && (int)move["slot"]! == 2
            && game.Submit(0, move).Ok, "shift to block lethal without hand cards");

        game = Position("R07");
        foreach (int id in game.Zones["p1:board"].ToArray()) game.Move(id, "graveyard");
        var growth = Choose(game);
        Check((string?)growth["t"] == "use_skill" && (int)growth["hero"]! == 64,
            "strengthen the adjacent khan with the sage's skill");
        Check(game.Submit(0, growth).Ok && game.Submit(1, new() { ["t"] = "pass" }).Ok,
            "opponent passes after the sage's skill");
        Check((string?)Choose(game)["t"] == "pass", "avoid burning friendly units");

        game = Position("G11");
        int attacker = game.Slots[0][0]!.Value;
        int enemy = game.Slots[1][0]!.Value;
        game.Entities[enemy].BaseFlags.Add("stunned");
        game.Effects.Refresh(game);
        var duel = game.Zones["p0:hand"].Single();
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = duel, ["slot"] = 0 }).Ok, "duel");
        Check((int)Choose(game)["chosen"]! == attacker && game.Submit(0, Choose(game)).Ok, "duel attacker");
        Check((int)Choose(game)["chosen"]! == enemy && game.Submit(0, Choose(game)).Ok
            && game.Entities[enemy].Slot == null && game.Entities[attacker].Damage == 0,
            "duel removes a stunned threat without taking a return hit");

        game = Position("R15");
        foreach (int id in game.Zones["p1:board"].ToArray()) game.Move(id, "graveyard");
        var tortoise = game.Create(1, "PF1_G13", "hand");
        game.Move(tortoise.Id, "board", 6);
        tortoise.Damage = 2;
        Check(game.Submit(0, Choose(game)).Ok && game.PendingInput != null &&
            game.Submit(0, Choose(game)).Ok && tortoise.Slot == null && tortoise.ArmorLeft == 3,
            "piercing can remove an armored unit");

        game = Position("G17");
        Check(game.Submit(0, Choose(game)).Ok && game.Zones["p0:board"].Count(id =>
            game.Entities[id].CardId == "PF1_WOLF") == 2, "summon into open lanes");

        game = Position("B15");
        game.Move(65, "board", 4);
        Check(game.Submit(0, Choose(game)).Ok && (string?)game.PendingInput?["kind"] == "choose_one" &&
            (string?)Choose(game)["chosen"] == "guard", "choose armor to save the exposed red hero");
        var branches = Enumerable.Range(1, 12).Select(seed =>
            (string)new MatchBot("random", seed).Choose(game.View(0), game.Legal(0))["chosen"]!).ToHashSet();
        Check(branches.SetEquals(["draw", "guard"]), "random games exercise both spell branches");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_STAR", "PF1_HERO_SUN", "PF1_HERO_GREEN"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        game.Create(0, "PF1_B18", "hand");
        for (int seat = 0; seat < 2; seat++)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy refresh lineup");
        var priest = game.Entities[64];
        priest.SkillCooldown = 1;
        var nexus = game.Entities[game.Players[1].BaseId];
        nexus.Damage = nexus.Tags["health"] - 2;
        game.Players[0].Crystals = 4;
        Check(game.Submit(0, Choose(game)).Ok && game.PendingInput != null &&
            (int)Choose(game)["chosen"]! == priest.Id && game.Submit(0, Choose(game)).Ok &&
            priest.SkillCooldown == 0 && game.Priority == 0 && game.Players[0].Crystals == 2,
            "refresh the priest for a guaranteed follow-up instead of just armoring the front line");
        Check(game.Submit(0, Choose(game)).Ok && game.Winner is 0 && priest.SkillUsed, "recast for lethal");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_STAR", "PF1_HERO_SUN", "PF1_HERO_GREEN"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        game.Create(0, "PF1_B29", "hand");
        for (int seat = 0; seat < 2; seat++)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy convergence lineup");
        game.Entities[63].SkillCooldown = game.Entities[64].SkillCooldown = 1;
        nexus = game.Entities[game.Players[1].BaseId];
        nexus.Damage = nexus.Tags["health"] - 2;
        var convergence = Choose(game);
        Check((string?)convergence["t"] == "play_card" && game.Submit(0, convergence).Ok &&
            game.Entities[63].SkillCooldown == 0 && game.Entities[64].SkillCooldown == 0 && game.Priority == 0 &&
            game.Submit(0, Choose(game)).Ok && game.Winner is 0 && game.Entities[64].SkillUsed,
            "convergence can win through the second refreshed hero");
    }
}
