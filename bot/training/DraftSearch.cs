namespace Prismfront.Bot.Training;

// Score always belongs to seat zero. A null learner denotes equal-policy self-play.
internal sealed record DraftGame(string[] First, string[] Second, double Score,
    string FirstTower = GameMatch.DefaultTowerSkill, string SecondTower = GameMatch.DefaultTowerSkill,
    int? Learner = null);

internal static class DraftSearch
{
    // Fit a regularised logistic model on team differences. A hero receives
    // credit relative to its allies and opponents. A separate intercept absorbs
    // first-player advantage. A draw contributes half a win.
    public static Dictionary<string, double> Fit(DraftGame[] games, Dictionary<string, double>? prior)
    {
        var heroes = GameMatch.HeroColors.Keys.Order(StringComparer.Ordinal).ToArray();
        var index = heroes.Index().ToDictionary(x => x.Item, x => x.Index);
        var samples = games.Select(g => (First: g.First.Select(id => index[id]).ToArray(),
            Second: g.Second.Select(id => index[id]).ToArray(), g.Score)).ToArray();
        var rating = new double[heroes.Length];
        var gradient = new double[heroes.Length];
        double intercept = 0;
        for (int step = 0; step < 80; step++)
        {
            double bias = 0;
            Array.Clear(gradient);
            foreach (var (first, second, result) in samples)
            {
                double value = intercept;
                foreach (int i in first) value += rating[i];
                foreach (int i in second) value -= rating[i];
                double residual = result - 1 / (1 + Math.Exp(-value));
                bias += residual;
                foreach (int i in first) gradient[i] += residual;
                foreach (int i in second) gradient[i] -= residual;
            }
            double rate = 3.0 / (samples.Length + 100);
            intercept += rate * bias;
            for (int i = 0; i < rating.Length; i++)
                rating[i] += rate * (gradient[i] - 20 * rating[i]);
        }

        // Keep the learned contribution on the same scale as the existing
        // synergy and colour scores, with some weight on the prior ranking.
        return heroes.ToDictionary(id => id, id =>
        {
            double original = prior?[id] ?? Lineups.Strength(id);
            return Math.Round(Math.Clamp(4 + .25 * (original - 4) + 1.6 * rating[index[id]], 0, 8), 5);
        });
    }
}
