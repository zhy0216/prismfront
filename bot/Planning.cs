using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Prismfront.Bot;

internal sealed record ResourceWeights(double Pass, double Board, double Defeat,
    double Shift, double Counter, double Last, double Saving)
{
    internal void Validate()
    {
        static bool Valid(double value) => double.IsFinite(value) && value is >= 0 and <= 20;
        if (!Valid(Pass) || !Valid(Board) || !Valid(Defeat) || !Valid(Shift) ||
            !Valid(Counter) || !Valid(Last) || !Valid(Saving))
            throw new InvalidDataException("Invalid resource weights.");
    }

    // Using shift first can leave a lane exposed to the other tower.
    // An unanswered lethal already forces the opponent to spend a response.
    internal double Commitment(int rivalCrystals, bool rivalTowerUnused, bool shifting, bool exhausted, bool lethal)
    {
        if (rivalCrystals <= 0 || lethal) return 0;
        double cost = 0;
        if (shifting)
        {
            cost += Shift * Math.Min(1, rivalCrystals / 2d);
            if (rivalTowerUnused) cost += Counter;
        }
        if (exhausted) cost += Last;
        return cost;
    }
}

// The server and offline arena use the same search limits. Profiles without
// this section keep their original search and can serve as frozen opponents.
internal sealed record Planning(double Follow = .91, double Horizon = .77, double Blend = .77,
    PositionModel? Model = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Continuations? Continuation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ResourceWeights? Resources = null)
{
    internal void Validate()
    {
        if (!double.IsFinite(Follow) || !double.IsFinite(Horizon) || !double.IsFinite(Blend) ||
            Follow is < 0 or > 1 || Horizon is < 0 or > 1 || Blend is < 0 or > 1)
            throw new InvalidDataException("Invalid planning weights.");
        Model?.Validate();
        Continuation?.Validate();
        Resources?.Validate();
    }

    // Conditional probability that a hand contains no copies of one type
    // after ruling out the higher-ranked types. Draws are without replacement.
    internal static double Missing(int total, int hand, int copies)
    {
        double probability = 1;
        for (int i = 0; i < copies; ++i)
            probability *= Math.Max(0, 1 - (double)hand / (total - i));
        return probability;
    }
}

// A single collection of alternatives is valid only for the current decision.
// A minion played in the simulation and bounced back later is a known card on
// that branch. It must survive when the next set of alternatives is removed.
internal sealed class HandAlternatives
{
    private readonly Dictionary<int, Entity> _cards = [];
    internal int Count => _cards.Count;
    internal void Add(Entity card) => _cards.Add(card.Id, card);
    internal Entity? Find(JsonObject move) => _cards.GetValueOrDefault((int?)move["card"] ?? -1);

    internal void Detach(GameMatch board, int side)
    {
        board.Zones[$"p{side}:hand"].RemoveAll(_cards.ContainsKey);
        foreach (int id in _cards.Keys) board.Entities.Remove(id);
    }

    internal static void Include(GameMatch branch, Entity card)
    {
        branch.Entities.Add(card.Id, card.ForPreview());
        branch.Zones[card.Zone].Add(card.Id);
    }
}

public sealed partial class RankedBot
{
    private sealed partial class Search
    {
        private const int Depth = 5, Width = 4, Replies = 2;
        private const double Certain = 52;

        private static double Utility(double score) =>
            score >= Win ? Certain : score <= -Win ? -Certain : 28 * Math.Tanh(score / 28);

        private double PassCost(Line line) =>
            line.Next >= 0 && (string?)line.Intent["t"] == "pass"
                ? (planning?.Resources?.Pass ?? .8) * Math.Min(3, (int)view["players"]![seat]!["crystals"]!) : 0;

