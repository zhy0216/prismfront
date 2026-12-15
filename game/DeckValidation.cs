using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed partial class CardValidator
{
    internal static string ReadTowerSkill(JsonNode? skill) => skill == null ? GameMatch.DefaultTowerSkill :
        skill is JsonValue v && v.TryGetValue<string>(out var id) ? GameMatch.DeckTowerSkill(id) :
        throw new InvalidDataException("牌组只能设置一个塔技能");

    internal static string[] ReadDeck(JsonNode? deck) => deck is JsonArray ids
        ? ids.Select(id => id is JsonValue v && v.TryGetValue<string>(out var key) ? key : "").ToArray()
        : throw new InvalidDataException("牌组应为卡牌 ID 数组");

    // Authoring commands may supply a different card bundle from the one in the running game.
    internal static string[] ValidateDeck(IReadOnlyList<string> deck, Func<string, string?> heroFor, string label)
    {
        if (deck == null || deck.Count != GameMatch.DeckSize)
            throw new InvalidDataException($"{label}应为 {GameMatch.DeckSize} 张");
        // GroupBy preserves the first occurrence of each hero in the unshuffled deck.
        var groups = deck.GroupBy(id =>
        {
            var hero = string.IsNullOrWhiteSpace(id) ? null : heroFor(id);
            return hero ?? throw new InvalidDataException($"{label} · 不是可构筑牌 {id}");
        }).ToArray();
        if (groups.Length != GameMatch.HeroesPerDeck)
            throw new InvalidDataException($"{label} · 需要 {GameMatch.HeroesPerDeck} 名不同英雄的专属卡");
        foreach (var group in groups)
        {
            if (group.Count() != GameMatch.CardsPerHero)
                throw new InvalidDataException($"{label} · {group.Key} 需要 {GameMatch.CardsPerHero} 张专属卡");
            foreach (var card in group.GroupBy(id => id))
                if (card.Count() > GameMatch.MaxCopies)
                    throw new InvalidDataException($"{label} · 专属卡 {card.Key} 最多 {GameMatch.MaxCopies} 张");
        }
        return groups.Select(g => g.Key).ToArray();
    }
}
