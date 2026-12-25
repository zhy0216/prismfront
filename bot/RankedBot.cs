using System.Text.Json.Nodes;

namespace Prismfront.Bot;

/// <summary>Search a detached seat projection. No access to the live match or its random stream.</summary>
public sealed class RankedBot
{
    public static string ProfileId { get; } = BotProfile.Current.Fingerprint();
    private readonly Random _random;
    private readonly Weights _weights;
    private readonly IReadOnlyDictionary<string, double>? _draft;

    public RankedBot(int seed) : this(seed, BotProfile.Current.Weights, BotProfile.Current.Draft) { }

    internal RankedBot(int seed, Weights weights, IReadOnlyDictionary<string, double>? draft = null)
    {
        _random = new(seed);
        _weights = weights;
        _draft = draft;
    }

    public JsonObject Choose(JsonObject view, JsonObject legal, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (view["draft"] != null) return Lineups.Draft(view, legal, _random, _draft);
        var search = new Search(view, (int)legal["player"]!, _random, _weights, cancellation);
        return (string?)view["phase"] == "deploy"
            ? search.Deploy(legal["deploy"]!.AsObject()) : search.Act(legal);
    }

    private sealed class Search(JsonObject view, int seat, Random random, Weights weights, CancellationToken cancellation)
    {
        private const double Win = 10_000;
        private const int Budget = 600;
        private readonly int[] _hands = [(int)view["zoneCounts"]!["p0:hand"]!, (int)view["zoneCounts"]!["p1:hand"]!];
        private int _trials;

        // Trials know our current hand and both public fountains. Projected draws only
        // decrement a count. Hidden picks, the opponent's hand and both decks stay empty.
        private GameMatch Position()
        {
            var game = GameMatch.Trial(view)!;
            void Copy(string zone)
            {
                foreach (var node in view["zones"]![zone]!.AsArray())
                    game.CopyVisible(view, (int)node!);
            }
            Copy($"p{seat}:hand");
            Copy("p0:fountain");
            Copy("p1:fountain");
            return game;
        }

        // Try whole formations, including the choice to defer an optional replacement.
        // Reveal only our picks; even a confirmed opponent deployment is still private.
        public JsonObject Deploy(JsonObject legal)
        {
            int required = (int)legal["required"]!;
            int[] heroes = legal["heroes"]!.AsArray().Select(n => (int)n!).ToArray();
            int[] slots = legal["slots"]!.AsArray().Select(n => (int)n!).ToArray();
            // Extra hero copies can make a full enumeration factorial. Sample
            // the lanes in seeded order when the formation exceeds our budget.
            random.Shuffle(slots);
            var board = new GameMatch(view);
            foreach (int id in heroes) board.CopyVisible(view, id);
            int[] chosen = new int[heroes.Length];
            double best = double.NegativeInfinity;
            JsonArray picks = [];
            void Place(int count)
            {
                cancellation.ThrowIfCancellationRequested();
                if (count >= required)
                {
                    _trials++;
                    var trial = board.ForkPreview();
                    for (int i = 0; i < count; i++)
                        trial.DeployHero(trial.Entities[heroes[i]], chosen[i]);
                    trial.FinishDeployment(count > 0);
                    double score = Evaluate(trial) + random.NextDouble() * .15;
                    if (score > best)
                    {
                        best = score;
                        picks = [];
                        for (int i = 0; i < count; i++)
                            picks.Add(new JsonObject { ["hero"] = heroes[i], ["slot"] = chosen[i] });
                    }
                }
                if (count == heroes.Length) return;
                foreach (int slot in slots)
                {
                    if (_trials >= Budget) break;
                    if (chosen.AsSpan(0, count).Contains(slot)) continue;
                    chosen[count] = slot;
                    Place(count + 1);
                }
            }
            Place(0);
            return new() { ["t"] = "deploy", ["picks"] = picks };
        }

        // Replay just the prefix needed to branch again. A suspended effect holds
        // private callbacks, so JSON-copying a half-played spell would lose its target.
        private sealed record Line(JsonObject Intent, Func<GameMatch> Replay, int Next, double Score);