        // Account for effects that outlive one exchange, especially accumulated
        // lightning charges, control of an open lane and access to spells.
        private static double Potential(GameMatch state, int side, int hand, bool after)
        {
            int attack = 0, open = 0;
            bool canCast = false;
            double engine = 0;
            foreach (int? slot in state.Slots[side])
            {
                if (slot is not int id) continue;
                var unit = state.Entities[id];
                if (unit.IsStunned) continue;
                attack += unit.Attack;
                if (after && unit.CanStrike && state.CombatTarget(unit) == state.Players[1 - side].BaseId)
                    open += unit.Attack;
                if (!unit.IsHero) continue;
                canCast = true;
                if (unit.IsSilenced) continue;
                engine += unit.CardId switch
                {
                    "PF1_HERO_TEMPEST" => 1.7 + Math.Min(6, unit.PassiveUses) * .6,
                    "PF1_HERO_FROST" => 2.1,
                    "PF1_HERO_GREEN" => unit.SkillCooldown <= 1 ? 2.8 : .5,
                    "PF1_HERO_SPRING" => 2.9,
                    "PF1_HERO_BULL" => 1.1,
                    "PF1_HERO_DUEL" or "PF1_HERO_ECLIPSE" => .8,
                    _ => 0
                };
            }
            if (after) return .8 * engine + .2 * (attack + .65 * open);
            var player = state.Players[side];
            bool towerReady = player.TowerUses == 0 && player.Crystals >= GameMatch.TowerCosts[player.TowerSkill];
            return .4 * engine + (towerReady ? 3 : 0) - (canCast ? 0 : .6 * Math.Min(player.Crystals, 2 * hand));
        }

        // Each branch owns its candidate hand. Only the original public deck
        // counters, the number of cards in hand and the simulated plays inform it.
        private sealed record Belief(Dictionary<string, int> Unseen, int Spent);
        private sealed record Reply(Line Play, double Probability, Belief Belief);

        private HandAlternatives Plausible(GameMatch state, IEnumerable<string> pool)
        {
            var candidates = new HandAlternatives();
            int mana = state.Players[Opponent].Crystals;
            if (mana == 0) return candidates;
            foreach (string key in pool)
            {
                var card = GameMatch.Definitions[key];
                if (card.Cost > mana || card.Colors.Any(color => !state.HasHeroColor(Opponent, color))) continue;
                candidates.Add(state.Create(Opponent, key, "hand"));
            }
            return candidates;
        }

        private List<Reply> Responses(GameMatch state, Belief belief)
        {
            int total = belief.Unseen.Values.Sum();
            int drawn = _decks[Opponent] - state.ProjectedDeckCounts![Opponent];
            int hand = Math.Clamp(_hands[Opponent] + drawn - belief.Spent, 0, total);
            var candidates = hand == 0 ? new HandAlternatives()
                : Plausible(state, belief.Unseen.Where(entry => entry.Value > 0).Select(entry => entry.Key));

            // Evaluate each possible target once per card type. The copies in
            // this simulation must never be scored as additional hand resources.
            var choices = Expand(() => state, Opponent, alternatives: candidates, spent: belief.Spent)
                .OrderBy(line => line.Score);
            var remaining = new Dictionary<string, int>(belief.Unseen);
            var result = new List<Reply>();
            double probability = 1;
            foreach (var choice in choices)
            {
                if (candidates.Find(choice.Intent) is not { } card)
                {
                    // Includes known cards returned to hand, public skills, tower moves and passes.
                    result.Add(new(choice, probability, new(remaining, belief.Spent)));
                    break;
                }
                string key = card.CardId;
                if (!remaining.Remove(key, out int count)) continue;
                double absent = Planning.Missing(total, hand, count);
                if (probability * (1 - absent) > .00001)
                {
                    var after = new Dictionary<string, int>(remaining) { [key] = count - 1 };
                    result.Add(new(choice, probability * (1 - absent), new(after, belief.Spent + 1)));
                }
                total -= count;
                probability *= absent;
                if (probability < .001) break;
            }
            return result;
        }

