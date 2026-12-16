using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Read-only card authoring commands. Use -- after Godot's own options.</summary>
public static class CardTools
{
    private const string Cards = "res://data/cards.json";
    private const string Presets = "res://data/presets.json";
    private const string Descriptions = "res://data/descriptions.json";
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly JsonSerializerOptions Pretty = new(Compact) { WriteIndented = true };

    public static void Run(string[] args)
    {
        switch (args)
        {
            case ["ir-print", _, ..]:
                var selected = Select(Read(Cards), Read(Descriptions), args[1..]);
                Godot.GD.Print(selected.ToJsonString(Pretty));
                break;
            case ["ir-diff", var before, var after]:
                Godot.GD.Print(Diff(Read(before), Read(after)));
                break;
            case ["ir-validate", ..] when args.Length <= 4:
                var bundle = Read(args.ElementAtOrDefault(1) ?? Cards);
                var decks = Read(args.ElementAtOrDefault(2) ?? Presets);
                var descriptions = Read(args.ElementAtOrDefault(3) ?? Descriptions);
                CardValidator.Validate(bundle, decks, descriptions);
                Godot.GD.Print($"卡表校验通过 · {bundle["bundleId"]} · {bundle["cards"]!.AsObject().Count} 张卡 · " +
                    $"{bundle["enchantments"]!.AsObject().Count} 种魔咒 · {decks.Count} 套预构筑");
                break;
            default:
                throw new ArgumentException("ir-print <ID>... | ir-diff <旧卡表> <新卡表> | " +
                    "ir-validate [cards.json [presets.json [descriptions.json]]]");
        }
    }

    private static JsonObject Read(string path)
    {
        var json = path.StartsWith("res://") || path.StartsWith("user://")
            ? Godot.FileAccess.GetFileAsString(path) : File.ReadAllText(path);
        try
        {
            return JsonNode.Parse(json, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject
                ?? throw new InvalidDataException($"{path} 顶层必须是 JSON 对象");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{path} 解析失败，{ex.Message}", ex);
        }
    }

    internal static IEnumerable<JsonObject> Objects(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            yield return obj;
            foreach (var child in obj)
                foreach (var item in Objects(child.Value)) yield return item;
        }
        else if (node is JsonArray array)
            foreach (var child in array)
                foreach (var item in Objects(child)) yield return item;
    }

    internal static JsonObject Select(JsonObject bundle, JsonObject descriptions, IEnumerable<string> ids)
    {
        var selected = new JsonObject();
        var attachments = new JsonObject();
        var texts = new JsonObject();
        IEnumerable<string> WithExclusiveCards(string id)
        {
            yield return id;
            if ((string?)bundle["cards"]?[id]?["data"]?["kind"] != "hero") yield break;
            foreach (var (key, entry) in bundle["cards"]!.AsObject())
                if ((string?)entry?["data"]?["hero"] == id) yield return key;
        }
        foreach (var id in ids.SelectMany(WithExclusiveCards).Distinct())
        {
            if (bundle["cards"]?[id] is JsonObject card)
            {
                selected[id] = card.DeepClone();
                texts[id] = descriptions[id]?.DeepClone();
                foreach (var action in Objects(card).Where(n => (string?)n["op"] is "act.buff" or "act.rapid_deploy"))
                {
                    var key = (string)action["ench"]!;
                    attachments[key] = bundle["enchantments"]?[key]?.DeepClone()
                        ?? throw new InvalidDataException($"{id} 引用了不存在的魔咒 {key}");
                }
                foreach (var action in Objects(card).Where(n => (string?)n["op"] is "act.summon" or "act.transform"))
                {
                    var key = (string)action["card"]!;
                    selected[key] = bundle["cards"]?[key]?.DeepClone()
                        ?? throw new InvalidDataException($"{id} 引用了不存在的衍生小兵 {key}");
                    texts[key] = descriptions[key]?.DeepClone();
                }
            }
            else if (bundle["enchantments"]?[id] is JsonObject enchantment)
                attachments[id] = enchantment.DeepClone();
            else throw new ArgumentException($"找不到卡牌或魔咒 {id}");
        }
        return new() { ["cards"] = selected, ["enchantments"] = attachments, ["descriptions"] = texts };
    }

    internal static string Diff(JsonObject before, JsonObject after)
    {
        var lines = new List<string>();
        foreach (var section in new[] { "cards", "enchantments" })
        {
            if (before[section] is not JsonObject oldMap || after[section] is not JsonObject newMap)
                throw new InvalidDataException($"两份卡表均须包含 {section} 对象");
            foreach (var id in oldMap.Select(p => p.Key).Union(newMap.Select(p => p.Key)).Order(StringComparer.Ordinal))
            {
                if (oldMap.TryGetPropertyValue(id, out var previous) && !ValidId(previous, id) ||
                    newMap.TryGetPropertyValue(id, out var current) && !ValidId(current, id))
                    throw new InvalidDataException($"{section}.{id} 条目或 ID 无效");
                if (!oldMap.ContainsKey(id)) lines.Add($"+ {section}.{id}");
                else if (!newMap.ContainsKey(id)) lines.Add($"- {section}.{id}");
                else Compare($"{section}.{id}", oldMap[id], newMap[id]);
            }
        }
        return lines.Count == 0 ? "卡牌与魔咒无变更" : string.Join('\n', lines);

        static bool ValidId(JsonNode? entry, string id) => entry is JsonObject obj && (string?)obj["id"] == id;

        void Compare(string path, JsonNode? oldNode, JsonNode? newNode)
        {
            if (JsonNode.DeepEquals(oldNode, newNode)) return;
            if (oldNode is JsonObject left && newNode is JsonObject right)
            {
                foreach (var key in left.Select(p => p.Key).Union(right.Select(p => p.Key)).Order(StringComparer.Ordinal))
                    Compare($"{path}.{key}", left[key], right[key]);
            }
            else if (oldNode is JsonArray a && newNode is JsonArray b && a.Count == b.Count)
            {
                for (var i = 0; i < a.Count; i++) Compare($"{path}[{i}]", a[i], b[i]);
            }
            else lines.Add($"~ {path}  {oldNode?.ToJsonString(Compact) ?? "∅"} → {newNode?.ToJsonString(Compact) ?? "∅"}");
        }
    }

    internal static string BundleId(JsonObject bundle)
    {
        // The existing PF1 fingerprint hashes compact JSON as UTF-16 code units.
        var content = new JsonObject();
        foreach (var key in new[] { "irVersion", "cards", "enchantments" })
            content[key] = bundle[key]?.DeepClone();
        ulong hash = 0xcbf29ce484222325;
        foreach (var ch in content.ToJsonString(Compact)) hash = unchecked((hash ^ ch) * 0x100000001b3);
        return $"pf1@{hash:x16}";
    }
}
