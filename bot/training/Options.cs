using System.Globalization;

namespace Prismfront.Bot.Training;

internal sealed record Options(int Seed, int Generations, int Population, int Pairs, int Validation, int DraftGames, int TuneDeck,
    int Workers, string Phase, string From, string Output, string? PolicyFile, string? DecksFile, string? DraftFile,
    string? Challenger, int Target, int ValueGames, int Epochs, string? Opponent, bool UseHand, double Lambda,
    double? ModelShare, string? Resume, string? SampleCache)
{
    public const string Help = """
        dotnet run -c Release --project bot/training -- --out DIR [options]
          --phase all|policy|decks|draft  Train all components or select one
          --phase teams                Learn draft pairings, counters, tower and reserve choices
          --opponent FILE              Include a fixed sparring partner in teams training
          --phase value                Learn public position values from self-play
          --value-games 8400           Self-play games for the value model
          --sample-cache DIR           Save or reuse complete self-play batches in value training
          --features auto|hand         Keep the feature set or add the observer's own hand
          --lambda 1                   TD(lambda) on value resumes (0 to 1, 1 uses outcomes only)
          --epochs 8                   Maximum passes over the position samples
          --phase verify               Retest saved candidates with new seeds
          --policy FILE --decks FILE --draft FILE  Supply one or more profiles for verify
          --model-share F              Mix only the value model from --policy into --from (0 < F < 1)
          --phase challenge --challenger FILE  Play both complete modes against --from
          --resume DIR                 Continue an interrupted challenge in a new --out directory
          --target 90                  Required win percentage for each mode in challenge
          --from current|original|FILE Initial profile (default: packaged profile)
          --seed 27001                 First seed; use new seeds for subsequent training
          --generations 4              Generations per phase
          --population 12              Candidates per generation, before deck elites
          --pairs 12                   Swapped-seat training pairs per candidate
          --draft-games 1600           Complete exploration games for draft learning
          --tune-deck N                Replace just deck N (1 to 5) in --phase decks
          --validation 300             Reserved test pairs per phase (minimum 100 to promote)
          --workers N                  Local parallel matches (default: half the CPU cores)
          --check                      Run short offline trainer checks without saving
        """;

    public static Options Parse(string[] args)
    {
        var values = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || !args[i].StartsWith("--") || args[i + 1].StartsWith("--") ||
                !values.TryAdd(args[i], args[i + 1]))
                throw new ArgumentException($"Expected one value for {args[i]}.");
        }
        int Number(string key, int fallback, int min, int max)
        {
            if (!values.Remove(key, out var arg)) return fallback;
            if (int.TryParse(arg, out int value) && value >= min && value <= max) return value;
            throw new ArgumentException($"{key} must be between {min} and {max}.");
        }
        if (!values.Remove("--out", out var output) || string.IsNullOrWhiteSpace(output))
            throw new ArgumentException("Specify a new output directory with --out.");
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new ArgumentException("Use a new directory. Previous training results are preserved.");
        if (!values.Remove("--phase", out string? phase)) phase = "all";
        if (phase is not ("all" or "policy" or "decks" or "draft" or "teams" or "value" or "verify" or "challenge"))
            throw new ArgumentException("Invalid phase.");
        values.Remove("--policy", out var policy);
        values.Remove("--decks", out var decks);
        values.Remove("--draft", out var draft);
        if ((phase == "verify") != (policy != null || decks != null || draft != null))
            throw new ArgumentException("Use --phase verify with --policy, --decks and/or --draft.");
        double? modelShare = null;
        if (values.Remove("--model-share", out var share))
        {
            if (policy == null || !double.TryParse(share, NumberStyles.Float, CultureInfo.InvariantCulture, out double f)
                || !double.IsFinite(f) || f is <= 0 or >= 1)
                throw new ArgumentException("Use --model-share strictly between 0 and 1 with --phase verify --policy FILE.");
            modelShare = f;
        }
        values.Remove("--challenger", out var challenger);
        if ((phase == "challenge") != (challenger != null) || phase != "challenge" && values.ContainsKey("--target"))
            throw new ArgumentException("Use --phase challenge with --challenger and an optional --target.");
        if (values.Remove("--resume", out var resume) && (phase != "challenge" || string.IsNullOrWhiteSpace(resume)))
            throw new ArgumentException("--resume requires a previous challenge directory and --phase challenge.");
        if (phase != "value" && (values.ContainsKey("--value-games") || values.ContainsKey("--epochs")))
            throw new ArgumentException("Use --phase value with --value-games or --epochs.");
        if (values.Remove("--sample-cache", out var cache) && (phase != "value" || string.IsNullOrWhiteSpace(cache)))
            throw new ArgumentException("Use --sample-cache DIR with --phase value.");
        if (values.Remove("--features", out var features) &&
            (phase != "value" || features is not ("auto" or "hand")))
            throw new ArgumentException("Use --features auto or --features hand with --phase value.");
        double lambda = 1;
        if (values.Remove("--lambda", out var trace) &&
            (phase != "value" || !double.TryParse(trace, NumberStyles.Float, CultureInfo.InvariantCulture, out lambda)
                || !double.IsFinite(lambda) || lambda is < 0 or > 1))
            throw new ArgumentException("Use --lambda between 0 and 1 with --phase value.");
        values.Remove("--opponent", out var opponent);
        if (!values.Remove("--from", out string? from)) from = "current";
        var options = new Options(Number("--seed", 27001, 1, 1_000_000_000),
            Number("--generations", 4, 1, 100), Number("--population", 12, 2, 128),
            Number("--pairs", 12, 1, 1000), Number("--validation", 300, 1, 10_000),
            Number("--draft-games", 1600, 1, 100_000), Number("--tune-deck", 0, 1, Lineups.Count),
            Number("--workers", Math.Clamp(Environment.ProcessorCount / 2, 1, 8), 1, 64),
            phase, from, output, policy, decks, draft, challenger, Number("--target", 90, 1, 100),
            Number("--value-games", 8400, 24, 100_000), Number("--epochs", 8, 1, 100), opponent, features == "hand", lambda,
            modelShare, resume, cache);
        if (opponent != null && (phase != "teams" || options.DraftGames < 4))
            throw new ArgumentException("Use --opponent with --phase teams and at least four draft games.");
        if (values.Count > 0) throw new ArgumentException($"Unknown option {values.Keys.First()}.");
        if (options.TuneDeck != 0 && phase != "decks")
            throw new ArgumentException("Use --tune-deck only with --phase decks.");
        return options;
    }

    public static BotProfile Load(string source)
    {
        if (source == "current") return BotProfile.Current;
        if (source == "original") return BotProfile.Original;
        using var stream = File.OpenRead(source);
        return BotProfile.Read(stream);
    }
}
