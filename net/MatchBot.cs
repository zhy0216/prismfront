using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Both strategies see only a player's projection and legal moves.</summary>
internal sealed class MatchBot(string strategy = "greedy", int seed = 1)
{
    private readonly Random _random = new(seed);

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

    // Estimate the next exchange on the two visible rows only. This is a heuristic:
    // no opponent hand, unrevealed picks, deck order or speculative opponent replies.
    private sealed record Unit(int Id, string Key, int Attack, int Health, int Damage,
        int Direction, bool Shield, bool Stunned)
    {
        public Unit? Hit(int amount) => Shield ? this with { Shield = false } :
            amount >= Health ? null : this with { Health = Health - amount, Damage = Damage + amount };
        public Unit Buff(int attack, int hp) => this with { Attack = Attack + attack, Health = Health + hp };
    }

    private sealed class Tactics
    {
        private readonly JsonObject _view;
        private readonly int _seat, _enemyBase, _enemyHp, _hp;
        private readonly Random _random;
        private readonly Unit?[] _ours, _theirs;

        public Tactics(JsonObject view, int seat, Random random)
        {
            _view = view;
            _seat = seat;
            _random = random;
            _enemyBase = (int)view["players"]![1 - seat]!["baseId"]!;
            _enemyHp = Read(_enemyBase).Health;
            _hp = Read((int)view["players"]![seat]!["baseId"]!).Health;
            Unit?[] Row(int side) => view["slots"]![side]!.AsArray().Select(id => id == null ? null : Read((int)id)).ToArray();
            _ours = Row(seat);
            _theirs = Row(1 - seat);
        }

        private JsonNode Entity(int id) => _view["entities"]![id.ToString()]!;
        private Unit Read(int id)
        {
            var e = Entity(id);
            var tags = e["tags"]!;
            var flags = e["flags"]!;
            int damage = (int)e["damage"]!;
            return new(id, (string)e["cardId"]!, (int)tags["atk"]!, (int)tags["health"]! - damage, damage,
                (int)tags["direction"]!, (bool?)flags["divine_shield"] == true, (bool?)flags["stunned"] == true);
        }

        // Credit open lanes and units likely to survive simultaneous strikes. Diagonal
        // attackers can double up, so collect their damage before valuing defenders.
        private static double Defense(Unit?[] row, Unit?[] attackers, int hp, double hpWeight)
        {
            Unit?[] survivors = [.. row];
            for (int i = 0; i < row.Length; ++i)
            {
                if (attackers[i] is not { Stunned: false } attacker) continue;
                int slot = i + attacker.Direction;
                if (row.ElementAtOrDefault(slot) == null) hp -= attacker.Attack;
                else survivors[slot] = survivors[slot]?.Hit(attacker.Attack);
            }
            if (hp <= 0) return -1000;
            double value = hpWeight * hp;
            foreach (var unit in survivors)
                if (unit != null)
                    value += unit.Attack + .65 * unit.Health + (unit.Shield ? 2 : 0)
                        + (unit.Key.StartsWith("PF1_HERO_", StringComparison.Ordinal) ? 2 : 0);
            return value;
        }

        // Race on equal footing, favor blocks when behind. Instant lethal beats
        // any combat prediction, since it leaves no action for the opponent.
        private double Score(Unit?[] us, Unit?[] them, int burn = 0) =>
            burn >= _enemyHp ? 2000 : Defense(us, them, _hp, _hp < _enemyHp ? 1.15 : 1)
                - Defense(them, us, _enemyHp - burn, 1);

        private static int Amount(string key) => GameMatch.Cards.GetProperty(key)
            .GetProperty("script").GetProperty("play")[0].GetProperty("amount").GetInt32();

