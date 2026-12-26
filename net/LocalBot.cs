using System.Text.Json;

namespace Prismfront.Bot;

internal static class LocalBot
{
    private static readonly BotProfile Trained = Load();

    private static BotProfile Load()
    {
        var current = BotProfile.Current;
        if (current.Bundle is not ("pf1@23c2fff941d0c9a8" or "pf1@4be9bd498badcb02") ||
            current.Planning?.Model != null) return current;

        // Both balance updates kept all card IDs, heroes and model inputs.
        // Ranked play and training still require an exact match.
        const string source = "pf1@3cc96c64270d4c39";
        using var stream = typeof(BotProfile).Assembly.GetManifestResourceStream($"profiles/{source}.json")
            ?? throw new InvalidDataException("Missing local AI profile.");
        var trained = JsonSerializer.Deserialize<BotProfile>(stream, BotProfile.Json);
        if (trained?.Bundle != source || trained.Fingerprint() != "e4d98d5b8033")
            throw new InvalidDataException("Unexpected local AI profile.");
        var adapted = trained with { Bundle = current.Bundle };
        adapted.Validate();
        return adapted;
    }

    internal static BotProfile Profile(BotDifficulty difficulty) => difficulty switch
    {
        BotDifficulty.Easy => Trained with
        {
            Planning = Trained.Planning is { } plan ? plan with { Blend = .2, Continuation = null } : null,
            Selection = null
        },
        BotDifficulty.Medium => Trained with
        {
            Planning = Trained.Planning is { } plan ? plan with { Blend = .45, Continuation = null } : null,
            Selection = Trained.Selection is { } draft ? draft with { Lookahead = 0, Advantage = 0 } : null
        },
        BotDifficulty.Insane => Trained,
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
    };

    internal static RankedBot Create(int seed, BotDifficulty difficulty) => difficulty switch
    {
        BotDifficulty.Easy => new(seed, Profile(difficulty), depth: 0),
        BotDifficulty.Medium => new(seed, Profile(difficulty), depth: 1),
        _ => new(seed, Profile(difficulty))
    };
}