        private static IEnumerable<JsonObject> Moves(GameMatch game, int actor, JsonObject? legal)
        {
            if (game.PendingInput is { } prompt)
            {
                var options = prompt["options"]!.AsArray();
                if ((bool)prompt["optional"]! || options.Count == 0)
                    yield return new() { ["t"] = "respond", ["chosen"] = null };
                foreach (var option in options)
                    yield return new() { ["t"] = "respond", ["chosen"] = option?.DeepClone() };
                yield break;
            }

            legal ??= game.Legal(actor);
            var seen = new HashSet<string>();
            foreach (var row in legal["actions"]!.AsArray().OfType<JsonObject>())
            {
                if (!(bool)row["legal"]!) continue;
                var intent = row["intent"]!.AsObject();
                if ((string?)row["t"] != "play_card")
                {
                    yield return intent;
                    continue;
                }
                int id = (int)row["card"]!;
                var card = game.Entities[id];
                if (!seen.Add(card.CardId)) continue;
                if (card.Definition!.Kind == "spell") yield return intent;
                else
                    foreach (var slot in row["slots"]!.AsArray())
                        yield return new() { ["t"] = "play_card", ["card"] = id, ["slot"] = (int)slot! };
            }
        }

        private IEnumerable<Line> Expand(Func<GameMatch> position, int actor, JsonObject? legal = null,
            JsonObject? first = null)
        {
            var parent = position();
            bool closes = (legal == null ? parent.ConsecutivePasses : (int)view["consecutivePasses"]!) > 0;
            foreach (var intent in Moves(parent, actor, legal))
            {
                cancellation.ThrowIfCancellationRequested();
                if (++_trials > Budget) yield break;
                bool closingPass = closes && (string?)intent["t"] == "pass";
                GameMatch Replay()
                {
                    var copy = parent.PendingInput == null ? parent.ForkPreview() : position();
                    if (!closingPass && !copy.Submit(actor, intent).Ok)
                        throw new InvalidOperationException("Invalid move in a public simulation.");
                    return copy;
                }
                var trial = Replay();
                if (trial.PendingInput != null)
                {
                    foreach (var branch in Expand(Replay, actor, first: first ?? intent))
                        yield return branch;
                    continue;
                }
                int next = trial.Winner != null || closingPass ? -1 : trial.Priority;
                yield return new(first ?? intent, Replay, next, Evaluate(trial, closingPass));
            }
        }

        public JsonObject Act(JsonObject legal)
        {
            if (view["pendingInput"] == null &&
                !legal["actions"]!.AsArray().Any(row => (bool)row!["legal"]! && (string?)row["t"] != "pass"))
                return new() { ["t"] = "pass" };
            var options = Expand(Position, seat, legal).OrderByDescending(line => line.Score).ToList();
            if (options.Count == 1 || options[0].Score >= Win) return options[0].Intent.DeepClone().AsObject();

            // Quick spells, the initiative tower and skill resets can guarantee
            // another action. Explore complete paid sequences while we hold priority.
            var quick = options.Where(line => line.Next == seat)
                .OrderByDescending(line => (string?)line.Intent["skill"] == "initiative").Take(4);
            var lines = options.Where(line => line.Next != seat).ToList();
            foreach (var start in quick)
            {
                var best = Expand(start.Replay, seat).MaxBy(line => line.Score);
                if (best == null) { lines.Add(start); continue; }
                if (best.Next == seat && _trials < Budget / 2)
                {
                    var third = Expand(best.Replay, seat).MaxBy(line => line.Score);
                    if (third != null && third.Score > best.Score) best = third;
                }
                lines.Add(best with { Intent = start.Intent });
                if (best.Score >= Win) return start.Intent.DeepClone().AsObject();
            }

            // The opponent can always pass, or answer with visible hero/tower
            // abilities. Don't assume that an exposed combat win is already forced.
            double high = double.NegativeInfinity;
            var choice = lines[0].Intent;
            foreach (var line in lines.OrderByDescending(line => line.Score).Take(7))
            {
                if (line.Score <= high) break;
                double score = line.Score;
                if (line.Next == 1 - seat)
                {
                    if (_trials >= Budget && high > double.NegativeInfinity) break;
                    var reply = Expand(line.Replay, 1 - seat).MinBy(move => move.Score);
                    if (reply != null && reply.Score < score)
                        score = reply.Score <= -Win ? -Win : score * (1 - weights.Response) + reply.Score * weights.Response;
                }
                if (score <= high) continue;
                high = score;
                choice = line.Intent;
            }
            return choice.DeepClone().AsObject();
        }

