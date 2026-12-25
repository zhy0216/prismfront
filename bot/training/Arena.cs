namespace Prismfront.Bot.Training;

// Null decks select hero draft. Both games start from the same seed. Each
// competitor gets first play once, and randomness is tied to the seat.
internal sealed record Duel(int Seed, Weights Challenger, Weights Rival, BotDeck? Deck, BotDeck? Opponent);

internal readonly record struct Pair(int First, int Second)
{
    public double Score => (First + Second) / 4.0;
}

internal sealed record Results(int Wins, int Losses, int Draws, double Score, double LowerBound)
{
    // The two games with the same seed are correlated. Use each pair, not
    // each individual game, as a sample for this approximate confidence bound.
    public static Results Count(Pair[] pairs)
    {
        int wins = 0, losses = 0;
        foreach (var pair in pairs)
        {
            wins += (pair.First == 2 ? 1 : 0) + (pair.Second == 2 ? 1 : 0);
            losses += (pair.First == 0 ? 1 : 0) + (pair.Second == 0 ? 1 : 0);
        }
        double score = pairs.Average(p => p.Score);
        double variance = pairs.Sum(p => (p.Score - score) * (p.Score - score)) / Math.Max(1, pairs.Length - 1);
        double lower = score - 1.96 * Math.Sqrt(variance / pairs.Length);
        return new(wins, losses, pairs.Length * 2 - wins - losses, score, Math.Max(0, lower));
    }

    public bool Passed => Wins + Losses + Draws >= 200 && LowerBound > .5;
}

internal sealed class Arena(int workers, CancellationToken stop)
{
    private readonly ParallelOptions _parallel = new() { MaxDegreeOfParallelism = workers, CancellationToken = stop };
    public int Games { get; private set; }

    // Schedule independently of thread completion order. Only the caller's
    // seeded generator chooses the decks, mutations and match seeds.
    public Pair[][] Play(Duel[][] batches)
    {
        var results = batches.Select(batch => new Pair[batch.Length]).ToArray();
        var jobs = batches.SelectMany((batch, i) => batch.Select((duel, j) => (duel, i, j))).ToArray();
        Parallel.ForEach(jobs, _parallel, job =>
        {
            results[job.i][job.j] = new(Game(job.duel, 0), Game(job.duel, 1));
        });
        Games += jobs.Length * 2;
        return results;
    }

    // No hosted server, sockets or ladder. The referee is the only object
    // that ever sees both hands. Never count an unfinished game as a draw.
    private int Game(Duel duel, int seat)
    {
        var first = seat == 0 ? duel.Deck : duel.Opponent;
        var second = seat == 0 ? duel.Opponent : duel.Deck;
        if ((first == null) != (second == null)) throw new InvalidDataException("Cannot mix draft and constructed.");
        var game = new GameMatch(seedValue: duel.Seed, firstPlayer: 0, draft: first == null,
            deck: first?.Cards, opponentDeck: second?.Cards,
            towerSkill: first?.TowerSkill ?? GameMatch.DefaultTowerSkill, opponentTowerSkill: second?.TowerSkill);
        RankedBot[] players = [
            new(duel.Seed, seat == 0 ? duel.Challenger : duel.Rival),
            new(duel.Seed ^ 0x52859, seat == 1 ? duel.Challenger : duel.Rival)
        ];
        while (game.Winner == null)
        {
            int actor = MatchBot.Actor(game);
            var move = players[actor].Choose(game.View(actor), game.Legal(actor), stop);
            var result = game.Submit(actor, move);
            if (!result.Ok || game.Seq > 512)
                throw new InvalidDataException($"seed={duel.Seed} seat={seat} seq={game.Seq} {move} {result.Reason}");
        }
        return game.Winner is int winner ? winner == seat ? 2 : 0 :
            game.Winner is "draw" ? 1 : throw new InvalidDataException("Unknown match outcome.");
    }
}
