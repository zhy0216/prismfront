using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prismfront.Bot;

public sealed record BotDeck(string[] Cards, string TowerSkill);

// Keep terminal results and the search budget independent of training.
internal sealed record Weights(double Hand, double Mana, double Attack, double Health, double Armor,
    double Hero, double Reserve, double Tempo, double Danger, double Response)
{
    internal static readonly Weights Original = new(1.7, .6, 1.2, .55, 1.1, 2, 1, 1, .6, .66);

    internal double[] Values => [Hand, Mana, Attack, Health, Armor, Hero, Reserve, Tempo, Danger, Response];

    internal void Validate()
    {
        if (Values.Any(x => !double.IsFinite(x) || x <= 0 || x > 10) || Response > 1)
            throw new InvalidDataException("Invalid evaluation weights.");
    }
}

// Package only a tested profile for the exact rules and card data. A new
// bundle with no profile starts with the original strategy and legal lineups.
internal sealed record BotProfile(int Schema, int Rules, string Bundle, Weights Weights, BotDeck[] Decks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, double>? Draft = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DraftPlan? Selection = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Planning? Planning = null)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        NewLine = "\n",
        WriteIndented = true
    };

    internal static BotProfile Original => new(1, GameMatch.RulesVersion, GameMatch.BundleId,
        Weights.Original, Lineups.Originals());

    internal static BotProfile Current { get; } = Load();

    internal string Fingerprint() =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this, Json)))[..12];

    private static BotProfile Load()
    {
        using var stream = typeof(BotProfile).Assembly.GetManifestResourceStream($"profiles/{GameMatch.BundleId}.json");
        return stream == null ? Original : Read(stream);
    }

    internal static BotProfile Read(Stream stream)
    {
        var result = JsonSerializer.Deserialize<BotProfile>(stream, Json)
            ?? throw new InvalidDataException("Empty bot profile.");
        result.Validate();
        return result;
    }

    internal void Validate()
    {
        if (Schema != 1 || Rules != GameMatch.RulesVersion || Bundle != GameMatch.BundleId)
            throw new InvalidDataException("The bot profile does not match this card bundle or rules version.");
        Weights.Validate();
        Selection?.Validate();
        Planning?.Validate();
        if (Draft != null && (Draft.Count != GameMatch.HeroColors.Count || Draft.Any(pair =>
            !GameMatch.HeroColors.ContainsKey(pair.Key) || !double.IsFinite(pair.Value) || pair.Value is < 0 or > 8)))
            throw new InvalidDataException("Expected one valid draft rating per hero.");
        var rosters = new HashSet<string>(StringComparer.Ordinal);
        var appearances = new Dictionary<string, int>(StringComparer.Ordinal);
        if (Decks.Length != Lineups.Count)
            throw new InvalidDataException("Expected a complete bot deck pool.");
        foreach (var deck in Decks)
        {
            if (deck == null || !GameMatch.TowerCosts.ContainsKey(deck.TowerSkill))
                throw new InvalidDataException("Invalid bot deck or tower skill.");
            string[] heroes = GameMatch.DeckHeroes(deck.Cards);
            if (!rosters.Add(string.Join('/', heroes.Order(StringComparer.Ordinal))))
                throw new InvalidDataException("Bot deck rosters must be distinct.");
            foreach (string hero in heroes)
            {
                appearances[hero] = appearances.GetValueOrDefault(hero) + 1;
                if (appearances[hero] > Lineups.MaxLineupsPerHero)
                    throw new InvalidDataException($"Hero {hero} appears too often in the deck pool.");
            }
        }
    }
}
