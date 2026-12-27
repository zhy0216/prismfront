using System.Text.Json.Nodes;

namespace Prismfront.Bot;

public sealed partial class RankedBot
{
    private sealed partial class Search
    {
        private readonly record struct Formation(int[] Heroes, int[] Slots)
        {
            public void Place(GameMatch board)
            {
                for (int i = 0; i < Slots.Length; ++i) board.DeployHero(board.Entities[Heroes[i]], Slots[i]);
            }

            public JsonObject Intent()
            {
                var picks = new JsonArray();
                for (int i = 0; i < Slots.Length; ++i)
                    picks.Add(new JsonObject { ["hero"] = Heroes[i], ["slot"] = Slots[i] });
                return new() { ["t"] = "deploy", ["picks"] = picks };
            }

            public double Spacing => Slots.Length < 2 ? 0 : Math.Min(3, Math.Abs(Slots[0] - Slots[1]));
        }

        // Extra copies can make exhaustive deployment factorial. Enumerate lanes
        // in a seeded order, including the option to defer a replacement.
        private List<Formation> Formations(int[] heroes, int[] slots, int required, int cap)
        {
            random.Shuffle(slots);
            var formations = new List<Formation>();
            int[] chosen = new int[heroes.Length];
            void Place(int count)
            {
                cancellation.ThrowIfCancellationRequested();
                if (count >= required) formations.Add(new(heroes, chosen[..count]));
                if (count == heroes.Length) return;
                foreach (int slot in slots)
                {
                    if (formations.Count >= cap) break;
                    if (chosen.AsSpan(0, count).Contains(slot)) continue;
                    chosen[count] = slot;
                    Place(count + 1);
                }
            }
            Place(0);
            return formations;
        }

        // On the empty opening board one representative gap suffices. Try the
        // actual hand so locked colors, support requirements and target filters
        // work exactly as they do in play. A team-wide buff needs no gap.
        private bool BenefitsFromGap(GameMatch board, Formation pair)
        {
            int middle = (pair.Slots[0] + pair.Slots[1]) / 2;
            int outside = Enumerable.Range(0, board.Slots[seat].Length)
                .FirstOrDefault(i => i != middle && !pair.Slots.Contains(i), -1);
            foreach (var node in view["zones"]![$"p{seat}:hand"]!.AsArray())
            {
                cancellation.ThrowIfCancellationRequested();
                int id = (int)node!;
                string card = (string)view["entities"]![id.ToString()]!["cardId"]!;
                if (GameMatch.Definitions[card].Kind != "minion") continue;
                bool HelpsBoth(int slot)
                {
                    var trial = board.ForkPreview();
                    pair.Place(trial);
                    trial.FinishDeployment(true);
                    if (trial.Priority != seat) trial.Submit(Opponent, new() { ["t"] = "pass" });
                    trial.CopyVisible(view, id);
                    var result = trial.Submit(seat, new() { ["t"] = "play_card", ["card"] = id, ["slot"] = slot });
                    return result.Ok && pair.Heroes.All(hero => result.Events.Any(e =>
                        (string?)e!["name"] is "buffed" or "skill_cooled" or "skill_refreshed" &&
                        (int?)e["source"] == id && (int?)e["target"] == hero));
                }
                if (HelpsBoth(middle) && (outside < 0 || !HelpsBoth(outside))) return true;
            }
            return false;
        }

        public JsonObject Deploy(JsonObject legal)
        {
            var board = new GameMatch(view);
            int[] heroes = legal["heroes"]!.AsArray().Select(n => (int)n!).ToArray();
            int[] slots = legal["slots"]!.AsArray().Select(n => (int)n!).ToArray();
            foreach (int id in heroes) board.CopyVisible(view, id);
            bool predict = planning != null && board.Round > 1;
            var own = Formations(heroes, slots, (int)legal["required"]!, predict ? 100 : Budget);
            double Score(Formation? ours, Formation? theirs)
            {
                cancellation.ThrowIfCancellationRequested();
                ++_trials;
                var trial = board.ForkPreview();
                (seat == 0 ? ours : theirs)?.Place(trial);
                (seat == 1 ? ours : theirs)?.Place(trial);
                trial.FinishDeployment(ours?.Slots.Length > 0 || theirs?.Slots.Length > 0);
                return Evaluate(trial);
            }

            if (!predict)
            {
                bool gap = planning != null && heroes.Length == 2 &&
                    own.FirstOrDefault(f => f.Spacing == 2) is { Slots.Length: 2 } pair && BenefitsFromGap(board, pair);
                // Otherwise spread against splash damage, with no preference for the edges.
                return own.MaxBy(f => Score(f, null) + random.NextDouble() * .15 +
                    (planning == null ? 0 : gap && f.Spacing == 2 ? 3.25 : f.Spacing)).Intent();
            }
            if (own.Count == 1) return own[0].Intent();

            // Both formations are secret until reveal. Infer the opposing choices
            // from the public fountain, respawn rounds and occupied lanes only.
            var row = board.Slots[Opponent];
            int[] open = Enumerable.Range(0, row.Length)
                .Where(slot => row[slot] is not int id || board.Entities[id].IsHero).ToArray();
            int[] available = view["zones"]![$"p{Opponent}:fountain"]!.AsArray().Select(n => (int)n!)
                .Where(id => (int?)view["entities"]![id.ToString()]!["respawnAt"] <= board.Round)
                .Take(open.Length).ToArray();
            foreach (int id in available) board.CopyVisible(view, id);
            int required = Math.Min(available.Length, row.Count(id => id == null));
            var replies = Formations(available, open, required, 80);
            int samples = Math.Clamp((Budget - replies.Count) / own.Count - 1, 1, 10);
            var likely = replies.Select(f => (Formation: f, Score: Score(null, f) + random.NextDouble() * .2))
                .OrderBy(x => x.Score).Take(samples).ToArray();
            double Expected(Formation ours)
            {
                double sum = 0, total = 0, worst = double.PositiveInfinity;
                foreach (var reply in likely)
                {
                    double score = Score(ours, reply.Formation);
                    double weight = .18 + Math.Exp((likely[0].Score - reply.Score) / .8);
                    sum += weight * score;
                    total += weight;
                    worst = Math.Min(worst, score);
                }
                return .88 * sum / total + .12 * worst + random.NextDouble() * .15 + ours.Spacing;
            }
            return own.MaxBy(Expected).Intent();
        }
    }
}
