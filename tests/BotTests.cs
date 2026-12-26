using System.Text.Json.Nodes;

namespace Prismfront;

internal static class BotTests
{
    internal sealed class TacticFailure(string label) : InvalidOperationException($"Bot: {label}");

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new TacticFailure(label);
    }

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

    private static GameMatch RefreshPosition(string partner, string towerSkill = "shift")
    {
        var game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_" + partner, "PF1_HERO_RED", "PF1_HERO_GREEN"),
            towerSkill: towerSkill);
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy refresh lineup");

        // Taunt diverts the stag in combat. The khan can order it to strike the feeble wolf head-on.
        game.Entities[63].SkillCooldown = 0;
        game.Entities[64].SkillCooldown = 1;
        game.Move(64, "board", 3);
        game.Move(game.Create(0, "PF1_G04", "hand").Id, "board", 1);
        game.Move(67, "board", 3);
        game.Move(game.Create(1, "PF1_WOLF", "hand").Id, "board", 1);
        game.Move(game.Create(1, "PF1_G01", "hand").Id, "board", 2);
        game.Effects.RefreshStats();
        var nexus = game.Entities[game.Players[1].BaseId];
        nexus.Damage = nexus.MaxHealth - 2;
        return game;
    }

    public static void Run(Func<JsonObject, JsonObject, int, JsonObject>? strategy = null)
    {
        strategy ??= (view, legal, seed) => new MatchBot(seed: seed).Choose(view, legal);
        JsonObject Choose(GameMatch state, int seed = 1) => strategy(state.View(0), state.Legal(0), seed);

        var game = Start("shift", "B02", "B07", "G01");
        var plan = Choose(game);
        Check(JsonNode.DeepEquals(plan, Choose(game)), "seeded deployment");
        Check(plan["picks"]!.AsArray().Select(p => (int)p!["hero"]!).SequenceEqual([63, 64]),
            "bot follows deployment order even with blue cards in hand");
        Check(Enumerable.Range(1, 6).Any(seed => !JsonNode.DeepEquals(plan, Choose(game, seed))),
            "different seeds vary deployment");

        game = Position("R65");
        Check(game.Submit(0, Choose(game)).Ok && (int?)Choose(game)["chosen"] == 63 &&
            game.Submit(0, Choose(game)).Ok && game.Entities[63].HasQuickstrike,
            "the bot gives the khan quickstrike to win a lethal trade");

        game = Position("G13");
        game.Move(game.Create(1, "PF1_G14", "hand").Id, "board", 4);
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = game.Zones["p0:hand"].Single(), ["slot"] = 4 }).Ok &&
            game.Submit(1, new() { ["t"] = "pass" }).Ok && game.Submit(0, new() { ["t"] = "pass" }).Ok,
            "the opposing matriarch survives to the next deployment");
        var nexus = game.Entities[game.Players[0].BaseId];
        nexus.Damage = nexus.MaxHealth - 2;
        Check((int?)Choose(game)["picks"]![0]!["slot"] == 0 && game.Entities[65].Slot == null,
            "the bot blocks the upcoming pre-round wolf without revealing its pick");

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_BREACH", "PF1_HERO_STAR"));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        foreach (string code in new[] { "R01", "R03", "R12", "R13", "B17" })
            game.Create(0, "PF1_" + code, "hand");
        Check(Choose(game)["picks"]!.AsArray().Select(p => (int)p!["hero"]!).SequenceEqual([63, 64]),
            "both red heroes deploy before the star hero");
        var partial = MatchBot.CompleteDeployment(game.View(0), game.Legal(0), new Dictionary<int, int> { [5] = 64 });
        Check(partial.Count == 2 && partial.Any(p => (int)p!["hero"]! == 64 && (int)p["slot"]! == 5) &&
            partial.Any(p => (int)p!["hero"]! == 63 && (int)p["slot"]! != 5), "fill around a retained second hero");

        game = Position("B33", "G04");
        var envoy = game.Create(0, "PF1_HERO_MIRROR", "hand");
        game.Move(envoy.Id, "board", 4);
        int enemyBase = game.Players[1].BaseId;
        game.Entities[enemyBase].Damage = game.Entities[enemyBase].MaxHealth - 1;
        var cast = Choose(game);
        Check((string?)cast["t"] == "play_card" && game.Submit(0, cast).Ok &&
            game.PendingInput == null && game.Winner is 0,
            "prefer immediate lethal");

        game = Position();
        int guard = game.Slots[0][1]!.Value;
        game.Move(game.Slots[1][1]!.Value, "board", 6);
        var home = game.Entities[game.Players[0].BaseId];
        home.Damage = home.MaxHealth - 2;
        var move = Choose(game);
        Check((string?)move["t"] == "shift" && (int)move["unit"]! == guard && (int)move["slot"]! == 6
            && game.Submit(0, move).Ok, "shift across the row to block lethal without hand cards");

        game = PositionWithTower("purify");
        game.Move(66, "board", 6);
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

        game = RefreshPosition("CLOCK", "initiative");
        game.Players[0].CrystalCap = game.Players[0].Crystals = 6; // Initiative, refresh, strike.
        var initiative = Choose(game);
        Check((string?)initiative["skill"] == "initiative" && game.Submit(0, initiative).Ok && game.Priority == 0,
            "buy one quick action for a guaranteed follow-up");
        var refresh = Choose(game);
        Check((int?)refresh["hero"] == 63 && (int?)refresh["chosen"] == 64 && game.Submit(0, refresh).Ok &&
            game.Priority == 0 && game.Entities[64].SkillCooldown == 0 &&
            game.Submit(0, Choose(game)).Ok && game.Winner is 0, "refresh the khan for lethal overflow before combat");

        game = Position();
        game.Entities[64].SkillCooldown = 0;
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

        game = Position("R54");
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

        game = Position("B38");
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

        game = Position("B10", "B20", "R54");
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
        Check(GameMatch.Trial(view, tide)!.UnlocksAction(view, 0), "quick tide unlocks removal without passing priority");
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
        var copy = game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(1, 1, 0, 0)));
        game.Move(copy.Id, "board", 4);
        Check(game.Submit(0, Choose(game)).Ok && (int?)Choose(game)["chosen"] == copy.Id &&
            game.Submit(0, Choose(game)).Ok && game.Zones["p1:board"].Count == 0, "trade a copy to clear two wounded opponents");

        game = Position("B53");
        game.Move(65, "board", 4);
        Check(game.Submit(0, new() { ["t"] = "play_card", ["card"] = game.Zones["p0:hand"].Single() }).Ok &&
            (string?)game.PendingInput?["kind"] == "choose_one", "pendulum offers two branches");
        var branches = Enumerable.Range(1, 12).Select(seed =>
            (string)new MatchBot("random", seed).Choose(game.View(0), game.Legal(0))["chosen"]!).ToHashSet();
        Check(branches.SetEquals(["pages", "time"]), "random games exercise both spell branches");

        game = RefreshPosition("STAR");
        game.Create(0, "PF1_B18", "hand");
        var khan = game.Entities[64];
        Check(game.Submit(0, Choose(game)).Ok && game.PendingInput != null &&
            (int)Choose(game)["chosen"]! == khan.Id && game.Submit(0, Choose(game)).Ok &&
            khan.SkillCooldown == 0 && game.Priority == 0 && game.Players[0].Crystals == 3,
            "refresh the khan for a guaranteed follow-up instead of just armoring the front line");
        Check(game.Submit(0, Choose(game)).Ok && game.Winner is 0 && khan.SkillUsed, "recast for lethal");

        game = RefreshPosition("STAR");
        game.Create(0, "PF1_B29", "hand");
        game.Entities[63].SkillCooldown = 1;
        var convergence = Choose(game);
        Check((string?)convergence["t"] == "play_card" && game.Submit(0, convergence).Ok &&
            game.Entities[63].SkillCooldown == 0 && game.Entities[64].SkillCooldown == 0 && game.Priority == 0 &&
            game.Submit(0, Choose(game)).Ok && game.Winner is 0 && game.Entities[64].SkillUsed,
            "convergence can win through the second refreshed hero");
    }
}
