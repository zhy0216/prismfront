using System.Text.Json;

namespace Prismfront;

public sealed partial class GameMatch
{
    private static JsonElement LoadData(string name)
    {
#if GODOT
        return JsonSerializer.Deserialize<JsonElement>(Godot.FileAccess.GetFileAsString($"res://data/{name}.json"));
#else
        using var stream = typeof(GameMatch).Assembly.GetManifestResourceStream($"data/{name}.json")!;
        return JsonSerializer.Deserialize<JsonElement>(stream);
#endif
    }

    private static readonly JsonElement Bundle = LoadData("cards");
    public static JsonElement Cards { get; } = Bundle.GetProperty("cards");
    public static JsonElement Enchantments { get; } = Bundle.GetProperty("enchantments");
    public static JsonElement Presets { get; } = LoadData("presets");
    internal static readonly string[] MixedPresets = [
        "concentrated", "spread", "mixed", "breakthrough", "frostfire",
        "scars", "gale", "bastion", "thunder", "dawn", "convoy", "vesper"
    ];
    internal static readonly string[] ColorPresets = ["red", "green", "blue"];
    internal static readonly string[] PresetNames = [.. MixedPresets, .. ColorPresets];
    public static string BundleId { get; } = Bundle.GetProperty("bundleId").GetString()!;
    public const int RulesVersion = 28;
    public const int HeroCount = 26, HeroesPerDeck = 3, MaxCopies = 3;
    public const int MinKindsPerHero = 7, MaxKindsPerHero = 8;
    public const int CardsPerHero = 10, DeckSize = HeroesPerDeck * CardsPerHero;

    internal static readonly IReadOnlyDictionary<string, CardDefinition> Definitions = Cards.EnumerateObject()
        .ToDictionary(card => card.Name, card => CardCompiler.ReadCard(card.Value));
    internal static readonly IReadOnlyDictionary<string, Enchantment> EnchantmentDefinitions = Enchantments.EnumerateObject()
        .ToDictionary(entry => entry.Name, entry => CardCompiler.ReadEnchantment(entry.Value));
    internal static readonly IReadOnlyDictionary<string, string> HeroColors = Definitions
        .Where(card => card.Value.Kind == "hero").ToDictionary(card => card.Key, card => card.Value.Colors[0]);
    private static readonly Dictionary<string, string> CardOwners = Cards.EnumerateObject()
        .Where(c => c.Value.GetProperty("data").GetProperty("collectible").GetBoolean())
        .ToDictionary(c => c.Name, c => c.Value.GetProperty("data").GetProperty("hero").GetString()!);
    // The editor, gallery and default deck all use the same left-to-right order.
    private static readonly Dictionary<string, string[]> HeroPools = CardOwners.GroupBy(p => p.Value)
        .ToDictionary(g => g.Key, g => g.Select(p => p.Key)
            .OrderBy(id => Definitions[id].Cost)
            .ThenBy(id => id, StringComparer.Ordinal).ToArray());

    // A playable deck's card IDs are the single source of truth for its roster.
    // First appearance (before the shuffle) fixes entity order for replays.
    internal static string[] DeckHeroes(IReadOnlyList<string> deck) =>
        CardValidator.ValidateDeck(deck, CardOwners.GetValueOrDefault, "牌组");

    public static void ValidateDeck(IReadOnlyList<string> deck) => DeckHeroes(deck);

    internal static IReadOnlyList<string> ExclusiveCards(string hero) => HeroPools[hero];

    // Include every card, then double the cheapest cards up to ten.
    internal static IEnumerable<string> DefaultHeroCards(string hero)
    {
        var pool = ExclusiveCards(hero);
        return pool.SelectMany((id, index) => Enumerable.Repeat(id, index < CardsPerHero - pool.Count ? 2 : 1));
    }

    public static string[] BuildDeck(params string[] heroes)
    {
        if (heroes == null || heroes.Length != HeroesPerDeck || heroes.Distinct().Count() != HeroesPerDeck ||
            heroes.Any(id => string.IsNullOrWhiteSpace(id) || !HeroColors.ContainsKey(id)))
            throw new InvalidDataException($"请选择 {HeroesPerDeck} 名不同的英雄");
        var deck = heroes.SelectMany(DefaultHeroCards).ToArray();
        ValidateDeck(deck);
        return deck;
    }
}
