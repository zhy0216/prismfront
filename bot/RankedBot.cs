using System.Text.Json.Nodes;

namespace Prismfront.Bot;

/// <summary>Search a detached seat projection. No access to the live match or its random stream.</summary>
public sealed partial class RankedBot
{
    public static string ProfileId { get; } = BotProfile.Current.Fingerprint();
    private readonly Random _random;
    private readonly BotProfile _profile;
    private readonly int _depth;

    public RankedBot(int seed) : this(seed, BotProfile.Current) { }

    internal RankedBot(int seed, BotProfile profile, int depth = 5)
    {
        _random = new(seed);
        _profile = profile;
        _depth = depth;
    }

    public JsonObject Choose(JsonObject view, JsonObject legal, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (view["draft"] != null)
            return _profile.Selection?.Choose(view, legal, _profile.Draft, cancellation)
                ?? Lineups.Draft(view, legal, _random, _profile.Draft);
        var search = new Search(view, (int)legal["player"]!, _random, _profile.Weights, _profile.Planning, _depth, cancellation);
        return (string?)view["phase"] == "deploy"
            ? search.Deploy(legal["deploy"]!.AsObject()) : search.Act(legal);
    }

    private sealed partial class Search(JsonObject view, int seat, Random random, Weights weights,
        Planning? planning, int depthLimit, CancellationToken cancellation)
    {
        private const double Win = 10_000;
        private readonly int Budget = planning == null ? 600 : 1280;
        private readonly int[] _hands = [(int)view["zoneCounts"]!["p0:hand"]!, (int)view["zoneCounts"]!["p1:hand"]!];
        private readonly int[] _decks = [(int)view["zoneCounts"]!["p0:deck"]!, (int)view["zoneCounts"]!["p1:deck"]!];
        private readonly bool _deploying = (string?)view["phase"] == "deploy";
        private int Opponent => 1 - seat;
        private readonly string[]? _reserves = planning?.Model?.Active.Size == HandFeatures.Size
            ? [(string)view["deckLists"]![0]!["heroes"]![2]!, (string)view["deckLists"]![1]!["heroes"]![2]!]
            : null;
        private int _trials;
        private int _limit;

        // Trials know our current hand and both public fountains. Projected draws only
        // decrement a count. Hidden picks, the opponent's hand and both decks stay empty.
        private GameMatch Position()
        {
            var game = GameMatch.Trial(view)!;
            void Copy(string zone)
            {
                foreach (var node in view["zones"]![zone]!.AsArray())
                {
                    var unit = game.CopyVisible(view, (int)node!);
                    if (planning != null && unit.IsHero)
                        unit.RespawnAt = (int?)view["entities"]![unit.Id.ToString()]!["respawnAt"];
                }
            }
            Copy($"p{seat}:hand");
            Copy("p0:fountain");
            Copy("p1:fountain");
            return game;
        }

        // Replay just the prefix needed to branch again. A suspended effect holds
        // private callbacks, so JSON-copying a half-played spell would lose its target.
        private sealed record Line(JsonObject Intent, Func<GameMatch> Replay, int Next, double Score,
            int Balance, bool Defeat, double Material, bool Exhausted, bool Lethal);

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
            JsonObject? first = null, HandAlternatives? alternatives = null, int spent = 0)
        {
            var parent = position();
            bool closes = (legal == null ? parent.ConsecutivePasses : (int)view["consecutivePasses"]!) > 0;
            var moves = Moves(parent, actor, legal);
            if (alternatives is { Count: > 0 })
            {
                // Use the rules engine to list all possible plays once. Each
                // branch needs only the card being tried, even on a replay.
                moves = moves.ToArray();
                alternatives.Detach(parent, actor);
            }
            foreach (var intent in moves)
            {
                cancellation.ThrowIfCancellationRequested();
                if (++_trials > (_limit == 0 ? Budget : _limit)) yield break;
                var candidate = alternatives?.Find(intent);
                int used = spent + (candidate == null ? 0 : 1);
                bool closingPass = closes && (string?)intent["t"] == "pass";
                GameMatch Replay()
                {
                    var copy = parent.PendingInput == null ? parent.ForkPreview() : position();
                    if (candidate != null) HandAlternatives.Include(copy, candidate);
                    if (!closingPass && !copy.Submit(actor, intent).Ok)
                        throw new InvalidOperationException("Invalid move in a public simulation.");
                    return copy;
                }
                var trial = Replay();
                if (trial.PendingInput != null)
                {
                    foreach (var branch in Expand(Replay, actor, first: first ?? intent, spent: used))
                        yield return branch;
                    continue;
                }
                int next = trial.Winner != null || closingPass ? -1 : trial.Priority;
                bool exhausted = trial.Players[seat].Crystals == 0;
                double score = Evaluate(trial, closingPass, used, out double material);
                // Evaluation resolves combat on this copy. Keep the result separate
                // from a win or loss that has already happened during the action.
                int balance = planning == null ? 0 : trial.Zones[seat == 0 ? "p0:board" : "p1:board"].Count
                    - trial.Zones[seat == 0 ? "p1:board" : "p0:board"].Count;
                yield return new(first ?? intent, Replay, next, score, balance, trial.Winner is int winner && winner != seat,
                    material, exhausted, trial.Winner is int victor && victor == seat);
            }
        }