        private JsonObject Deploy(JsonNode deploy)
        {
            var picks = new JsonArray();
            var hand = _view["zones"]![$"p{_seat}:hand"]!.AsArray().Select(id =>
                GameMatch.Cards.GetProperty(Read((int)id!).Key).GetProperty("data")).ToArray();
            int mana = (int)_view["players"]![_seat]!["crystals"]!;
            double Unlock(Unit hero) => hand.Where(c => c.GetProperty("hero").ValueEquals(hero.Key))
                .Sum(c => c.GetProperty("cost").GetInt32() <= mana ? 1 : .2) + _random.NextDouble() * .1;
            var heroes = deploy["heroes"]!.AsArray().Select(id => Read((int)id!)).OrderByDescending(Unlock);
            foreach (var hero in heroes.Take((int)deploy["required"]!))
            {
                // A hero at the fountain may still have lethal damage and old enchantments.
                var tags = GameMatch.Cards.GetProperty(hero.Key).GetProperty("data").GetProperty("tags");
                var fresh = new Unit(hero.Id, hero.Key, tags.GetProperty("atk").GetInt32(),
                    tags.GetProperty("health").GetInt32(), 0, 0, false, false);
                int slot = Enumerable.Range(0, _ours.Length).Where(i => _ours[i] == null).MaxBy(i =>
                {
                    _ours[i] = fresh;
                    double value = Score(_ours, _theirs) + _random.NextDouble() * .1;
                    _ours[i] = null;
                    return value;
                });
                _ours[slot] = fresh;
                picks.Add(new JsonObject { ["hero"] = hero.Id, ["slot"] = slot });
            }
            return new() { ["t"] = "deploy", ["picks"] = picks };
        }

        private double Summon(Unit unit, int slot)
        {
            Unit?[] us = [.. _ours], them = [.. _theirs];
            us[slot] = unit;
            switch (unit.Key)
            {
                case "PF1_B06":
                    int landing = Array.IndexOf(us, null);
                    if (landing >= 0) (us[slot], us[landing]) = (null, unit);
                    break;
                case "PF1_B08":
                    if (slot > 0 && them[slot - 1] == null) (them[slot], them[slot - 1]) = (null, them[slot]);
                    break;
                case "PF1_B09":
                    if (them[slot] is { } enemy) them[slot] = enemy with { Stunned = true };
                    break;
                case "PF1_G07": us[slot] = unit with { Shield = true }; break;
                case "PF1_G02" or "PF1_G04" or "PF1_G09":
                    foreach (int i in new[] { slot - 1, slot + 1 })
                        if (us.ElementAtOrDefault(i) is { } ally)
                            us[i] = unit.Key == "PF1_G02" ? ally.Buff(0, Math.Min(Amount(unit.Key), ally.Damage)) :
                                ally.Buff(1, unit.Key == "PF1_G04" ? 1 : 0);
                    break;
                case "PF1_R03": them[slot] = them[slot]?.Hit(Amount(unit.Key)); break;
                case "PF1_R04":
                    us[slot] = unit with { Direction = -1 };
                    double left = Score(us, them);
                    us[slot] = unit with { Direction = 1 };
                    return Math.Max(left, Score(us, them));
            }
            return Score(us, them) + (unit.Key is "PF1_B07" or "PF1_B09" or "PF1_B10" ? 3 : 0);
        }

        private readonly record struct Cast(double Score, int First = 0, int Second = 0);

