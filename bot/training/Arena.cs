using System.Text.Json.Nodes;

namespace Prismfront.Bot.Training;

// Null decks select hero draft. Both games start from the same seed. Each
// competitor gets first play once, and randomness is tied to the seat.
internal sealed record Duel(int Seed, BotProfile Challenger, BotProfile Rival, BotDeck? Deck, BotDeck? Opponent);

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

internal sealed class Arena(int workers, CancellationToken stop, string? sampleCache = null)
{
    private readonly ParallelOptions _parallel = new() { MaxDegreeOfParallelism = workers, CancellationToken = stop };
    public int Games { get; private set; }
    public int ReusedGames { get; private set; }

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

    // With a fixed opponent, use half the games for swapped-seat practice
    // and split the other half between the two policies playing themselves.
    public DraftGame[] Explore(BotProfile policy, int seed, int count, bool varySetup = false,
        BotProfile? opponent = null)
    {
        var samples = new DraftGame[count];
        Parallel.For(0, count, _parallel, i =>
        {
            List<string>[] picks = [[], []];
            bool paired = opponent != null && i < count / 4 * 2;
            int seat = paired ? i % 2 : 0;
            string[]? towers = varySetup || paired ? new string[2] : null;
            var player = !paired && i % 2 == 1 && opponent != null ? opponent : policy;
            var duel = new Duel(seed + i - seat, player, paired ? opponent! : player, null, null);
            int points = Game(duel, seat, picks, towers, paired: paired);
            samples[i] = new([.. picks[0]], [.. picks[1]], (seat == 0 ? points : 2 - points) / 2.0,
                towers?[0] ?? GameMatch.DefaultTowerSkill, towers?[1] ?? GameMatch.DefaultTowerSkill,
                paired ? seat : null);
        });
        Games += count;
        return samples;
    }

    // Deliver complete trajectories in seed order, even with multiple workers.
    // Only the final outcome is added by the referee. Feature extraction gets
    // the same detached snapshot as a player.
    public void Observe(BotProfile policy, int seed, int count, int size,
        Action<int, List<ValueTraining.Frame>, float> collect)
    {
        Trajectory PlayOne(int i)
        {
            var rng = new Random((seed + i) ^ 0x67aec3);
            BotDeck? Deck() => i % 5 != 0 ? null : rng.Next(5) switch
            {
                0 => DeckSearch.Preset(rng),
                1 => DeckSearch.RandomDeck(rng),
                _ => policy.Decks[rng.Next(policy.Decks.Length)]
            };
            bool explore = i % 5 != 0 && rng.Next(2) == 0;
            var frames = new List<ValueTraining.Frame>();
            int outcome = Game(new(seed + i, policy, policy, Deck(), Deck()), 0,
                explore ? [[], []] : null, explore ? new string[2] : null, frames, sampleSize: size);
            return new(frames, outcome / 2f);
        }

        var cache = sampleCache == null ? null : new SampleCache(sampleCache, policy, seed, size);
        for (int start = 0; start < count; start += 64)
        {
            stop.ThrowIfCancellationRequested();
            int length = Math.Min(64, count - start);
            var batch = cache?.Read(start, length);
            if (batch == null)
            {
                batch = new Trajectory[length];
                Parallel.For(0, length, _parallel, j => batch[j] = PlayOne(start + j));
                cache?.Write(start, batch);
                Games += length;
            }
            else
            {
                ReusedGames += length;
                Console.WriteLine($"value/reused {start + length}/{count}");
            }
            for (int j = 0; j < batch.Length; ++j) collect(start + j, batch[j].Frames, batch[j].Outcome);
        }
    }

    // No hosted server, sockets or ladder. The referee is the only object
    // that ever sees both hands. Never count an unfinished game as a draw.
    private int Game(Duel duel, int seat, List<string>[]? picks = null, string[]? towers = null,
        List<ValueTraining.Frame>? frames = null, bool paired = false, int sampleSize = PositionFeatures.Size)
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
        var random = picks == null ? null : new Random(duel.Seed ^ 0x179AB);
        while (game.Winner == null)
        {
            int actor = MatchBot.Actor(game);
            var legal = game.Legal(actor);
            JsonObject move;
            if (random != null && legal["draft"] is JsonArray { Count: > 0 } offers)
            {
                // Keep the sparring partner intact. The learner sometimes
                // tries another offered hero to cover alternative rosters.
                move = paired && (actor != seat || random.NextDouble() >= .4)
                    ? players[actor].Choose(game.View(actor), legal, stop)
                    : new() { ["t"] = "draft", ["hero"] = (string)offers[random.Next(offers.Count)]! };
                picks![actor].Add((string)move["hero"]!);
            }
            else if (towers != null && legal["draftSetup"] != null)
            {
                if (paired && actor != seat)
                    move = players[actor].Choose(game.View(actor), legal, stop);
                else
                {
                    var order = picks![actor].ToArray();
                    random!.Shuffle(order);
                    move = new()
                    {
                        ["t"] = "draft_setup", ["towerSkill"] = random.Next(2) == 0 ? "shift" : "purify",
                        ["heroes"] = new JsonArray(order[0], order[1], order[2])
                    };
                }
                picks![actor] = move["heroes"]!.AsArray().Select(id => (string)id!).ToList();
                towers[actor] = (string)move["towerSkill"]!;
            }
            else
            {
                var view = game.View(actor);
                move = players[actor].Choose(view, legal, stop);
                if (frames != null && game.Phase == "actions" && view["pendingInput"] == null)
                {
                    // Vary the observer independently of who has priority. No
                    // feature row ever contains cards from both hands.
                    int observer = sampleSize == PositionFeatures.Size ? actor : frames.Count / 2 % 2;
                    var observed = observer == actor ? view : game.View(observer);
                    frames.Add(ValueTraining.Capture(observed, move, observer, sampleSize));
                }
            }
            var result = game.Submit(actor, move);
            if (!result.Ok || game.Seq > 512)
                throw new InvalidDataException($"seed={duel.Seed} seat={seat} seq={game.Seq} {move} {result.Reason}");
        }
        return game.Winner is int winner ? winner == seat ? 2 : 0 :
            game.Winner is "draw" ? 1 : throw new InvalidDataException("Unknown match outcome.");
    }
}
