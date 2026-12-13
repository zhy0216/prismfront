using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Both strategies see only a player's projection and legal moves.</summary>
internal sealed class MatchBot(string strategy = "greedy", int seed = 1)
{
    private readonly Random _random = new(seed);

    // Fill only the missing picks with the same public information a bot can use.
    internal static JsonArray CompleteDeployment(JsonObject view, JsonObject legal, IReadOnlyDictionary<int, int> placed) =>
        new Tactics(view, (int)legal["player"]!, new Random((int)view["round"]!))
            .Deploy(legal["deploy"]!, placed)["picks"]!.AsArray();

    public static int Actor(GameMatch game) => game.Winner != null ? -1 :
        game.PendingInput?["player"]?.GetValue<int>() ??
        (game.Phase == "deploy" ? Array.IndexOf(game.Deployed, false) : game.Priority);

    public static JsonObject Fallback(JsonObject view, JsonObject legal)
    {
        if (view["pendingInput"] is JsonObject prompt)
        {
            var options = prompt["options"]!.AsArray();
            bool skip = prompt["optional"]!.GetValue<bool>() || options.Count == 0;
            return new() { ["t"] = "respond", ["chosen"] = skip ? null : options[0]?.DeepClone() };
        }
        if (view["phase"]!.ToString() != "deploy") return new() { ["t"] = "pass" };
        var picks = new JsonArray();
        int seat = legal["player"]!.GetValue<int>();
        var row = view["slots"]![seat]!.AsArray();
        var deploy = legal["deploy"]!;
        int required = deploy["required"]!.GetValue<int>();
        for (int slot = 0; slot < row.Count && picks.Count < required; ++slot)
            if (row[slot] == null)
                picks.Add(new JsonObject { ["hero"] = deploy["heroes"]![picks.Count]!.DeepClone(), ["slot"] = slot });
        return new() { ["t"] = "deploy", ["picks"] = picks };
    }

    public JsonObject Choose(JsonObject view, JsonObject legal)
    {
        if (strategy == "random")
        {
            if (view["phase"]!.ToString() == "deploy") return Fallback(view, legal);
            if (view["pendingInput"] is JsonObject prompt)
            {
                int enemy = 1 - (int)legal["player"]!;
                var options = prompt["options"]!.AsArray();
                if ((string?)prompt["kind"] == "choose_one")
                    return new() { ["t"] = "respond", ["chosen"] = options[_random.Next(options.Count)]!.DeepClone() };
                var target = options.FirstOrDefault(x => x?.ToString() == view["players"]![enemy]!["baseId"]!.ToString())
                    ?? options.FirstOrDefault(x => x != null && (int?)view["entities"]![x.ToString()]?["owner"] == enemy)
                    ?? options.FirstOrDefault();
                return new() { ["t"] = "respond", ["chosen"] = target?.DeepClone() };
            }
            var moves = legal["playCard"]!.AsArray().OfType<JsonObject>().Where(m => (bool)m["legal"]!).ToList();
            if (moves.Count == 0) return new() { ["t"] = "pass" };
            int index = _random.Next(moves.Count + 1);
            return index == moves.Count ? new() { ["t"] = "pass" } : moves[index]["intent"]!.AsObject();
        }
        return new Tactics(view, (int)legal["player"]!, _random).Choose(legal);
    }

    // Use the same public board and effect interpreter as hover previews. Evaluate
    // a single exchange, without looking at any hidden cards or guessing replies.
    private sealed class Tactics(JsonObject view, int seat, Random random)
    {
        private JsonNode Entity(int id) => view["entities"]![id.ToString()]!;
        private string Key(int id) => (string)Entity(id)["cardId"]!;
        private int BaseHealth(int side)
        {
            var nexus = Entity((int)view["players"]![side]!["baseId"]!);
            return (int)nexus["tags"]!["health"]! - (int)nexus["damage"]!;
        }

        private double Score(GameMatch trial)
        {
            // Instant lethal beats a forecast win, which still allows a reply.
            bool immediate = trial.Winner != null;
            if (!immediate) trial.ResolveRound();
            if (trial.Winner is int winner)
                return (winner == seat ? 1 : -1) * (immediate ? 2000 : 1000);
            if (trial.Winner != null) return 0;

            double Value(int side, double hpWeight)
            {
                var nexus = trial.Entities[trial.Players[side].BaseId];
                int drawn = (int)view["zoneCounts"]![$"p{side}:deck"]! - trial.ProjectedDeckCounts![side];
                double value = hpWeight * (nexus.Tags["health"] - nexus.Damage) + 3 * drawn;
                foreach (int id in trial.Zones[$"p{side}:board"])
                {
                    var unit = trial.Entities[id];
                    value += unit.Tags["atk"] + .65 * (unit.Tags["health"] - unit.Damage + unit.Tags["armor"])
                        + (unit.Flags.Contains("divine_shield") ? 2 : 0)
                        + (GameMatch.HeroColors.ContainsKey(unit.CardId) ? 2 : 0);
                }
                return value;
            }
            return Value(seat, BaseHealth(seat) < BaseHealth(1 - seat) ? 1.15 : 1) - Value(1 - seat, 1);
        }

