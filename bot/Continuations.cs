using System.Text.Json.Nodes;

namespace Prismfront.Bot;

// Optional second pass over close decisions. Use the same hypothetical hands
// for all contenders. The server and the arena share both limits.
internal sealed record Continuations(int Samples = 5, int FinishWidth = 5, double Weight = .65)
{
    internal void Validate()
    {
        if (Samples is < 0 or > 8 || FinishWidth is < 0 or > 8 || !double.IsFinite(Weight) || Weight is < 0 or > 1)
            throw new InvalidDataException("Invalid continuation search parameters.");
    }

    // Sample a permutation of the public unknown pool without replacement.
    // A prefix represents the hand. Later projected draws extend that prefix.
    internal static IEnumerable<string[]> Draws(Dictionary<string, int> pool, int count)
    {
        string[] cards = pool.SelectMany(entry => Enumerable.Repeat(entry.Key, entry.Value)).ToArray();
        for (int i = 0; i < count; ++i)
        {
            new Random(310097 + i * 53609).Shuffle(cards);
            yield return [.. cards];
        }
    }
}

public sealed partial class RankedBot
{
    private sealed partial class Search
    {
        private const int SampleBudget = 1820, FinishBudget = 720;

        private bool CanAnswer(GameMatch state)
        {
            // Every PF1 action costs at least one crystal. A player with no
            // active hero can still use an affordable, unused tower skill.
            var player = state.Players[Opponent];
            if (player.Crystals == 0) return false;
            if (player.TowerUses == 0 && player.Crystals >= GameMatch.TowerCosts[player.TowerSkill]) return true;
            foreach (int? slot in state.Slots[Opponent])
                if (slot is int id && state.Entities[id] is { IsHero: true, IsStunned: false }) return true;
            return false;
        }

        // If the rival can only pass, compare entire spending sequences.
        // Every intermediate position can also stop and go to combat now.
        private JsonObject? Finish(List<Line> options, int width)
        {
            if (width == 0 || CanAnswer(Position())) return null;
            _limit = Math.Min(Budget, Math.Max(FinishBudget, _trials + 12));
            var frontier = options.Select(line => (Move: line, Root: line.Intent)).ToList();
            JsonObject? chosen = null;
            double best = double.NegativeInfinity;
            for (int depth = 0; depth < 8 && frontier.Count > 0; ++depth)
            {
                var candidates = new List<(GameMatch State, JsonObject Root, double Rank)>();
                foreach (var (move, root) in frontier)
                {
                    cancellation.ThrowIfCancellationRequested();
                    double score = move.Score;
                    if (move.Next >= 0)
                    {
                        var board = move.Replay();
                        if (CanAnswer(board)) continue;
                        if (board.Priority == Opponent && board.ConsecutivePasses == 0 &&
                            !board.Submit(Opponent, new JsonObject { ["t"] = "pass" }).Ok)
                            throw new InvalidOperationException("Cannot pass in a public simulation.");
                        var closing = board.ForkPreview();
                        // Following a quick action, we still make the first pass.
                        // Keep the real initiative for fatigue and the next round.
                        if (closing.ConsecutivePasses == 0 &&
                            !closing.Submit(seat, new JsonObject { ["t"] = "pass" }).Ok)
                            throw new InvalidOperationException("Cannot close a public simulation.");
                        score = Evaluate(closing, closingPass: true);
                        if (board.Priority == seat && board.Players[seat].Crystals > 0 && depth < 7 && _trials < _limit)
                            candidates.Add((board, root, Utility(move.Score) + .22 * Utility(score)));
                    }
                    if (score >= Win) return root.DeepClone().AsObject();
                    if (score > -Win) score += .25 * move.Balance;
                    if (score > best) { best = score; chosen = root; }
                }
                frontier.Clear();
                foreach (var (board, root, _) in candidates.OrderByDescending(c => c.Rank).Take(width))
                {
                    if (_trials >= _limit) break;
                    foreach (var line in Expand(() => board, seat))
                        if ((string?)line.Intent["t"] != "pass") frontier.Add((line, root));
                }
            }
            _limit = 0;
            return chosen?.DeepClone().AsObject();
        }

        // Limit the effect of outliers when averaging projected outcomes.
        // The positive offset reflects the value of reaching a playable next round.
        private static double Outcome(double score) =>
            score >= Win ? 24 : score <= -Win ? -24 : 24 * Math.Tanh((score + 12) / 18);

        private double Continue(Line first, string[] sample, int limit)
        {
            var hidden = new List<string>(sample);
            int used = 0;
            var path = first;
            _limit = limit;
            for (int i = 0; i < 8 && path.Next >= 0 && _trials + 5 < limit; ++i)
            {
                cancellation.ThrowIfCancellationRequested();
                int actor = path.Next;
                var board = path.Replay();
                HandAlternatives? options = null;
                if (actor == Opponent)
                {
                    int count = _hands[Opponent] + _decks[Opponent] - board.ProjectedDeckCounts![Opponent] - used;
                    options = Plausible(board, hidden.Take(count).Distinct());
                }
                // Each side chooses from its own information. The simulated
                // rival ranks by immediate material, without our private hand.
                var moves = Expand(() => board, actor, alternatives: options, spent: used);
                var next = actor == seat ? moves.MaxBy(line => line.Score) : moves.MinBy(line => line.Material);
                if (next == null) break;
                if (options?.Find(next.Intent) is { } card)
                {
                    hidden.Remove(card.CardId);
                    ++used;
                }
                path = next;
            }
            return Outcome(path.Score);
        }

        private Line Refine(List<(Line Move, double Score)> ranked, Dictionary<string, int> cards, Continuations plan)
        {
            var top = ranked.OrderByDescending(option => option.Score).Take(3).ToArray();
            if (top[0].Score >= Certain) return top[0].Move;
            var choices = top.Where(x => x.Score > -Certain && top[0].Score - x.Score <= 9).ToArray();
            if (choices.Length < 2) return top[0].Move;

            int limit = _trials + SampleBudget, remaining = choices.Length * plan.Samples;
            double[] sums = new double[choices.Length];
            int count = 0;
            foreach (var sample in Continuations.Draws(cards, plan.Samples))
            {
                if (limit - _trials < 18 * choices.Length) break;
                for (int i = 0; i < choices.Length; ++i)
                {
                    int cap = _trials + (limit - _trials) / remaining--;
                    sums[i] += Continue(choices[i].Move, sample, cap);
                }
                ++count;
            }
            if (count == 0) return top[0].Move;
            double best = double.NegativeInfinity;
            var chosen = top[0].Move;
            for (int i = 0; i < choices.Length; ++i)
            {
                var (line, score) = choices[i];
                double prior = Outcome(score);
                double future = sums[i] / count + .15 * (line.Balance - (line.Defeat ? 5 : 0));
                // Reapply the cost of yielding priority while we can still
                // spend mana. Otherwise favourable samples can wash out the
                // first search's preference for taking an unblocked lethal.
                future -= PassCost(line);
                double value = prior + plan.Weight * (future - prior);
                if (value > best) { best = value; chosen = line; }
            }
            return chosen;
        }
    }
}