        private IEnumerable<Cast> Spells(string key)
        {
            int draw = (int)_view["zoneCounts"]![$"p{_seat}:deck"]! > 0 ? 3 : 0;
            if (key is "PF1_R08" or "PF1_R09")
                yield return new(Score(_ours, _theirs, Amount(key)), _enemyBase);
            if (key == "PF1_B02") yield return new(Score(_ours, _theirs) + 2 * draw);
            if (key == "PF1_R11") yield return new(Score(_ours, _theirs.Select(u => u?.Hit(Amount(key))).ToArray()));
            for (int i = 0; i < _ours.Length; ++i)
            {
                if (_ours[i] is { } ally && key is "PF1_G10" or "PF1_G12" or "PF1_G11" or "PF1_B01")
                {
                    if (key is "PF1_G10" or "PF1_G12")
                    {
                        Unit?[] us = [.. _ours];
                        us[i] = key == "PF1_G10" ? ally.Buff(2, 2) : ally.Buff(0, Math.Min(Amount(key), ally.Damage) + 2);
                        yield return new(Score(us, _theirs) + (key == "PF1_G12" ? draw : 0), ally.Id);
                        continue;
                    }
                    for (int j = 0; j < _ours.Length; ++j)
                    {
                        if (key == "PF1_G11" && !ally.Stunned && _theirs[j] is { } foe)
                        {
                            Unit?[] them = [.. _theirs];
                            them[j] = foe.Hit(ally.Attack);
                            yield return new(Score(_ours, them), ally.Id, foe.Id);
                        }
                        if (key == "PF1_B01" && i != j && _ours[j] is { } other)
                        {
                            Unit?[] us = [.. _ours];
                            (us[i], us[j]) = (other, ally);
                            yield return new(Score(us, _theirs), ally.Id, other.Id);
                        }
                    }
                }
                if (_theirs[i] is not { } enemy) continue;
                Unit?[] targets = [.. _theirs];
                int bonus = 0;
                switch (key)
                {
                    case "PF1_B03":
                        if (enemy.Stunned) continue;
                        targets[i] = enemy with { Shield = false, Direction = 0 };
                        bonus = draw + (enemy.Key is "PF1_B10" or "PF1_G09" or "PF1_G08" ? 3 : 0);
                        break;
                    case "PF1_B04": targets[i] = enemy with { Stunned = true }; break;
                    case "PF1_B05": targets[i] = null; break;
                    case "PF1_R07" or "PF1_R08" or "PF1_R09" or "PF1_R10":
                        targets[i] = enemy.Hit(Amount(key));
                        break;
                    default: continue;
                }
                if (key is "PF1_B04" or "PF1_R10" && i + 1 < targets.Length && targets[i + 1] == null)
                    (targets[i + 1], targets[i]) = (targets[i], null);
                yield return new(Score(_ours, targets) + bonus, enemy.Id);
            }
        }

        private JsonObject Respond(JsonObject prompt, JsonObject legal)
        {
            if ((int?)prompt["source"] is not int id) return Fallback(_view, legal);
            var unit = Read(id);
            var options = prompt["options"]!.AsArray();
            if (unit.Key == "PF1_R04")
            {
                int slot = (int)Entity(id)["slot"]!;
                _ours[slot] = unit with { Direction = -1 };
                double left = Score(_ours, _theirs);
                _ours[slot] = unit with { Direction = 1 };
                return new() { ["t"] = "respond", ["chosen"] = left > Score(_ours, _theirs) ? "left" : "right" };
            }
            int? first = (int?)prompt["firstTarget"];
            foreach (var cast in Spells(unit.Key).OrderByDescending(c => c.Score))
            {
                if (first != null && first != cast.First) continue;
                int choice = first == null ? cast.First : cast.Second;
                if (options.Any(n => (int?)n == choice)) return new() { ["t"] = "respond", ["chosen"] = choice };
            }
            return Fallback(_view, legal);
        }

        public JsonObject Choose(JsonObject legal)
        {
            if (_view["pendingInput"] is JsonObject prompt) return Respond(prompt, legal);
            if (_view["phase"]!.ToString() == "deploy") return Deploy(legal["deploy"]!);
            JsonObject action = new() { ["t"] = "pass" };
            double best = Score(_ours, _theirs);
            if (best > 500 && (int)_view["consecutivePasses"]! > 0) return action;
            if (legal["shift"] is JsonArray shifts)
                foreach (var move in shifts.OfType<JsonObject>())
                {
                    Unit?[] us = [.. _ours];
                    int from = (int)Entity((int)move["unit"]!)["slot"]!, to = (int)move["slot"]!;
                    (us[from], us[to]) = (null, us[from]);
                    double score = Score(us, _theirs) - 1;
                    if (score <= best) continue;
                    best = score;
                    action = move.DeepClone().AsObject();
                }
            foreach (var play in legal["playCard"]!.AsArray().OfType<JsonObject>())
            {
                if (!(bool)play["legal"]!) continue;
                var unit = Read((int)play["card"]!);
                bool spell = GameMatch.Cards.GetProperty(unit.Key).GetProperty("data").GetProperty("kind").ValueEquals("spell");
                var choices = spell ? Spells(unit.Key).Select(c => (c.Score, Slot: 0)) :
                    play["slots"]!.AsArray().Select(i => (Score: Summon(unit, (int)i!), Slot: (int)i!));
                foreach (var (value, slot) in choices)
                {
                    double score = value - .5 + .1 * _random.NextDouble();
                    if (score <= best) continue;
                    best = score;
                    action = new() { ["t"] = "play_card", ["card"] = unit.Id, ["slot"] = slot };
                }
            }
            return action;
        }
    }
}