        private double Evaluate(GameMatch trial, bool closingPass = false)
        {
            double Result(double value) => trial.Winner is int winner ? winner == seat ? value : -value : 0;
            if (trial.Winner != null) return Result(Win);

            // Keep some weight on the board before combat: a stunned hero loses
            // the chance to activate or unlock its color even if it would survive.
            double Ready(int side)
            {
                double score = 0;
                bool canCast = false;
                foreach (int id in trial.Zones[$"p{side}:board"])
                {
                    var unit = trial.Entities[id];
                    if (unit.IsStunned) continue;
                    score += unit.Attack * .16 + unit.CurrentHealth * .08;
                    if (!unit.IsHero) continue;
                    canCast = true;
                    score += 1.1;
                    if (unit is { SkillCooldown: 0, SkillUsed: false, IsSilenced: false } &&
                        unit.Definition?.Active?.Cost <= trial.Players[side].Crystals) score += .9;
                }
                if (!canCast && _hands[side] > 0) score -= Math.Min(4, trial.Players[side].Crystals) * 1.4;
                return score;
            }
            double tempo = Ready(seat) - Ready(1 - seat);
            trial.ResolveRound();
            if (trial.Winner != null) return Result(closingPass ? Win : 120);

            // An empty deck can kill a base before the next action. On simultaneous
            // fatigue the next starting player takes damage first.
            int Health(int side)
            {
                int hp = trial.Entities[trial.Players[side].BaseId].CurrentHealth;
                int missing = trial.Rules.Deck.DrawPerRound - trial.ProjectedDeckCounts![side];
                if (missing <= 0) return hp;
                int fatigue = (int)view["players"]![side]!["fatigue"]!;
                for (int i = 0; i < missing; i++) hp -= ++fatigue;
                return hp;
            }
            int next = closingPass || trial.ConsecutivePasses == 1 ? 1 - trial.Priority : trial.Priority;
            if (Health(next) <= 0 || Health(1 - next) <= 0)
            {
                int loser = Health(next) <= 0 ? next : 1 - next;
                return (loser == seat ? -1 : 1) * (closingPass ? Win : 120);
            }

            double Value(int side)
            {
                var player = trial.Players[side];
                int hp = Health(side);
                int drawn = (int)view["zoneCounts"]![$"p{side}:deck"]! - trial.ProjectedDeckCounts![side];
                int hand = trial.Zones[$"p{side}:hand"].Count + drawn;
                if (side != seat || (string?)view["phase"] == "deploy") hand += _hands[side];
                double value = hp - weights.Danger * Math.Max(0, 15 - hp) + weights.Hand * hand;
                if (!closingPass) value += weights.Mana * player.Crystals;
                foreach (int id in trial.Zones[$"p{side}:board"])
                {
                    var unit = trial.Entities[id];
                    value += weights.Attack * unit.Attack + weights.Health * unit.CurrentHealth + weights.Armor * unit.Armor
                        + (unit.HasDivineShield ? 2.3 : 0) + (unit.HasQuickstrike ? 1.7 : 0)
                        + (unit.IsHero ? weights.Hero : 0);
                }
                foreach (int id in trial.Zones[$"p{side}:fountain"])
                {
                    var hero = trial.Entities[id];
                    if (hero.RespawnAt <= trial.Round + 1) value += weights.Reserve * (.7 * hero.Attack + 2);
                }
                return value;
            }
            return Value(seat) - Value(1 - seat) + weights.Tempo * tempo;
        }
    }
}
