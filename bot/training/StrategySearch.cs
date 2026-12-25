namespace Prismfront.Bot.Training;

internal static class StrategySearch
{
    // Use the geometric mean of the best players as the centre of the next
    // generation. Multiplicative noise can move small and large terms alike.
    public static Weights[] Breed(Random rng, Weights[] parents, int count, int generation,
        Func<Weights, bool>? eligible = null)
    {
        var baseline = Weights.Original.Values;
        var logs = parents.Select(w => w.Values.Select(x => Math.Log(x)).ToArray()).ToArray();
        var centre = baseline.Select((_, i) => logs.Average(v => v[i])).ToArray();
        double scale = .55 / Math.Sqrt(1 + generation * .45);
        Weights Sample(double[] noise, int sign)
        {
            var x = new double[centre.Length];
            for (int j = 0; j < x.Length; j++)
            {
                double value = Math.Exp(centre[j] + sign * scale * noise[j]);
                x[j] = Math.Round(Math.Clamp(value, baseline[j] * .2,
                    j == x.Length - 1 ? .98 : baseline[j] * 4), 5);
            }
            return new(x[0], x[1], x[2], x[3], x[4], x[5], x[6], x[7], x[8], x[9]);
        }

        var noise = new double[baseline.Length];
        var population = new List<Weights>();
        void Offer(Weights value)
        {
            if (!population.Contains(value) && (eligible == null || eligible(value))) population.Add(value);
        }
        if (generation > 0) Offer(Sample(noise, 0));
        // A failed tactic costs a few positions instead of a full tournament.
        // Bound retries in case a future rule set rejects most mutations.
        for (int tries = 0; tries < count * 10 && population.Count < count; ++tries)
        {
            for (int j = 0; j < noise.Length; ++j)
                noise[j] = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            Offer(Sample(noise, 1));
            if (population.Count < count) Offer(Sample(noise, -1));
        }
        return population.Count > 0 ? population.ToArray() : parents;
    }

    public static void CheckTactics(BotProfile profile)
    {
        profile.Validate();
        BotTests.Run((view, legal, seed) => new RankedBot(seed, profile).Choose(view, legal));
        RankedBotScenarios.Run(profile);
    }
}
