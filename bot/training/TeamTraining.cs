namespace Prismfront.Bot.Training;

// A regularised logistic regression on differences between the two lineups.
// Fitting the opening and the reserve separately from hero identity lets the
// bot learn that a strong hero may still be worth leaving for round two.
internal static class TeamTraining
{
    private sealed class Feature(double penalty)
    {
        private readonly List<(int Game, int Sign)> _games = [];
        private int _squares;
        public double Weight { get; private set; }
        public void Add(int game, int sign)
        {
            // Several heroes can share a color, and both teams can have the
            // same trait. Accumulate the signed count before computing curvature.
            if (_games.Count > 0 && _games[^1].Game == game)
            {
                int previous = _games[^1].Sign;
                _squares -= previous * previous;
                sign += previous;
                _games[^1] = (game, sign);
            }
            else _games.Add((game, sign));
            _squares += sign * sign;
        }

        public double Update(DraftGame[] games, double[] predictions)
        {
            double gradient = -penalty * Weight;
            foreach (var (game, sign) in _games)
                gradient += sign * (games[game].Score - 1 / (1 + Math.Exp(-predictions[game])));
            // Each observation contributes at most 1/4 to the curvature.
            double step = gradient / (penalty + .25 * _squares);
            Weight += step;
            foreach (var (game, sign) in _games) predictions[game] += step * sign;
            return Math.Abs(step);
        }
    }

    public static DraftPlan Fit(DraftGame[] games, CancellationToken stop)
    {
        var heroes = DraftPlan.Heroes;
        var index = heroes.Index().ToDictionary(p => p.Item, p => p.Index);
        var features = new List<Feature>();
        Feature Single(double penalty)
        {
            var column = new Feature(penalty);
            features.Add(column);
            return column;
        }
        Feature[] Row(double penalty) => heroes.Select(_ => Single(penalty)).ToArray();
        Feature[][] Pairs(double penalty) => heroes.Index().Select(p =>
            Enumerable.Range(0, p.Index).Select(_ => Single(penalty)).ToArray()).ToArray();

        var first = Single(1);
        var mono = Single(10);
        var rainbow = Single(8);
        var off = Single(7);
        var strength = Row(13);
        var reserve = Row(38);
        var pair = Pairs(24);
        var opening = Pairs(52);
        var counter = Pairs(45);
        var tower = new[] { "shift", "purify" }.ToDictionary(t => t, _ =>
            (Bias: Single(6), Bonus: Row(65), Against: Row(65)));
        var colors = heroes.Select(h => GameMatch.HeroColors[h]).ToArray();
        // An intercept accounts for the gap between the two policies. The
        // regularised adjustments borrow strength from the shared hero ratings.
        var advantage = Single(1);
        var roles = new[] { true, false }.ToDictionary(learner => learner, _ =>
            (Hero: Row(24), Color: colors.Distinct().ToDictionary(color => color, _ => Single(26))));
        var preference = tower.Keys.ToDictionary(skill => skill, _ => Single(8));
        void Record(int game, int seat, int[] team, int[] rivals, string skill)
        {
            int sign = seat == 0 ? 1 : -1;
            var learner = games[game].Learner;
            if (tower.TryGetValue(skill, out var effect))
            {
                effect.Bias.Add(game, sign);
                if (learner == seat) preference[skill].Add(game, sign);
                foreach (int hero in rivals) effect.Against[hero].Add(game, sign);
            }
            foreach (int hero in team)
            {
                strength[hero].Add(game, sign);
                effect.Bonus?[hero].Add(game, sign);
                if (learner != null)
                {
                    var role = roles[learner == seat];
                    role.Hero[hero].Add(game, sign);
                    role.Color[colors[hero]].Add(game, sign);
                }
                foreach (int other in team)
                    if (hero > other) pair[hero][other].Add(game, sign);
            }
            int a = team[0], b = team[1], c = team[2];
            reserve[c].Add(game, sign);
            opening[Math.Max(a, b)][Math.Min(a, b)].Add(game, sign);
            if (colors[a] == colors[b])
                (colors[a] == colors[c] ? mono : off).Add(game, sign);
            else if (colors[a] != colors[c] && colors[b] != colors[c]) rainbow.Add(game, sign);
        }
        foreach (var (i, sample) in games.Index())
        {
            stop.ThrowIfCancellationRequested();
            var a = sample.First.Select(h => index[h]).ToArray();
            var b = sample.Second.Select(h => index[h]).ToArray();
            first.Add(i, 1);
            if (sample.Learner is int seat) advantage.Add(i, seat == 0 ? 1 : -1);
            Record(i, 0, a, b, sample.FirstTower);
            Record(i, 1, b, a, sample.SecondTower);
            foreach (int x in a)
                foreach (int y in b)
                    counter[Math.Max(x, y)][Math.Min(x, y)].Add(i, x > y ? 1 : -1);
        }
        var predictions = new double[games.Length];
        for (int pass = 0; pass < 100; ++pass)
        {
            stop.ThrowIfCancellationRequested();
            if (features.Max(f => f.Update(games, predictions)) < 1e-7) break;
        }
        static double Round(double value) => Math.Round(value, 6);
        static double[] Scores(Feature[] row, double shrink) => row.Select(f => Round(shrink * f.Weight)).ToArray();
        double Bias(string name) => tower[name].Bias.Weight + preference[name].Weight;
        string skill = tower.Keys.MaxBy(Bias)!;
        string other = tower.Keys.Single(name => name != skill);
        double[] Difference(Feature[] left, Feature[] right) =>
            left.Zip(right, (a, b) => Round(a.Weight - b.Weight)).ToArray();
        var choice = new TowerChoice(other, Round(Bias(skill) - Bias(other)),
            Difference(tower[skill].Bonus, tower[other].Bonus),
            Difference(tower[skill].Against, tower[other].Against));
        string rivalSkill = games.Where(g => g.Learner != null)
            .Select(g => g.Learner == 0 ? g.SecondTower : g.FirstTower)
            .CountBy(t => t).OrderByDescending(pair => pair.Value).Select(pair => pair.Key)
            .FirstOrDefault(GameMatch.DefaultTowerSkill);
        double Value(int i, bool learner)
        {
            var role = roles[learner];
            double bonus = tower.TryGetValue(learner ? skill : rivalSkill, out var t) ? t.Bonus[i].Weight : 0;
            return Round(strength[i].Weight + .65 * bonus + role.Hero[i].Weight + role.Color[colors[i]].Weight);
        }
        var ratings = heroes.Index().Select(p => new HeroRating(p.Item,
            Value(p.Index, true), Value(p.Index, false), Round(reserve[p.Index].Weight),
            Scores(pair[p.Index], .72), Scores(counter[p.Index], .72), Scores(opening[p.Index], .8))).ToArray();
        return new(skill, ratings, Round(mono.Weight), Round(rainbow.Weight), Round(off.Weight), Tower: choice);
    }
}
