namespace Prismfront.Bot.Training;

// A regularised logistic regression on differences between the two lineups.
// Fitting the opening and the reserve separately from hero identity lets the
// bot learn that a strong hero may still be worth leaving for round two.
internal static class TeamTraining
{
    private sealed class Feature(double penalty)
    {
        private readonly List<(int Game, int Sign)> _games = [];
        public double Weight { get; private set; }
        public void Add(int game, int sign) => _games.Add((game, sign));

        public double Update(DraftGame[] games, double[] predictions)
        {
            double gradient = -penalty * Weight;
            foreach (var (game, sign) in _games)
                gradient += sign * (games[game].Score - 1 / (1 + Math.Exp(-predictions[game])));
            // Each observation contributes at most 1/4 to the curvature.
            double step = gradient / (penalty + .25 * _games.Count);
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
        var tower = new[] { "shift", "purify" }.ToDictionary(t => t, _ => (Bias: Single(6), Bonus: Row(65)));
        var colors = heroes.Select(h => GameMatch.HeroColors[h]).ToArray();
        void Record(int game, int sign, int[] team, string skill)
        {
            tower[skill].Bias.Add(game, sign);
            foreach (int hero in team)
            {
                strength[hero].Add(game, sign);
                tower[skill].Bonus[hero].Add(game, sign);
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
            Record(i, 1, a, sample.FirstTower);
            Record(i, -1, b, sample.SecondTower);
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
        string skill = tower.MaxBy(t => t.Value.Bias.Weight).Key;
        double Value(int i, string t) => Round(strength[i].Weight + .65 * tower[t].Bonus[i].Weight);
        var ratings = heroes.Index().Select(p => new HeroRating(p.Item,
            Value(p.Index, skill), Value(p.Index, "shift"), Round(reserve[p.Index].Weight),
            Scores(pair[p.Index], .72), Scores(counter[p.Index], .72), Scores(opening[p.Index], .8))).ToArray();
        return new(skill, ratings, Round(mono.Weight), Round(rainbow.Weight), Round(off.Weight));
    }
}