        public JsonObject Deploy(JsonNode deploy, IReadOnlyDictionary<int, int>? placed = null)
        {
            var hand = view["zones"]![$"p{seat}:hand"]!.AsArray().Select(id =>
                GameMatch.Cards.GetProperty(Key((int)id!)).GetProperty("data")).ToArray();
            int mana = (int)view["players"]![seat]!["crystals"]!;
            // Cards are packed by owner, but one living hero unlocks its entire color.
            string Color(int id) => GameMatch.HeroColors[Key(id)];
            var unlocked = view["zones"]![$"p{seat}:board"]!.AsArray().Select(id => (int)id!)
                .Where(id => GameMatch.HeroColors.ContainsKey(Key(id)))
                .Select(Color).ToHashSet();
            double Unlock(int hero)
            {
                var color = Color(hero);
                double value = unlocked.Contains(color) ? 0 : hand.Where(c => c.GetProperty("colors")[0].ValueEquals(color))
                    .Sum(c => c.GetProperty("cost").GetInt32() <= mana ? 1 : .2);
                return value + random.NextDouble() * .1;
            }
            var heroes = deploy["heroes"]!.AsArray().Select(id => (int)id!).ToList();
            var picks = new JsonArray();
            var row = view["slots"]![seat]!.AsArray();
            var empty = Enumerable.Range(0, row.Count).Where(i => row[i] == null).ToList();
            if (placed != null)
                foreach (var (slot, hero) in placed)
                {
                    heroes.Remove(hero);
                    empty.Remove(slot);
                    unlocked.Add(Color(hero));
                    picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = slot });
                }
            while (picks.Count < (int)deploy["required"]!)
            {
                int hero = heroes.MaxBy(Unlock);
                heroes.Remove(hero);
                unlocked.Add(Color(hero));
                int slot = empty.MaxBy(i =>
                {
                    var trial = new GameMatch(view);
                    // Returning heroes use printed stats, never lethal damage or old buffs.
                    void Place(int id, int at) => trial.Move(trial.Create(seat, Key(id), "fountain").Id, "board", at);
                    foreach (var pick in picks) Place((int)pick!["hero"]!, (int)pick["slot"]!);
                    Place(hero, i);
                    trial.Effects.Refresh(trial);
                    return Score(trial) + random.NextDouble() * .1;
                });
                empty.Remove(slot);
                picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = slot });
            }
            return new() { ["t"] = "deploy", ["picks"] = picks };
        }

        private readonly record struct Candidate(double Score, JsonNode? Choice = null);

        // Follow the actual legal choices, including a second target. Re-entering
        // from a pending prompt evaluates just its remaining branches.
        private Candidate Evaluate(int mover = 0, int slot = -1, JsonNode? first = null, JsonNode? second = null)
        {
            var trial = GameMatch.Trial(view, mover, slot)!;
            if (first != null) trial.Effects.Respond(trial, first);
            if (second != null) trial.Effects.Respond(trial, second);
            if (trial.PendingInput == null) return new(Score(trial), first);

            var best = new Candidate(double.NegativeInfinity);
            foreach (var option in trial.PendingInput["options"]!.AsArray())
            {
                var candidate = first == null ? Evaluate(mover, slot, option) : Evaluate(mover, slot, first, option);
                if (candidate.Score > best.Score) best = candidate;
            }
            return best;
        }

        public JsonObject Choose(JsonObject legal)
        {
            if (view["pendingInput"] != null)
                return new() { ["t"] = "respond", ["chosen"] = Evaluate().Choice!.DeepClone() };
            if (view["phase"]!.ToString() == "deploy") return Deploy(legal["deploy"]!);
            JsonObject action = new() { ["t"] = "pass" };
            double best = Evaluate().Score;
            if (best > 500 && (int)view["consecutivePasses"]! > 0) return action;
            foreach (var move in legal["shift"]!.AsArray().OfType<JsonObject>())
            {
                double score = Evaluate((int)move["unit"]!, (int)move["slot"]!).Score - 1;
                if (score <= best) continue;
                best = score;
                action = move.DeepClone().AsObject();
            }
            foreach (var play in legal["playCard"]!.AsArray().OfType<JsonObject>())
            {
                if (!(bool)play["legal"]!) continue;
                int card = (int)play["card"]!;
                var data = GameMatch.Cards.GetProperty(Key(card)).GetProperty("data");
                IEnumerable<int> slots = data.GetProperty("kind").ValueEquals("spell") ? [0] :
                    play["slots"]!.AsArray().Select(i => (int)i!);
                foreach (int slot in slots)
                {
                    double score = Evaluate(card, slot).Score - .5 + .1 * random.NextDouble();
                    if (score <= best) continue;
                    best = score;
                    action = new() { ["t"] = "play_card", ["card"] = card, ["slot"] = slot };
                }
            }
            return action;
        }
    }
}
