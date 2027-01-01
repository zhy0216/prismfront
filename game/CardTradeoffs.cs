using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed partial class CardValidator
{
    // Compare the bundle being edited, including cards belonging to different heroes.
    // Only reject strict upgrades that can be established from the printed rules.
    private void CheckTradeoffs()
    {
        var pools = cards.Select(entry => entry.Value!.AsObject())
            .Where(card => (bool)card["data"]!["collectible"]!)
            .GroupBy(card => ((string)card["data"]!["colors"]![0]!, (string)card["data"]!["kind"]!));
        foreach (var pool in pools)
        foreach (var better in pool)
        foreach (var worse in pool)
        {
            if (better == worse || !Covers(better, worse) || Covers(worse, better)) continue;
            static string Label(JsonNode card) => $"{card["data"]!["name"]!["zh"]}（{card["id"]}）";
            throw new InvalidDataException($"{worse.GetPath()} · 同色卡 {Label(better)} 完全优于 {Label(worse)}，请为两张牌保留不同优势");
        }
    }

    private static bool CoversStats(JsonNode? a, JsonNode? b) =>
        ((int?)a?["atk"] ?? 0) >= ((int?)b?["atk"] ?? 0) &&
        ((int?)a?["health"] ?? 0) >= ((int?)b?["health"] ?? 0) &&
        ((int?)a?["armor"] ?? 0) >= ((int?)b?["armor"] ?? 0) &&
        ((int?)a?["direction"] ?? 0) == ((int?)b?["direction"] ?? 0);

    private bool Covers(JsonObject candidate, JsonObject baseline)
    {
        var a = candidate["data"]!;
        var b = baseline["data"]!;
        if ((int)a["cost"]! > (int)b["cost"]! || (bool?)b["quick"] == true && (bool?)a["quick"] != true ||
            !CoversStats(a["tags"], b["tags"]) || !JsonNode.DeepEquals(a["flags"], b["flags"])) return false;

        var script = candidate["script"]!;
        var other = baseline["script"]!;
        // A wider choice of targets is useful, but selecting a unit and
        // automatically affecting a group are different ways of playing a card.
        if (!CoversTargets(script["target"], other["target"]) || IsGroupPlay(script) != IsGroupPlay(other) ||
            !JsonNode.DeepEquals(script["triggers"], other["triggers"]) ||
            !JsonNode.DeepEquals(script["auras"], other["auras"]) ||
            !JsonNode.DeepEquals(script["intercepts"], other["intercepts"]) ||
            !JsonNode.DeepEquals(script["chooseOne"], other["chooseOne"])) return false;

        return CoversActions(script["play"]?.AsArray(), other["play"]?.AsArray(), script["target"]);
    }

    private static bool CoversTargets(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b) ||
        (string?)b?["op"] == "sel.filter" && JsonNode.DeepEquals(a, b!["of"]);

    private bool CoversActions(JsonArray? actions, JsonArray? required, JsonNode? target)
    {
        if (actions == null) return required == null;
        // Match each action once, in order. A cost such as self-damage or a
        // sacrifice must never be skipped just because it is an extra action.
        int matched = 0;
        foreach (var action in actions)
        {
            if (required != null && matched < required.Count && CoversAction(action!, required[matched]!, target))
                matched++;
            else if (!IsBonus(action!, target)) return false;
        }
        return matched == (required?.Count ?? 0);
    }

    private static string? Side(JsonNode? selector, JsonNode? target) => (string?)selector?["op"] switch
    {
        "sel.self" or "sel.controller" => "friendly",
        "sel.zone" => (string?)selector["side"],
        "sel.target" => Side(target, null),
        "sel.adjacent" or "sel.filter" or "sel.minus" => Side(selector["of"], target),
        "sel.opposite" when Side(selector["of"], target) == "friendly" => "enemy",
        _ => null
    };

    private bool IsBonus(JsonNode action, JsonNode? target) => (string)action["op"]! switch
    {
        "act.support" => action["do"]!.AsArray().All(a => IsBonus(a!, target)),
        "act.draw" or "act.restore_crystals" => (string?)action["player"]?["op"] == "sel.controller",
        "act.heal" or "act.refresh_skill" => Side(action["target"], target) == "friendly",
        "act.hit" => Side(action["target"], target) == "enemy" && action["amount"] is JsonValue,
        "act.buff" => Side(action["target"], target) == "friendly" &&
            enchantments[(string)action["ench"]!] is { } grant && grant["flags"] == null &&
            CoversStats(grant["mods"], null),
        _ => false
    };

    private bool CoversAction(JsonNode a, JsonNode b, JsonNode? target)
    {
        if (JsonNode.DeepEquals(a, b)) return true;
        if ((string)a["op"]! != (string)b["op"]!) return false;
        if ((string)a["op"]! == "act.support")
            return (string)a["color"]! == (string)b["color"]! &&
                CoversActions(a["do"]!.AsArray(), b["do"]!.AsArray(), target);
        if (!IsBonus(a, target) || !IsBonus(b, target) || !CoversTargets(a["target"], b["target"]))
            return false;
        switch ((string)a["op"]!)
        {
            case "act.draw": return ((int?)a["count"] ?? 1) >= ((int?)b["count"] ?? 1);
            case "act.refresh_skill": return ((int?)a["amount"] ?? int.MaxValue) >= ((int?)b["amount"] ?? int.MaxValue);
            case "act.hit" or "act.heal" or "act.restore_crystals":
                return ((bool?)a["piercing"] ?? false) == ((bool?)b["piercing"] ?? false) &&
                    (int)a["amount"]! >= (int)b["amount"]!;
            case "act.buff":
                var x = enchantments[(string)a["ench"]!]!;
                var y = enchantments[(string)b["ench"]!]!;
                return (bool?)a["includeEntering"] == (bool?)b["includeEntering"] &&
                    (string)x["duration"]! == (string)y["duration"]! &&
                    (bool?)x["inheritOnTransform"] == (bool?)y["inheritOnTransform"] &&
                    (int?)x["retaliation"] == (int?)y["retaliation"] && CoversStats(x["mods"], y["mods"]);
            default: return false;
        }
    }
}
