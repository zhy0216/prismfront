using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront.Bot;

/// <summary>All deck choices are made before seeing the other seat's deck.</summary>
public static class Lineups
{
    // Ten cards per hero in deployment order, with the same copy limits as the editor.
    private static readonly string[][] Decks =
    [
        Deck("R12 R12 R12 R14 R15 R15 R33 R33 R33 R16",   // Breach + Frost: stun and push
             "B25 B25 B25 B22 B22 B09 B09 B09 B34 B35",
             "R17 R17 R17 R26 R26 R26 R27 R27 R01 R01"),
        Deck("R36 R36 R36 R40 R40 R39 R39 R38 R38 R42",   // Tiger + Tempest: pressure wounded targets
             "B57 B57 B57 B61 B61 B62 B62 B62 B59 B59",
             "G28 G28 G28 G03 G03 G10 G10 G11 G19 G19"),
        Deck("G58 G58 G58 G61 G61 G63 G63 G63 G59 G59",   // Stag + Spring: build a wide board
             "G23 G23 G23 G25 G25 G25 G24 G24 G35 G35",
             "B57 B57 B61 B61 B61 B62 B62 B62 B63 B63"),
        Deck("R17 R17 R17 R26 R26 R26 R01 R01 R07 R27",   // Red + Moon: fast units and wolves
             "G14 G14 G15 G15 G17 G17 G17 G32 G32 G32",
             "G23 G23 G23 G25 G25 G25 G24 G24 G34 G34"),
        Deck("R12 R12 R12 R15 R15 R33 R33 R14 R14 R16",   // Red heroes and armor
             "R17 R17 R17 R26 R26 R26 R01 R01 R07 R07",
             "R50 R50 R50 R51 R51 R53 R53 R53 R54 R54")
    ];

    private static string[] Deck(params string[] groups)
    {
        string[] deck = groups.SelectMany(group => group.Split(' ')).Select(id => "PF1_" + id).ToArray();
        GameMatch.ValidateDeck(deck);
        return deck;
    }

    internal static int Count => Decks.Length;
    internal const int MaxLineupsPerHero = 3;

    internal static BotDeck[] Originals() =>
        Decks.Select(deck => new BotDeck([.. deck], GameMatch.DefaultTowerSkill)).ToArray();

    public static BotDeck Pick(Random random)
    {
        var pool = BotProfile.Current.Decks;
        var chosen = pool[random.Next(pool.Length)];
        return chosen with { Cards = [.. chosen.Cards] };
    }

    public static string[] PickDeck(Random random) => Pick(random).Cards;

    // Prefer heroes whose packages work without setup. The second color enables
    // support; a third one makes opening hands much harder to play.
    internal static double Strength(string hero) => hero switch
    {
        "PF1_HERO_FROST" or "PF1_HERO_TEMPEST" or "PF1_HERO_SPRING" => 5,
        "PF1_HERO_BREACH" or "PF1_HERO_TIGER" or "PF1_HERO_MOON" or "PF1_HERO_DUEL" => 4.6,
        "PF1_HERO_RED" or "PF1_HERO_BULL" or "PF1_HERO_RIDER" or "PF1_HERO_LIONESS" => 4.3,
        "PF1_HERO_GREEN" or "PF1_HERO_BRIAR" or "PF1_HERO_STAG" or "PF1_HERO_ECLIPSE" => 3.9,
        "PF1_HERO_CHARIOT" or "PF1_HERO_ORACLE" => 4.3,
        "PF1_HERO_DRUMMER" or "PF1_HERO_FERRY" => 3.9,
        _ => 3.3
    };

    internal static double Pair(string a, string b)
    {
        static bool Has(string hero, string partner) => (hero, GameMatch.HeroColors[partner]) switch
        {
            ("PF1_HERO_BREACH" or "PF1_HERO_STAG" or "PF1_HERO_CHARIOT" or "PF1_HERO_DRUMMER", "blue") => true,
            ("PF1_HERO_DUEL" or "PF1_HERO_MOON" or "PF1_HERO_TEMPEST" or "PF1_HERO_FERRY" or "PF1_HERO_ORACLE", "red") => true,
            ("PF1_HERO_RED" or "PF1_HERO_FROST", "green") => true,
            _ => false
        };
        if (a == "PF1_HERO_SPRING" && b is "PF1_HERO_STAG" or "PF1_HERO_MOON" ||
            b == "PF1_HERO_SPRING" && a is "PF1_HERO_STAG" or "PF1_HERO_MOON") return 1.4;
        return (Has(a, b) ? .65 : 0) + (Has(b, a) ? .65 : 0);
    }

    internal static JsonObject Draft(JsonObject view, JsonObject legal, Random random,
        IReadOnlyDictionary<string, double>? ratings)
    {
        int seat = (int)legal["player"]!;
        var picks = view["draft"]!["picks"]![seat]!.AsArray().Select(n => (string)n!).ToArray();
        if (legal["draftSetup"] == null)
        {
            var colors = picks.Select(id => GameMatch.HeroColors[id]).ToHashSet();
            var best = legal["draft"]!.AsArray().Select(n => (string)n!).MaxBy(id =>
                (ratings?[id] ?? Strength(id)) + picks.Sum(other => Pair(id, other)) + random.NextDouble() * .35
                - (colors.Count == 2 && !colors.Contains(GameMatch.HeroColors[id]) ? 1.1 : 0));
            return new() { ["t"] = "draft", ["hero"] = best };
        }

        double Opening(string id)
        {
            var hero = GameMatch.Definitions[id];
            return hero.Stats.Attack + .4 * hero.Stats.Health + .8 * hero.Stats.Armor + Strength(id);
        }
        var reserve = picks.MinBy(last =>
        {
            var first = picks.Where(id => id != last).ToArray();
            bool locked = first.All(id => GameMatch.HeroColors[id] != GameMatch.HeroColors[last]);
            return Opening(last) - Pair(first[0], first[1]) + (locked ? 3 : 0);
        });
        string[] order = [.. picks.Where(id => id != reserve), reserve!];
        return new()
        {
            ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(order),
            ["towerSkill"] = GameMatch.DefaultTowerSkill
        };
    }
}
