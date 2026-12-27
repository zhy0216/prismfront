using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Prismfront.Bot;

// Store each matchup once. In row i, element j refers to the earlier
// hero j. Counters are signed from the perspective of the hero in row i.
internal sealed record HeroRating(string Hero, double Strength, double Rival, double Reserve,
    double[] Partners, double[] Counters, double[] Opening);

// A nonnegative margin keeps the default tower. Both arrays follow Ratings.
internal sealed record TowerChoice(string Alternative, double Bias, double[] Allies, double[] Rivals);

internal sealed record DraftPlan(string TowerSkill, HeroRating[] Ratings, double Mono, double Rainbow,
    double OffColor, double RivalWeight = 1, double RivalPrior = 1,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TowerChoice? Tower = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Lookahead = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Advantage = 0)
{
    // Append expansion heroes together so earlier matchup rows keep their indices.
    internal static readonly string[] Heroes = GameMatch.HeroColors.Keys
        .OrderBy(id => GameMatch.Cards.GetProperty(id).GetProperty("set").GetString() == "greyroad")
        .ThenBy(id => id, StringComparer.Ordinal).ToArray();
    private static readonly int[] Colors = Heroes.Select(hero =>
        Array.IndexOf(GameMatch.ColorPresets, GameMatch.HeroColors[hero])).ToArray();
    private static readonly int[][] Pools = GameMatch.ColorPresets.Index()
        .Select(group => Enumerable.Range(0, Heroes.Length).Where(h => Colors[h] == group.Index).ToArray()).ToArray();
    private static readonly double[][] Synergy = Heroes.Select(a => Heroes.Select(b => Lineups.Pair(a, b)).ToArray()).ToArray();

    internal void Validate()
    {
        static bool Valid(double x) => double.IsFinite(x) && Math.Abs(x) <= 8;
        static bool Row(double[]? values, int length) => values?.Length == length && values.All(Valid);
        if (TowerSkill == null || !GameMatch.TowerCosts.ContainsKey(TowerSkill) || Ratings?.Length != Heroes.Length ||
            Heroes.Length > 64 || Pools.Any(group => group.Length < 6) ||
            !Valid(Mono) || !Valid(Rainbow) || !Valid(OffColor) || RivalWeight is < 0 or > 2 ||
            !Valid(RivalWeight) || RivalPrior is < 0 or > 1 || !Valid(RivalPrior))
            throw new InvalidDataException("Invalid team draft parameters.");
        if (Tower is { } tower && (tower.Alternative == null || !GameMatch.TowerCosts.ContainsKey(tower.Alternative) ||
            TowerSkill == tower.Alternative || !Valid(tower.Bias) ||
            !Row(tower.Allies, Heroes.Length) || !Row(tower.Rivals, Heroes.Length)))
            throw new InvalidDataException("Invalid tower choice parameters.");
        if (Lookahead is < 0 or > 96 || !Valid(Advantage) || (Lookahead == 0 && Advantage != 0))
            throw new InvalidDataException("Invalid draft search parameters.");
        foreach (var (i, row) in Ratings.Index())
            if (row == null || row.Hero != Heroes[i] || !Valid(row.Strength) || !Valid(row.Reserve) ||
                !Valid(row.Rival) || !Row(row.Partners, i) || !Row(row.Counters, i) || !Row(row.Opening, i))
                throw new InvalidDataException($"Invalid draft ratings for {Heroes[i]}.");
    }

    private readonly record struct Team(int A, int B, int C, int Count, int ColorsUsed, ulong Picks)
    {
        public Team Add(int h) => new(Count == 0 ? h : A, Count == 1 ? h : B, Count == 2 ? h : C,
            Count + 1, ColorsUsed | 1 << Colors[h], Picks | 1UL << h);

        public static Team Read(JsonNode picks)
        {
            Team result = default;
            foreach (var node in picks.AsArray()) result = result.Add(Array.IndexOf(Heroes, (string)node!));
            return result;
        }
    }

    private double Pair(int a, int b) => Ratings[Math.Max(a, b)].Partners[Math.Min(a, b)];
    private double Counter(int a, int b) => a > b ? Ratings[a].Counters[b] : -Ratings[b].Counters[a];
    private double Matchup(int hero, Team enemy) =>
        (enemy.Count > 0 ? Counter(hero, enemy.A) : 0) + (enemy.Count > 1 ? Counter(hero, enemy.B) : 0) +
        (enemy.Count > 2 ? Counter(hero, enemy.C) : 0);

    private double Opening(int reserve, int a, int b) =>
        Ratings[reserve].Reserve + Ratings[Math.Max(a, b)].Opening[Math.Min(a, b)] +
        (Colors[a] == Colors[b] && Colors[a] != Colors[reserve] ? OffColor : 0);

    private string[] Order(Team team)
    {
        int[] ids = [team.A, team.B, team.C];
        int last = Enumerable.Range(0, 3).MaxBy(i => Opening(ids[i], ids[(i + 1) % 3], ids[(i + 2) % 3]));
        return [Heroes[ids[(last + 1) % 3]], Heroes[ids[(last + 2) % 3]], Heroes[ids[last]]];
    }

    // Compare several random rosters when proposing a constructed deck.
    // The arena still has to test the actual cards against the whole field.
    internal string[] Propose(Random random)
    {
        int[] pool = Enumerable.Range(0, Heroes.Length).ToArray();
        Team best = default;
        double high = double.NegativeInfinity;
        for (int i = 0; i < 16; ++i)
        {
            random.Shuffle(pool);
            var team = new Team().Add(pool[0]).Add(pool[1]).Add(pool[2]);
            double score = Strength(team, false);
            if (score > high) { high = score; best = team; }
        }
        return Order(best);
    }

    private double Strength(Team team, bool rival)
    {
        double Rating(int i) => rival ? Ratings[i].Rival : Ratings[i].Strength;
        var (a, b, c, count, colors, _) = team;
        if (count == 0) return 0;
        if (count == 1) return Rating(a);
        double score = Rating(a) + Rating(b) + Pair(a, b);
        if (count == 2) return score + (Colors[a] == Colors[b] ? .12 : 0);
        double opening = Math.Max(Opening(a, b, c), Math.Max(Opening(b, a, c), Opening(c, a, b)));
        return score + Rating(c) + Pair(a, c) + Pair(b, c) + opening +
            (int.PopCount(colors) switch { 1 => Mono, 3 => Rainbow, _ => 0 });
    }

    // Sample only from the public roster. An opening offer and its replacement
    // are both unavailable to later rounds, even if the hero was not picked.
    private static int Draw(int color, ref ulong used, Random random)
    {
        int selected = -1, seen = 0;
        foreach (int h in Pools[color])
            if ((used & 1UL << h) == 0 && random.Next(++seen) == 0) selected = h;
        if (selected < 0) throw new InvalidOperationException("Exhausted a draft color.");
        used |= 1UL << selected;
        return selected;
    }

    private int Select(Team us, Team them, bool rival, ReadOnlySpan<int> offers,
        IReadOnlyDictionary<string, double>? prior, Random random)
    {
        int pick = offers[0];
        double best = double.NegativeInfinity;
        foreach (int h in offers)
        {
            double score;
            if (rival)
            {
                // Blend the usual single-hero preferences with the strength of the whole team.
                double preference = (prior?[Heroes[h]] ?? Lineups.Strength(Heroes[h])) + random.NextDouble() * .35 +
                    (them.Count > 0 ? Synergy[h][them.A] : 0) + (them.Count > 1 ? Synergy[h][them.B] : 0);
                if (int.PopCount(them.ColorsUsed) == 2 && (them.ColorsUsed & 1 << Colors[h]) == 0) preference -= 1.1;
                score = RivalPrior * preference + (1 - RivalPrior) * 3 * (Strength(them.Add(h), true) + Matchup(h, us));
            }
            else
            {
                var team = us.Add(h);
                score = Strength(team, false) + Matchup(h, them);
                if (us.Count == them.Count)
                {
                    double bestReply = 0;
                    foreach (int other in offers)
                        if (other != h) bestReply = Math.Max(bestReply,
                            Strength(them.Add(other), true) - Strength(them, true) + Matchup(other, team));
                    score -= .8 * bestReply;
                }
            }
            if (score > best) { best = score; pick = h; }
        }
        return pick;
    }

    private double Complete(Team us, Team them, int pick, bool openLater, ReadOnlySpan<int> current,
        IReadOnlyDictionary<string, double>? prior, Random random)
    {
        Span<int> offers = stackalloc int[current.Length];
        current.CopyTo(offers);
        ulong used = us.Picks | them.Picks;
        foreach (int h in offers) used |= 1UL << h;
        us = us.Add(pick);
        if (us.Count > them.Count)
        {
            offers[Colors[pick]] = Draw(Colors[pick], ref used, random);
            them = them.Add(Select(us, them, true, offers, prior, random));
        }
        while (us.Count < 3)
        {
            for (int i = 0; i < offers.Length; ++i) offers[i] = Draw(i, ref used, random);
            int first = Select(us, them, !openLater, offers, prior, random);
            if (openLater) us = us.Add(first);
            else them = them.Add(first);
            offers[Colors[first]] = Draw(Colors[first], ref used, random);
            int second = Select(us, them, openLater, offers, prior, random);
            if (openLater) them = them.Add(second);
            else us = us.Add(second);
        }
        double margin = Strength(us, false) - RivalWeight * Strength(them, true) +
            Matchup(us.A, them) + Matchup(us.B, them) + Matchup(us.C, them);
        return Math.Tanh(margin / 2);
    }

    private string DecideTower(Team us, Team them)
    {
        if (Tower == null) return TowerSkill;
        static double Score(Team team, double[] ratings) => ratings[team.A] + ratings[team.B] + ratings[team.C];
        double margin = Tower.Bias + Score(us, Tower.Allies) + Score(them, Tower.Rivals);
        return margin >= 0 ? TowerSkill : Tower.Alternative;
    }

    // At each future offer compare all three choices before committing.
    // Each candidate sees identical local sampling streams. Neither future
    // offers nor the opponent's setup come from the live game.
    private sealed class DraftTree(DraftPlan plan, bool openLater, IReadOnlyDictionary<string, double>? prior,
        CancellationToken stop)
    {
        private readonly Dictionary<ulong, double> _ours = [], _theirs = [];

        private double Payoff(Team us, Team them)
        {
            if (!_ours.TryGetValue(us.Picks, out double a)) _ours[us.Picks] = a = plan.Strength(us, false);
            if (!_theirs.TryGetValue(them.Picks, out double b)) _theirs[them.Picks] = b = plan.Strength(them, true);
            double margin = a - plan.RivalWeight * b +
                plan.Matchup(us.A, them) + plan.Matchup(us.B, them) + plan.Matchup(us.C, them);
            return Math.Tanh((margin + plan.Advantage) / 2);
        }

        private double Follow(Team us, Team them, ulong used, ReadOnlySpan<int> offered, int pick, int seed, bool root)
        {
            us = us.Add(pick);
            if (them.Count == 3) return Payoff(us, them);
            int samples = root ? plan.Lookahead : us.Count == 3 ? 4 : 5;
            double sum = 0;
            Span<int> row = stackalloc int[offered.Length];
            for (int i = 0; i < samples; ++i)
            {
                stop.ThrowIfCancellationRequested();
                int key = unchecked(seed * 741103597 + i * 36493 + 95783);
                var random = new Random(key);
                ulong seen = used;
                var enemy = them;
                if (us.Count > enemy.Count)
                {
                    offered.CopyTo(row);
                    row[Colors[pick]] = Draw(Colors[pick], ref seen, random);
                    enemy = enemy.Add(plan.Select(us, enemy, true, row, prior, random));
                }
                if (us.Count == 3)
                {
                    sum += Payoff(us, enemy);
                    continue;
                }
                for (int color = 0; color < row.Length; ++color) row[color] = Draw(color, ref seen, random);
                if (!openLater)
                {
                    int first = plan.Select(us, enemy, true, row, prior, random);
                    enemy = enemy.Add(first);
                    row[Colors[first]] = Draw(Colors[first], ref seen, random);
                }
                double best = double.NegativeInfinity;
                foreach (int hero in row) best = Math.Max(best, Follow(us, enemy, seen, row, hero, key, false));
                sum += best;
            }
            return sum / samples;
        }

        internal int Pick(Team us, Team them, ReadOnlySpan<int> offers)
        {
            ulong used = us.Picks | them.Picks;
            foreach (int h in offers) used |= 1UL << h;
            int best = offers[0];
            double high = double.NegativeInfinity;
            foreach (int h in offers)
            {
                double value = Follow(us, them, used, offers, h, 37657, true);
                if (value > high) { best = h; high = value; }
            }
            return best;
        }
    }

    internal JsonObject Choose(JsonObject view, JsonObject legal, IReadOnlyDictionary<string, double>? prior,
        CancellationToken cancellation)
    {
        int seat = (int)legal["player"]!;
        var picks = view["draft"]!["picks"]!;
        var us = Team.Read(picks[seat]!);
        var them = Team.Read(picks[1 - seat]!);
        if (legal["draftSetup"] != null)
        {
            var order = Order(us);
            return new()
            {
                ["t"] = "draft_setup", ["towerSkill"] = DecideTower(us, them),
                ["heroes"] = new JsonArray(order[0], order[1], order[2])
            };
        }

        Span<int> offers = stackalloc int[Pools.Length];
        foreach (var node in legal["draft"]!.AsArray())
        {
            int h = Array.IndexOf(Heroes, (string)node!);
            offers[Colors[h]] = h;
        }
        // The second player opens both remaining rounds. Give every candidate
        // the same draws from a local generator independent of the game seed.
        bool openLater = (int)view["initiative"]! != seat;
        if (Lookahead > 0)
        {
            var tree = new DraftTree(this, openLater, prior, cancellation);
            return new() { ["t"] = "draft", ["hero"] = Heroes[tree.Pick(us, them, offers)] };
        }
        int samples = them.Count == 3 ? 1 : 96;
        double best = double.NegativeInfinity;
        int choice = offers[0];
        foreach (int hero in offers)
        {
            double score = 0;
            for (int i = 0; i < samples; ++i)
            {
                cancellation.ThrowIfCancellationRequested();
                score += Complete(us, them, hero, openLater, offers, prior, new Random(37657 + i * 65537));
            }
            if (score > best) { best = score; choice = hero; }
        }
        return new() { ["t"] = "draft", ["hero"] = Heroes[choice] };
    }
}