        private double Forecast(Line path, Belief belief, int depth, int cap, Planning plan)
        {
            double immediate = Utility(path.Score);
            if (path.Next < 0 || depth == 0 || _trials + 5 > cap) return immediate;
            _limit = cap;
            var state = path.Replay();
            if (path.Next == seat)
            {
                // Our own hand is known. Continue the most promising legal line,
                // including quick actions that retain priority.
                var best = Expand(() => state, seat, spent: belief.Spent).MaxBy(line => line.Score);
                return best == null ? immediate : Forecast(best, belief, depth - 1, cap, plan);
            }

            var replies = Responses(state, belief);
            if (replies.Count == 0) return immediate;
            // Refine the most probable replies. Less likely plays still contribute
            // their immediate value instead of disappearing from the distribution.
            double sum = 0, probability = 0;
            int left = Math.Min(replies.Count, Replies);
            foreach (var (reply, chance, after) in replies.OrderByDescending(item => item.Probability))
            {
                double value = Utility(reply.Score);
                if (reply.Next >= 0 && left > 0 && depth > 1 && _trials + 5 <= cap)
                {
                    int budget = _trials + (cap - _trials) / left--;
                    double future = Forecast(reply, after, depth - 1, budget, plan);
                    double weight = reply.Next == seat ? plan.Follow : 1;
                    value += weight * (future - value);
                }
                sum += chance * value;
                probability += chance;
            }
            double expected = sum / probability;
            if (expected <= -Certain + .01) return -Certain;
            double response = weights.Response * (depth == Depth ? 1 : plan.Horizon);
            return immediate + response * (expected - immediate);
        }

        private JsonObject Plan(List<Line> lines, Planning plan)
        {
            var cards = view["deckLists"]![Opponent]!["cards"]!.AsObject()
                .Where(entry => (int)entry.Value!["remaining"]! > 0)
                .ToDictionary(entry => entry.Key, entry => (int)entry.Value!["remaining"]!);
            var belief = new Belief(cards, 0);
            var ranked = lines.OrderByDescending(line => line.Score).ToArray();
            // Avoid spending the whole search on several lanes for the same minion.
            var actions = ranked.DistinctBy(line => ((string?)line.Intent["t"],
                (int?)line.Intent["card"], (int?)line.Intent["hero"])).Take(Width / 2 + 1);
            var choices = actions.Concat(ranked).DistinctBy(line => line.Intent.ToJsonString())
                .Take(Width).OrderByDescending(line => line.Score).ToArray();
            var chosen = choices[0];
            List<(Line Move, double Score)>? close = plan.Continuation is { Samples: > 0, Weight: > 0 } ? [] : null;
            double best = double.NegativeInfinity;
            for (int i = 0; i < choices.Length; ++i)
            {
                int cap = _trials + (Budget - _trials) / (choices.Length - i);
                if (_trials + 5 >= cap && i > 0) break;
                double score = Forecast(choices[i], belief, Depth, cap, plan);
                if (Math.Abs(score) < Certain)
                {
                    // Preserve a concrete block or a favourable trade when the
                    // tree prefers waiting for a speculative future response.
                    var line = choices[i];
                    if (line.Defeat) score -= plan.Resources?.Defeat ?? 10;
                    score += (plan.Resources?.Board ?? .7) * line.Balance;
                    score -= PassCost(line);
                    if (plan.Resources is { } resources)
                    {
                        var rival = view["players"]![Opponent]!;
                        score -= resources.Commitment((int)rival["crystals"]!, (int?)rival["towerUses"] == 0,
                            (string?)line.Intent["t"] == "shift", line.Next >= 0 && line.Exhausted, line.Lethal);
                    }
                    score = Math.Clamp(score, 1 - Certain, Certain - 1);
                }
                close?.Add((choices[i], score));
                if (score > best) { best = score; chosen = choices[i]; }
                if (best >= Certain) break;
            }
            if (close is { Count: > 1 }) chosen = Refine(close, cards, plan.Continuation!);
            return chosen.Intent.DeepClone().AsObject();
        }
    }
}