        public JsonObject Act(JsonObject legal)
        {
            if (view["pendingInput"] == null &&
                !legal["actions"]!.AsArray().Any(row => (bool)row!["legal"]! && (string?)row["t"] != "pass"))
                return new() { ["t"] = "pass" };
            var options = Expand(Position, seat, legal).OrderByDescending(line => line.Score).ToList();
            if (options.Count == 1 || options[0].Score >= Win) return options[0].Intent.DeepClone().AsObject();

            if (depthLimit == 0)
            {
                // Keep a little variety among promising immediate moves. Multiple
                // targets of one spell can share the same initial play.
                var top = options.DistinctBy(line => line.Intent).Take(3).ToArray();
                return top[random.Next(top.Length)].Intent.DeepClone().AsObject();
            }

            if (planning?.Continuation is { FinishWidth: > 0 } plan &&
                (view["pendingInput"] != null || (int)view["players"]![seat]!["crystals"]! > 0) &&
                Finish(options, plan.FinishWidth) is { } sequence) return sequence;

            // Quick spells, the initiative tower and skill resets can guarantee
            // another action. Explore complete paid sequences while we hold priority.
            bool finishing = planning != null && (bool?)view["players"]![seat]!["quickReady"] == true;
            var quick = options.Where(line => line.Next == seat)
                .OrderByDescending(line => (string?)line.Intent["skill"] == "initiative").Take(finishing ? 12 : 4);
            var lines = options.Where(line => line.Next != seat).ToList();
            foreach (var start in quick)
            {
                var followUps = Expand(start.Replay, seat).ToArray();
                var best = followUps.MaxBy(line => line.Score);
                if (best == null) { lines.Add(start); continue; }
                // Buying priority can make a refresh followed by a strike
                // decisive, even if the refresh alone scores below another move.
                if (planning != null && (string?)start.Intent["skill"] == "initiative")
                {
                    foreach (var next in followUps.Where(line => line.Next == seat && line != best))
                    {
                        if (_trials >= Budget / 2) break;
                        if (Expand(next.Replay, seat).Any(line => line.Score >= Win))
                            return start.Intent.DeepClone().AsObject();
                    }
                }
                if (best.Next == seat && _trials < Budget / 2)
                {
                    var third = Expand(best.Replay, seat).MaxBy(line => line.Score);
                    if (third != null && third.Score > best.Score) best = third;
                }
                lines.Add(best with { Intent = start.Intent });
                if (best.Score >= Win) return start.Intent.DeepClone().AsObject();
            }

            if (planning != null && lines.Count > 1) return Plan(lines, planning);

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

        private double Evaluate(GameMatch trial, bool closingPass = false, int spent = 0) =>
            Evaluate(trial, closingPass, spent, out _);

        private double Evaluate(GameMatch trial, bool closingPass, int spent, out double material)
        {
            double Result(double value) => trial.Winner is int winner ? winner == seat ? value : -value :
                planning != null && value >= Win ? -12 : 0;
            if (trial.Winner != null)
            {
                double value = Result(Win);
                material = trial.Winner is int ? value : 0;
                return value;
            }
            double projectedWin = planning == null ? 120 : 55;
            int Hand(int side)
            {
                int drawn = _decks[side] - trial.ProjectedDeckCounts![side];
                int hand = trial.Zones[side == 0 ? "p0:hand" : "p1:hand"].Count + drawn;
                if (side == Opponent) return hand + _hands[side] - spent;
                return _deploying ? hand + _hands[side] : hand;
            }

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
            double extra = planning != null && !closingPass
                ? Potential(trial, seat, Hand(seat), false) - Potential(trial, Opponent, Hand(Opponent), false) : 0;
            var model = closingPass ? planning?.Model?.End : planning?.Model?.Active;
            int size = model?.Size ?? 0;
            void Snapshot(Span<float> board, bool after)
            {
                for (int side = 0; side < 2; ++side)
                {
                    var row = board.Slice(side * size, size);
                    int hand = Hand(side);
                    PositionFeatures.Write(trial, side, hand, trial.ConsecutivePasses == 1, row, after);
                    if (_reserves != null)
                        HandFeatures.Write(trial, side, hand, row, after, side == seat && !_deploying, _reserves[side]);
                }
            }
            Span<float> rows = stackalloc float[size * 2];
            if (model != null)
            {
                rows.Clear();
                Snapshot(rows, false);
            }
            trial.ResolveRound();
            if (trial.Winner != null && (closingPass || model == null))
            {
                double value = Result(closingPass ? Win : projectedWin);
                material = trial.Winner is int ? value : 0;
                return value;
            }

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
            if (trial.Winner == null && (Health(next) <= 0 || Health(1 - next) <= 0))
            {
                int loser = Health(next) <= 0 ? next : 1 - next;
                material = (loser == seat ? -1 : 1) * (closingPass ? Win : projectedWin);
                return material;
            }

            double Value(int side)
            {
                var player = trial.Players[side];
                int hp = Health(side);
                double value = hp - weights.Danger * Math.Max(0, 15 - hp) + weights.Hand * Hand(side);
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
            double score = Value(seat) - Value(Opponent) + weights.Tempo * tempo;
            material = score;
            if (planning == null) return score;
            extra += Potential(trial, seat, Hand(seat), true) - Potential(trial, Opponent, Hand(Opponent), true);
            score += extra;
            if (!closingPass) score += 2 * (trial.Players[Opponent].TowerUses - trial.Players[seat].TowerUses);
            if (model == null) return score;
            Snapshot(rows, true);
            if (closingPass) PositionFeatures.Close(rows);
            // A winning combat forecast can still be answered until both players pass.
            if (trial.Winner != null) score = material = Result(projectedWin);
            double prediction = model.Score(rows) * (seat == 0 ? 11d : -11d);
            if (!closingPass && planning.Resources is { } resources)
            {
                // Retained crystals matter more with cards left to play.
                // The only hand information needed here is the public count.
                double PotentialSpend(int side)
                {
                    int mana = trial.Players[side].Crystals;
                    return (Math.Min(4, mana) + .25 * mana) * Math.Clamp(Hand(side) / 2d, .2, 1);
                }
                prediction += resources.Saving * (PotentialSpend(seat) - PotentialSpend(Opponent));
            }
            return planning.Blend * prediction + (1 - planning.Blend) * score;
        }
    }
}
