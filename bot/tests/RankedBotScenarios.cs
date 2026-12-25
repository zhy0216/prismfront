using System.Text.Json.Nodes;
using Prismfront;
using Prismfront.Bot;

internal static class RankedBotScenarios
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new BotTests.TacticFailure(label);
    }

    private static GameMatch Position(params string[] hand)
    {
        var game = new GameMatch();
        for (int seat = 0; seat < 2; ++seat)
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy");
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        foreach (string card in hand) game.Create(0, "PF1_" + card, "hand");
        return game;
    }

    private static void CheckBranches()
    {
        static bool Rejected(GameMatch match)
        {
            try { match.ForkPreview(); }
            catch (InvalidOperationException) { return true; }
            return false;
        }

        var live = Position("R17");
        Check(Rejected(live), "cannot branch from a full match with hidden cards");
        var board = GameMatch.Trial(live.View(0))!;
        var options = new HandAlternatives();
        var recruit = board.Create(1, "PF1_R44", "hand");
        options.Add(recruit);
        options.Add(board.Create(1, "PF1_R42", "hand"));
        options.Detach(board, 1);
        var branch = board.ForkPreview();
        HandAlternatives.Include(branch, recruit);
        Check(branch.Zones["p1:hand"].SequenceEqual([recruit.Id]) && board.Zones["p1:hand"].Count == 0,
            "Only the card under consideration belongs to this branch");
        branch.Move(recruit.Id, "board", Array.IndexOf(branch.Slots[1], null));
        branch.Bounce(branch.Players[0].BaseId, branch.Entities[recruit.Id]);
        var later = new HandAlternatives();
        later.Add(branch.Create(1, "PF1_R42", "hand"));
        later.Detach(branch, 1);
        Check(branch.Zones["p1:hand"].SequenceEqual([recruit.Id]) && branch.Entities.ContainsKey(recruit.Id) &&
            later.Find(new() { ["card"] = recruit.Id }) == null, "Keep a known bounced card available for replay");
        int hero = board.Zones["p0:board"][0];
        board.Entities[hero].SpentAuraArmor = new() { [hero] = 1 };
        board.Players[0].RoundBuffs = [new(hero, "test", [hero])];
        var copy = board.ForkPreview();
        copy.Entities[hero].BaseFlags.Add(UnitFlag.Stunned);
        copy.Entities[hero].Flags.Add(UnitFlag.Stunned);
        copy.Entities[hero].SpentAuraArmor!.Clear();
        copy.Players[0].RoundBuffs![0].Recipients.Clear();
        copy.Zones["p0:board"].Clear();
        copy.Slots[0][0] = null;
        copy.ProjectedDeckCounts![0] = 0;
        Check(!board.Entities[hero].IsStunned && !board.Entities[hero].BaseFlags.Contains(UnitFlag.Stunned) &&
            board.Entities[hero].SpentAuraArmor![hero] == 1 && board.Players[0].RoundBuffs![0].Recipients.Contains(hero) &&
            board.Zones["p0:board"].Contains(hero) && board.Slots[0][0] == hero && board.ProjectedDeckCounts![0] > 0,
            "one simulation cannot change another");
        board.PendingInput = new();
        Check(Rejected(board), "suspended effects must replay the prefix");
    }

    public static void Run(BotProfile? strategy = null)
    {
        CheckBranches();
        var profile = strategy ?? BotProfile.Current;
        JsonObject Choose(GameMatch state) => new RankedBot(19, profile).Choose(state.View(0), state.Legal(0));

        var game = Position("R45", "R47");
        game.Players[0].Crystals = game.Players[0].CrystalCap = 6;
        var nexus = game.Entities[game.Players[1].BaseId];
        nexus.Damage = nexus.MaxHealth - 9;
        // A quick attack buff, then sacrifice that hero for exactly nine damage.
        for (int step = 0; step < 4; step++)
        {
            Check(MatchBot.Actor(game) == 0, "do not give away priority during lethal");
            var move = Choose(game);
            Check(game.Submit(0, move).Ok, "complete both spell targets");
        }
        Check(game.Winner is 0 && game.Round == 1, "two-card lethal before combat");

        if (profile.Planning?.Continuation is { FinishWidth: > 0 })
        {
            game = Position("R45", "R47");
            game.Players[0].Crystals = game.Players[0].CrystalCap = 6;
            game.Players[1].Crystals = 0;
            nexus = game.Entities[game.Players[1].BaseId];
            nexus.Damage = nexus.MaxHealth - 9;
            // Moving the khan to an open lane and buffing him also deals
            // exactly nine. Both lines are forced with no crystals to reply.
            for (int step = 0; step < 8 && game.Winner == null && game.Round == 1; ++step)
            {
                int actor = MatchBot.Actor(game);
                var move = actor == 0 ? Choose(game) : new JsonObject { ["t"] = "pass" };
                Check(game.Submit(actor, move).Ok, "finish a forced sequence through quick actions and prompts");
            }
            Check(game.Winner is 0 && game.Round == 1, "convert lethal against an exhausted opponent");
        }

        // A hidden change to the opponent's hand cannot change the decision, even
        // though the authoritative states differ and the opponent sees other cards.
        game = Position("R17", "G26", "R54");
        var before = game.View(0);
        var legal = game.Legal(0);
        var original = new RankedBot(19, profile).Choose(before, legal);
        int draw = game.Zones["p1:deck"][0];
        game.Move(game.Zones["p1:hand"][0], "deck");
        game.Move(draw, "hand");
        Check(JsonNode.DeepEquals(before, game.View(0)) && JsonNode.DeepEquals(legal, game.Legal(0)) &&
            JsonNode.DeepEquals(original, Choose(game)), "detached public simulation and no hidden hand access");

        // A second pass ends the round. Keep the last card in the deck to avoid
        // lethal fatigue when the enemy base falls on the next draw.
        game = new GameMatch(firstPlayer: 1, towerSkill: "draw");
        foreach (int seat in new[] { 0, 1 })
        {
            Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "fatigue deployment");
        }
        foreach (int seat in new[] { 0, 1 })
        {
            foreach (int id in game.Zones[$"p{seat}:board"].ToArray()) game.Move(id, "graveyard");
            foreach (int id in game.Zones[$"p{seat}:deck"].Skip(1 - seat).ToArray()) game.Move(id, "graveyard");
        }
        game.Entities[game.Players[0].BaseId].Damage = game.Rules.BaseHp - 2;
        game.Entities[game.Players[1].BaseId].Damage = game.Rules.BaseHp - 1;
        Check(game.Submit(1, new() { ["t"] = "pass" }).Ok && game.Submit(0, Choose(game)).Ok &&
            game.Winner is 0, "finish an exhausted opponent");

        using var stop = new CancellationTokenSource();
        stop.Cancel();
        var fresh = new GameMatch();
        try
        {
            new RankedBot(3, profile).Choose(fresh.View(0), fresh.Legal(0), stop.Token);
            throw new InvalidOperationException("cancelled search continued");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
}
