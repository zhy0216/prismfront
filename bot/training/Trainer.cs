using System.Text.Json;

namespace Prismfront.Bot.Training;

internal sealed class Trainer(Options config, CancellationToken stop)
{
    private readonly Arena _arena = new(config.Workers, stop, config.SampleCache);
    private readonly List<object> _history = [];
    private readonly TrainingReport _report = new();
    private readonly BotProfile _initial = Options.Load(config.From);
    private bool PolicyChanged(BotProfile profile) =>
        profile.Weights != _initial.Weights || profile.Planning != _initial.Planning;

    // Disjoint ranges for training, selection and final validation. Within
    // a round every candidate faces exactly the same scenarios.
    // Even a verify run with the default seed must not replay training's holdout.
    private int Seed(int stage, int round = 0) =>
        config.Seed + (config.Phase == "verify" ? 100_000_000 : 0) + stage * 10_000_000 + round * 10_000;

    private void Save<T>(string name, T value)
    {
        string path = Path.Combine(config.Output, name + ".json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(value, BotProfile.Json) + "\n");
        File.Move(path + ".tmp", path, overwrite: true);
    }

    private void Progress(string stage, Results result, object details)
    {
        Console.WriteLine($"{stage}  W/L/D {result.Wins}/{result.Losses}/{result.Draws}  " +
            $"score={result.Score:P2}  games={_arena.Games}");
        _history.Add(new { stage, result, details });
        Save("report", new { config, _initial.Bundle, _initial.Rules, _arena.Games, stages = _history });
    }

    private Results[] Score<T>(T[] candidates, int pairs, int seed, Func<T, int, int, Duel> duel)
    {
        var batch = candidates.Select(c => Enumerable.Range(0, pairs)
            .Select(i => duel(c, seed + i, i)).ToArray()).ToArray();
        return _arena.Play(batch).Select(Results.Count).ToArray();
    }

    // Compare decisions independently of deck strength. Include both unfamiliar
    // hands and full drafts. Only the referee knows the draws or concealed picks.
    private Duel PolicyMatch(BotProfile candidate, BotProfile rival, int seed, int i)
    {
        var rng = new Random(seed);
        BotDeck? deck = (i % 4) switch
        {
            0 => DeckSearch.Preset(rng),
            1 => _initial.Decks[rng.Next(_initial.Decks.Length)],
            2 => null,
            _ => DeckSearch.RandomDeck(rng)
        };
        return new(seed, candidate, rival, deck, deck);
    }

    private BotProfile Policy()
    {
        var rng = new Random(Seed(1));
        Weights[] elite = [_initial.Weights];
        var finalists = new List<Weights>();
        var rejected = new Dictionary<string, int>();
        bool Eligible(Weights candidate)
        {
            stop.ThrowIfCancellationRequested();
            try { StrategySearch.CheckTactics(_initial with { Weights = candidate }); return true; }
            catch (BotTests.TacticFailure ex)
            {
                rejected[ex.Message] = rejected.GetValueOrDefault(ex.Message) + 1;
                return false;
            }
        }
        for (int round = 0; round < config.Generations; ++round)
        {
            var players = StrategySearch.Breed(rng, elite, config.Population, round, Eligible);
            var scores = Score(players, config.Pairs, Seed(2, round), (candidate, seed, i) =>
                PolicyMatch(_initial with { Weights = candidate },
                    i % 3 == 0 ? _initial : _initial with { Weights = elite[0] }, seed, i));
            int[] order = Enumerable.Range(0, players.Length).OrderByDescending(i => scores[i].Score).ToArray();
            elite = order.Take(Math.Max(2, config.Population / 4)).Select(i => players[i]).ToArray();
            finalists.AddRange(elite.Take(2));
            Progress($"policy/{round + 1}", scores[order[0]], new { seed = Seed(2, round), elite,
                tacticalRejections = new Dictionary<string, int>(rejected) });
        }

        finalists.Add(StrategySearch.Breed(rng, elite, 1, config.Generations, Eligible)[0]);
        var choices = finalists.Distinct().ToArray();
        // Retest the three leaders more extensively before exposing one
        // candidate to the holdout. Keep all their paired playoff games.
        Duel[] Matches(Weights w, int seed, int pairs) => Enumerable.Range(0, pairs)
            .Select(i => PolicyMatch(_initial with { Weights = w }, _initial, seed + i, i)).ToArray();
        var playoff = _arena.Play(choices.Select(w => Matches(w, Seed(3), config.Pairs * 3)).ToArray());
        var top = Enumerable.Range(0, choices.Length).OrderByDescending(i => Results.Count(playoff[i]).Score)
            .Take(3).ToArray();
        Progress("policy/playoff", Results.Count(playoff[top[0]]), new { seed = Seed(3), rejected });
        var extra = _arena.Play(top.Select(i => Matches(choices[i], Seed(3, 1), config.Pairs * 6)).ToArray());
        var winner = top.Select((i, j) => (Weights: choices[i], Result: Results.Count([.. playoff[i], .. extra[j]])))
            .MaxBy(x => x.Result.Score);
        Progress("policy/selection", winner.Result, new { seed = Seed(3, 1), winner.Weights });
        return ValidatePolicy(_initial with { Weights = winner.Weights });
    }

    private bool Validate(string phase, int stage, string[] categories, Func<int, int, Duel> match)
    {
        int seed = Seed(stage);
        var validation = _arena.Play([Enumerable.Range(0, config.Validation).Select(i => match(seed + i, i)).ToArray()])[0];
        var total = Results.Count(validation);
        var groups = validation.Index().GroupBy(x => x.Index % categories.Length)
            .ToDictionary(g => categories[g.Key], g => Results.Count(g.Select(x => x.Item).ToArray()));
        bool promoted = total.Passed && (phase != "policy" || groups.Values.All(g => g.Score >= .45));
        _report.Validation(phase, total, groups, promoted);
        Progress($"{phase}/validation", total, new { seed, groups, promoted });
        return promoted;
    }

    private BotProfile ValidatePolicy(BotProfile candidate)
    {
        Save("policy-candidate", candidate);
        return Validate("policy", 4, ["preset", "ranked", "draft", "custom"],
            (seed, i) => PolicyMatch(candidate, _initial, seed, i)) ? candidate : _initial;
    }

    private BotProfile Value()
    {
        int seed = Seed(18);
        var networks = new List<ValueTraining.FitReport>();
        var model = ValueTraining.Fit(_arena, _initial, seed, config.ValueGames, config.Epochs,
            config.UseHand, config.Lambda, stop, networks.Add);
        var settings = _initial.Planning ?? new Planning();
        var candidate = _initial with
        {
            Weights = _initial.Planning == null ? _initial.Weights with { Response = .93 } : _initial.Weights,
            Planning = settings with { Model = model }
        };
        _history.Add(new { stage = "value/fit", seed, count = config.ValueGames, config.Epochs, config.Lambda,
            featuresPerSeat = model.Active.Size, _arena.ReusedGames, networks });
        try { StrategySearch.CheckTactics(candidate); }
        catch (BotTests.TacticFailure ex)
        {
            Save("policy-candidate", candidate);
            Console.WriteLine($"value/rejected {ex.Message}");
            _history.Add(new { stage = "value/rejected", reason = ex.Message });
            Save("report", new { config, _initial.Bundle, _initial.Rules, _arena.Games, stages = _history });
            return _initial;
        }
        return ValidatePolicy(candidate);
    }

    private BotProfile Decks(BotProfile current)
    {
        var rng = new Random(Seed(5));
        int index = config.TuneDeck - 1;
        var eligible = index < 0 ? null : DeckSearch.Replacement(current.Decks, index);
        BotDeck[] elite = index < 0 ? current.Decks : [current.Decks[index]];
        var finalists = elite.ToList();

        Duel Match(BotDeck candidate, int seed, int i)
        {
            var random = new Random(seed);
            var opponent = (i % 5) switch
            {
                0 or 1 => current.Decks[(i / 5 + i % 5 + seed / 10000) % current.Decks.Length],
                2 => elite[random.Next(elite.Length)],
                3 => DeckSearch.Preset(random),
                _ => DeckSearch.RandomDeck(random)
            };
            return new(seed, current, current, candidate, opponent);
        }

        for (int round = 0; round < config.Generations; ++round)
        {
            var decks = DeckSearch.Breed(rng, elite, config.Population, eligible, current);
            var scores = Score(decks, config.Pairs, Seed(6, round), Match);
            var order = Enumerable.Range(0, decks.Length).OrderByDescending(i => scores[i].Score);
            elite = order.Select(i => decks[i]).DistinctBy(DeckSearch.Roster).Take(current.Decks.Length).ToArray();
            finalists.AddRange(elite);
            Progress($"decks/{round + 1}", scores[order.First()], new { seed = Seed(6, round),
                rosters = elite.Select(DeckSearch.Roster).ToArray() });
        }

        // Retest both the original pool and the generation winners on new games.
        var choices = finalists.Concat(Lineups.Originals()).Where(d => eligible == null || eligible(d))
            .DistinctBy(DeckSearch.Key).ToArray();
        if (choices.Length == 0) throw new InvalidDataException("No eligible replacement for the selected deck.");
        var playoff = Score(choices, config.Pairs * 3, Seed(7), Match);
        if (index >= 0)
        {
            int best = Enumerable.Range(0, choices.Length).MaxBy(i => playoff[i].Score);
            Progress("decks/selection", playoff[best], new { seed = Seed(7), config.TuneDeck });
            return ReplaceDeck(current, index, choices[best]);
        }
        int[] ranking = DeckSearch.SelectPool(choices, playoff);
        var candidate = current with { Decks = ranking.Select(i => choices[i]).ToArray() };
        Progress("decks/selection", playoff[ranking[0]], new { seed = Seed(7),
            scores = ranking.Select(i => playoff[i]).ToArray() });
        return ValidateDecks(current, candidate);
    }

    private BotProfile ReplaceDeck(BotProfile current, int index, BotDeck replacement)
    {
        var candidate = current with { Decks = [.. current.Decks] };
        candidate.Decks[index] = replacement;
        candidate.Validate();
        Save("decks-candidate", candidate);
        string[] label = [$"deck{index + 1}"];
        // A specialised counter to one weak deck is not enough. Test the new
        // lineup by itself against the whole pool on another set of seeds.
        if (!Validate("replacement", 16, label, (seed, _) =>
            new(seed, candidate, current, replacement, current.Decks[index]))) return current;
        return Validate("field", 17, label, (seed, i) =>
            new(seed, candidate, current, replacement, current.Decks[i % current.Decks.Length]))
            ? candidate : current;
    }

    private BotProfile ValidateDecks(BotProfile current, BotProfile candidate)
    {
        candidate.Validate();
        Save("decks-candidate", candidate);
        bool Beats(BotProfile rival, int stage, string phase)
        {
            // Cycle through every pair of rosters before repeating a matchup.
            int n = rival.Decks.Length;
            return Validate(phase, stage, Enumerable.Range(1, n).Select(i => $"deck{i}").ToArray(), (seed, i) =>
                new(seed, candidate, rival, candidate.Decks[i % n], rival.Decks[i / n % n]));
        }
        // First isolate deck quality. If both components improved, check the
        // combined bot against the initial one with a third set of games.
        if (!Beats(current, 8, "decks")) return current;
        if (PolicyChanged(current) && !Beats(_initial, 9, "combined")) return current;
        return candidate;
    }

    private BotProfile Draft(BotProfile current, BotProfile? supplied)
    {
        BotProfile candidate;
        if (supplied != null)
            candidate = current with { Draft = supplied.Draft, Selection = supplied.Selection };
        else
        {
            bool teams = config.Phase == "teams" || current.Selection != null;
            var opponent = config.Opponent == null ? null : Options.Load(config.Opponent);
            var samples = _arena.Explore(current, Seed(11), config.DraftGames, teams, opponent);
            if (teams)
            {
                var selection = TeamTraining.Fit(samples, stop);
                if (current.Selection is { Lookahead: > 0 } prior)
                    selection = selection with { Lookahead = prior.Lookahead, Advantage = prior.Advantage };
                if (opponent?.Selection != null) selection = selection with { RivalPrior = .35 };
                candidate = current with { Selection = selection, Draft = opponent == null ? current.Draft : opponent.Draft };
            }
            else candidate = current with { Draft = DraftSearch.Fit(samples, current.Draft) };
            string stage = teams ? "teams/fit" : "draft/fit";
            Console.WriteLine($"{stage}  samples={samples.Length}  games={_arena.Games}");
            _history.Add(new { stage, seed = Seed(11), count = samples.Length, ratings = candidate.Draft,
                opponent = opponent?.Fingerprint(), practice = samples.Count(s => s.Learner != null) });
        }
        candidate.Validate();
        Save("draft-candidate", candidate);
        bool Beats(BotProfile rival, int stage, string phase) => Validate(phase, stage, ["draft"], (seed, _) =>
            new(seed, candidate, rival, null, null));
        if (!Beats(current, 12, "draft")) return current;
        if (PolicyChanged(current) && !Beats(_initial, 13, "draft-combined")) return current;
        return candidate;
    }

    // Measure how much of the gain carries over beyond the five decks that
    // defined the promotion test. These games never influence search or selection.
    private void CompareOpponents(BotProfile final)
    {
        int seed = Seed(10);
        var before = Enumerable.Range(0, config.Validation).Select(i =>
            new Duel(seed + i, _initial, _initial, _initial.Decks[i % _initial.Decks.Length],
                i % 2 == 0 ? DeckSearch.Preset(i / 2) : DeckSearch.RandomDeck(new Random(seed + i)))).ToArray();
        var after = before.Select((duel, i) =>
            duel with { Challenger = final, Deck = final.Decks[i % final.Decks.Length] }).ToArray();
        var games = _arena.Play([before, after]);
        var groups = new Dictionary<string, object>();
        foreach (int offset in new[] { 0, 1 })
        {
            Results Group(Pair[] pairs) => Results.Count(pairs.Where((_, i) => i % 2 == offset).ToArray());
            var initial = Group(games[0]);
            var updated = Group(games[1]);
            groups[offset == 0 ? "preset" : "custom"] = new { initial, updated };
            _report.Comparison(offset == 0 ? "预构筑" : "随机合法牌组", initial, updated);
        }
        Progress("benchmark", Results.Count(games[1]), new { seed, initial = Results.Count(games[0]), groups });
    }

    public void Run()
    {
        if (config.Lambda < 1 && _initial.Planning?.Model == null)
            throw new ArgumentException("--lambda below 1 requires a starting position model in --from.");
        StrategySearch.CheckTactics(_initial);
        var supplied = config.PolicyFile == null ? null : Options.Load(config.PolicyFile);
        var policy = supplied == null ? null : _initial with { Weights = supplied.Weights, Planning = supplied.Planning };
        if (config.ModelShare is double share)
        {
            if (_initial.Planning?.Model is not { } first || supplied?.Planning?.Model is not { } second)
                throw new InvalidDataException("--model-share requires position models in both --from and --policy.");
            var combined = ValueTraining.Combine(first, second, share);
            policy = _initial with { Planning = _initial.Planning with { Model = combined } };
            _history.Add(new { stage = "value/combine", first = _initial.Fingerprint(), second = supplied.Fingerprint(),
                share, candidate = policy.Fingerprint() });
        }
        var decks = config.DecksFile == null ? null : Options.Load(config.DecksFile).Decks;
        var draft = config.DraftFile == null ? null : Options.Load(config.DraftFile);
        if (draft is { Draft: null, Selection: null })
            throw new InvalidDataException("The supplied profile has no learned draft ratings.");
        if (policy != null) StrategySearch.CheckTactics(policy);
        Directory.CreateDirectory(config.Output);
        Save("initial", _initial);
        Console.WriteLine($"{_initial.Bundle}  {config.Phase}  seed={config.Seed}  workers={config.Workers}");
        var next = config.Phase switch
        {
            "decks" or "draft" or "teams" => _initial,
            "value" => Value(),
            "verify" => policy == null ? _initial : ValidatePolicy(policy),
            _ => Policy()
        };
        if (config.Phase is "all" or "policy" or "value" or "verify") Save("after-policy", next);
        if (decks != null) next = ValidateDecks(next, next with { Decks = decks });
        else if (config.Phase is "all" or "decks") next = Decks(next);
        if (config.Phase == "all" || decks != null) Save("after-decks", next);
        if (draft != null || config.Phase is "all" or "draft" or "teams") next = Draft(next, draft);
        next.Validate();
        if (config.Phase == "verify" && next.Decks != _initial.Decks) CompareOpponents(next);
        stop.ThrowIfCancellationRequested();
        File.WriteAllText(Path.Combine(config.Output, "summary.md"),
            _report.Summary(_initial, next, _arena.Games, config, _arena.ReusedGames));
        Save("profile", next);
        Console.WriteLine($"TRAINING_OK games={_arena.Games} policyChanged={PolicyChanged(next)} " +
            $"decksChanged={next.Decks != _initial.Decks} draftChanged={next.Draft != _initial.Draft || next.Selection != _initial.Selection} " +
            $"profile={next.Fingerprint()} output={config.Output}");
    }
}
