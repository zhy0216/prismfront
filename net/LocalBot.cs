using System.Text.Json;

namespace Prismfront.Bot;

internal static class LocalBot
{
    private static readonly BotProfile Trained = Load();

    private static BotProfile Load()
    {
        var current = BotProfile.Current;
        if (current.Bundle != "pf1@3e634ce2ec776546" || current.Planning?.Model != null) return current;

        // Only local practice uses the previous checkpoint. Ranked play and
        // training still require an exact match for the whole bundle.
        const string source = "pf1@3cc96c64270d4c39";
        using var stream = typeof(BotProfile).Assembly.GetManifestResourceStream($"profiles/{source}.json")
            ?? throw new InvalidDataException("Missing local AI profile.");
        var trained = JsonSerializer.Deserialize<BotProfile>(stream, BotProfile.Json);
        if (trained?.Bundle != source || trained.Fingerprint() != "e4d98d5b8033")
            throw new InvalidDataException("Unexpected local AI profile.");
        var selection = trained.Selection!;
        var tower = selection.Tower!;
        var heroes = DraftPlan.Heroes;
        if (!heroes.Take(22).SequenceEqual(selection.Ratings.Select(r => r.Hero)))
            throw new InvalidDataException("Incompatible order of local AI hero ratings.");
        var additions = heroes.Skip(22).Select((id, index) =>
            new HeroRating(id, 0, 0, 0, new double[22 + index], new double[22 + index], new double[22 + index]));
        var model = trained.Planning!.Model!;
        var adapted = trained with
        {
            Rules = current.Rules,
            Bundle = current.Bundle,
            Draft = heroes.ToDictionary(id => id, id => trained.Draft!.GetValueOrDefault(id, Lineups.Strength(id))),
            Selection = selection with
            {
                Ratings = [.. selection.Ratings, .. additions],
                Tower = tower with { Allies = Extend(tower.Allies), Rivals = Extend(tower.Rivals) }
            },
            Planning = trained.Planning with { Model = new(ExtendModel(model.Active), ExtendModel(model.End)) }
        };
        adapted.Validate();
        return adapted;

        static double[] Extend(double[] values) => [.. values, .. new double[DraftPlan.Heroes.Length - values.Length]];
    }

    // Preserve both seats' old 224-column inputs, leaving only the new
    // identities and readiness coefficients at zero until the next training run.
    private static ValueNetwork ExtendModel(ValueNetwork model)
    {
        static float[] Expand(float[] weights)
        {
            var result = new float[HandFeatures.Size * 2];
            for (int seat = 0; seat < 2; ++seat)
            {
                var source = weights.AsSpan(224 * seat, 224);
                var target = result.AsSpan(HandFeatures.Size * seat, HandFeatures.Size);
                source[..60].CopyTo(target);
                source[60..82].CopyTo(target[PositionFeatures.Ready..]);
                source[82..96].CopyTo(target[PositionFeatures.Priority..]);
                source[96..156].CopyTo(target[PositionFeatures.After..]);
                source[156..160].CopyTo(target[PositionFeatures.Outcome..]);
                source[160..].CopyTo(target[HandFeatures.Before..]);
            }
            return result;
        }
        return model with { Weights = model.Weights.Select(Expand).ToArray() };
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
