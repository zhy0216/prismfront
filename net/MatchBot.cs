using System.Text.Json;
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
        if (legal["draft"] is JsonArray { Count: > 0 } heroes)
            return new() { ["t"] = "draft", ["hero"] = heroes[0]!.DeepClone() };
        if (legal["draftSetup"] != null)
            return new()
            {
                ["t"] = "draft_setup", ["heroes"] = view["draft"]!["setup"]!["heroes"]!.DeepClone(),
                ["towerSkill"] = GameMatch.DefaultTowerSkill
            };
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
        if (legal["draft"] is JsonArray { Count: > 0 } heroes)
            return new() { ["t"] = "draft", ["hero"] = heroes[_random.Next(heroes.Count)]!.DeepClone() };
        if (legal["draftSetup"] is JsonArray towers)
        {
            var order = view["draft"]!["setup"]!["heroes"]!.AsArray().Select(id => (string)id!).ToArray();
            _random.Shuffle(order);
            // Open with two colors when possible to unlock more of the starting hand.
            if (strategy != "random" && GameMatch.HeroColors[order[0]] == GameMatch.HeroColors[order[1]])
                (order[1], order[2]) = (order[2], order[1]);
            return new()
            {
                ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(order),
                ["towerSkill"] = towers[_random.Next(towers.Count)]!.DeepClone()
            };
        }
        if (strategy == "random")
        {
            if (view["phase"]!.ToString() == "deploy") return Fallback(view, legal);
            if (view["pendingInput"] is JsonObject prompt)
            {
                int enemy = 1 - (int)legal["player"]!;
                var options = prompt["options"]!.AsArray();
                if ((string?)prompt["kind"] is "choose_one" or "select_slot" or "select_amount")
                    return new() { ["t"] = "respond", ["chosen"] = options[_random.Next(options.Count)]!.DeepClone() };
                var target = options.FirstOrDefault(x => x?.ToString() == view["players"]![enemy]!["baseId"]!.ToString())
                    ?? options.FirstOrDefault(x => x != null && (int?)view["entities"]![x.ToString()]?["owner"] == enemy)
                    ?? options.FirstOrDefault();
                return new() { ["t"] = "respond", ["chosen"] = target?.DeepClone() };
            }
            var moves = legal["playCard"]!.AsArray().OfType<JsonObject>().Where(m => (bool)m["legal"]!)
                .Select(m => m["intent"]!.AsObject()).ToList();
            // Sample one option per hero or tower skill so moves with many destinations do not dominate.
            foreach (var group in Skills(legal).GroupBy(intent => (int)intent["hero"]!))
                moves.Add(group.ElementAt(_random.Next(group.Count())));
            var tower = TowerSkills(legal).ToArray();
            if (tower.Length > 0) moves.Add(tower[_random.Next(tower.Length)]);
            if (moves.Count == 0) return new() { ["t"] = "pass" };
            int index = _random.Next(moves.Count + 1);
            return index == moves.Count ? new() { ["t"] = "pass" } : moves[index].DeepClone().AsObject();
        }
        return new Tactics(view, (int)legal["player"]!, _random).Choose(legal);
    }

    private static IEnumerable<JsonObject> Skills(JsonObject legal) => legal["actions"]!.AsArray()
        .Where(row => (string?)row!["t"] == "use_skill").Select(row => row!["intent"]!.AsObject());

    private static IEnumerable<JsonObject> TowerSkills(JsonObject legal) => legal["actions"]!.AsArray()
        .Where(row => (string?)row!["t"] is "shift" or "tower_skill").Select(row => row!["intent"]!.AsObject());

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
                // A returned card or a hero ready next round still has value.
                int saved = trial.EventLog.Count(e => (string?)e!["name"] == "unit_bounced" &&
                    (int?)e["player"] == nexus.Id && (string?)e["destination"] != "graveyard");
                double value = hpWeight * nexus.CurrentHealth + 3 * (drawn + saved);
                foreach (int id in trial.Zones[$"p{side}:board"])
                {
                    var unit = trial.Entities[id];
                    value += unit.Attack + .65 * (unit.CurrentHealth + unit.Armor)
                        + (unit.HasDivineShield ? 2 : 0)
                        + (unit.IsHero ? 2 : 0);
                }
                return value;
            }
            return Value(seat, BaseHealth(seat) < BaseHealth(1 - seat) ? 1.15 : 1) - Value(1 - seat, 1);
        }

        public JsonObject Deploy(JsonNode deploy, IReadOnlyDictionary<int, int>? placed = null)
        {
            var picks = new JsonArray();
            var row = view["slots"]![seat]!.AsArray();
            var slots = deploy["slots"]!.AsArray().Select(i => (int)i!).ToList();
            int[] heroes = deploy["heroes"]!.AsArray().Select(id => (int)id!).ToArray();
            int required = (int)deploy["required"]!;
            if (placed != null)
            {
                foreach (var (slot, hero) in placed)
                {
                    slots.Remove(slot);
                    picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = slot });
                    // Withdrawing an earlier hero can leave a gap in the queue.
                    required = Math.Max(required, Array.IndexOf(heroes, hero) + 1);
                }
            }
            foreach (int hero in heroes)
            {
                if (placed?.Values.Contains(hero) == true) continue;
                if (placed != null && picks.Count >= required) break;
                double EvaluatePlacement(int? at)
                {
                    var trial = new GameMatch(view);
                    void Place(int id, int lane) => trial.DeployHero(trial.CopyVisible(view, id), lane);
                    foreach (var pick in picks) Place((int)pick!["hero"]!, (int)pick["slot"]!);
                    if (at.HasValue) Place(hero, at.Value);
                    trial.FinishDeployment(picks.Count > 0 || at.HasValue);
                    return Score(trial);
                }
                // Auto-fill around a human draft never replaces a hero if a vacancy will do.
                var choices = placed != null && slots.Any(i => row[i] == null)
                    ? slots.Where(i => row[i] == null) : slots;
                int slot = choices.MaxBy(i => EvaluatePlacement(i) + random.NextDouble() * .1);
                if (picks.Count >= required && EvaluatePlacement(slot) <= EvaluatePlacement(null)) break;
                slots.Remove(slot);
                picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = slot });
            }
            return new() { ["t"] = "deploy", ["picks"] = picks };
        }

        private readonly record struct Candidate(double Score, JsonNode? Choice = null);

        // Follow the actual legal choices, including a second target. Re-entering
        // from a pending prompt evaluates just its remaining branches.
        private Candidate Evaluate(int mover = 0, int slot = -1, JsonNode? first = null, JsonNode? second = null)
        {
            GameMatch Resolve()
            {
                var copy = GameMatch.Trial(view, mover, slot)!;
                if (first != null) copy.Effects.Respond(first);
                if (second != null) copy.Effects.Respond(second);
                return copy;
            }
            var trial = Resolve();
            if (trial.PendingInput == null)
            {
                // A quick refresh guarantees the next action. Only credit a
                // recast we can actually afford, using the same public trial.
                double followUp = double.NegativeInfinity;
                static bool RefreshedActive(JsonNode? e) =>
                    (string?)e!["name"] == "skill_refreshed" && (bool?)e["passive"] != true;
                if (trial.Priority == seat && trial.EventLog.Any(RefreshedActive))
                {
                    var refreshed = trial.EventLog.Where(RefreshedActive)
                        .Select(e => (int)e!["target"]!).ToHashSet();
                    foreach (var skill in Skills(trial.Legal(seat)).Where(s => refreshed.Contains((int)s["hero"]!)))
                    {
                        var copy = Resolve();
                        if (!copy.Submit(seat, skill).Ok) continue;
                        int cost = trial.Players[seat].Crystals - copy.Players[seat].Crystals;
                        followUp = Math.Max(followUp, Score(copy) - .65 * cost);
                    }
                }
                // A pure refill has no immediate combat value. Spend a card
                // on it when the extra crystals enable a known follow-up.
                double refill = trial.UnlocksAction(view, seat) ? 1 : 0;
                double score = Score(trial) + refill;
                // Most candidates spend one action. Discount the extra action
                // unless it wins immediately or changes the combat outcome.
                if (followUp > score)
                    score = Math.Abs(followUp) > 500 || Math.Abs(score) > 500
                        ? followUp : (score + followUp) / 2;
                return new(score, first);
            }

            var options = trial.PendingInput["options"]!.AsArray();
            var best = new Candidate(double.NegativeInfinity);
            if ((bool?)trial.PendingInput["optional"] == true)
            {
                trial.Effects.Respond(null);
                best = new(Score(trial));
            }
            foreach (var option in options)
            {
                var candidate = first == null ? Evaluate(mover, slot, option) : Evaluate(mover, slot, first, option);
                if (candidate.Score > best.Score) best = candidate;
            }
            return best;
        }

        // Only buy a quick action if our best normal move can be followed by a
        // profitable hero skill. Check that one line, without branching on draws.
        private bool WantsInitiative(JsonObject initiative, JsonObject move, double best)
        {
            var player = view["players"]![seat]!;
            if (best > 500 || (bool?)player["quickReady"] == true || (string?)move["t"] == "pass") return false;
            if (move["card"] is { } card && GameMatch.Definitions[Key((int)card)].Quick ||
                move["hero"] is { } hero && GameMatch.Definitions[Key((int)hero)].Active!.Quick) return false;

            GameMatch? Prepare()
            {
                var trial = GameMatch.Trial(view, tower: initiative)!;
                if (move["card"] is { } id) trial.CopyVisible(view, (int)id);
                return trial.Submit(seat, move).Ok && trial.PendingInput == null ? trial : null;
            }
            var prepared = Prepare();
            if (prepared == null || prepared.Players[seat].Crystals == 0) return false;
            foreach (var follow in Skills(prepared.Legal(seat)))
            {
                var trial = Prepare()!;
                if (!trial.Submit(seat, follow).Ok) continue;
                int spent = (int)player["crystals"]! - trial.Players[seat].Crystals;
                if (Score(trial) - spent > best) return true;
            }
            return false;
        }

        public JsonObject Choose(JsonObject legal)
        {
            if (view["pendingInput"] != null)
                return new() { ["t"] = "respond", ["chosen"] = Evaluate().Choice?.DeepClone() };
            if (view["phase"]!.ToString() == "deploy") return Deploy(legal["deploy"]!);
            JsonObject action = new() { ["t"] = "pass" };
            double best = Evaluate().Score;
            if (best > 500 && (int)view["consecutivePasses"]! > 0) return action;
            JsonObject? initiative = null, draw = null;
            foreach (var move in TowerSkills(legal))
            {
                switch ((string?)move["skill"])
                {
                    case "initiative": initiative = move; continue;
                    case "draw": draw = move; continue;
                }
                var trial = GameMatch.Trial(view, tower: move)!;
                int cost = (int)view["players"]![seat]!["crystals"]! - trial.Players[seat].Crystals;
                double score = Score(trial) - cost;
                if (score <= best) continue;
                best = score;
                action = move.DeepClone().AsObject();
            }
            foreach (var skill in Skills(legal))
            {
                int hero = (int)skill["hero"]!;
                var trial = GameMatch.Trial(view, skill: hero, choice: skill["chosen"])!;
                int cost = (int)view["players"]![seat]!["crystals"]! - trial.Players[seat].Crystals;
                double score = Score(trial) - .65 * cost;
                if (score <= best) continue;
                best = score;
                action = skill.DeepClone().AsObject();
            }
            foreach (var play in legal["playCard"]!.AsArray().OfType<JsonObject>())
            {
                if (!(bool)play["legal"]!) continue;
                int card = (int)play["card"]!;
                var definition = GameMatch.Definitions[Key(card)];
                IEnumerable<int> slots = definition.Kind == "spell" ? [0] :
                    play["slots"]!.AsArray().Select(i => (int)i!);
                foreach (int slot in slots)
                {
                    double score = Evaluate(card, slot).Score - .5 + .1 * random.NextDouble();
                    if (score <= best) continue;
                    best = score;
                    action = new() { ["t"] = "play_card", ["card"] = card, ["slot"] = slot };
                }
            }
            // An unknown card is a fallback. Keep a favorable second pass and
            // prefer known plays, including the setup for a quick follow-up.
            if (draw != null && (string?)action["t"] == "pass" && best < 500 &&
                (best < 0 || (int)view["consecutivePasses"]! == 0)) return draw.DeepClone().AsObject();
            return initiative != null && WantsInitiative(initiative, action, best)
                ? initiative.DeepClone().AsObject() : action;
        }
    }
}
