using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

// Read the badge from the effect itself, independent of the localized text.
internal sealed record CardSupport(string Faction)
{
    public string ColorName => Faction switch { "red" => "红", "green" => "绿", _ => "蓝" };
    public string Label => ColorName + "援";
    public Color Tint => Card.FactionTint(Faction);
    public string Rule => $"{Label}  ·  己方有{ColorName}色英雄在场时，额外效果生效。";

    public static CardSupport? Read(JsonElement script)
    {
        if (script.TryGetProperty("play", out var play))
            foreach (var action in play.EnumerateArray())
                if (action.GetProperty("op").ValueEquals("act.support"))
                    return new(action.GetProperty("color").GetString()!);
        return null;
    }
}

internal record Card(string Id, string Name, string English, string Kind, string Faction, int Cost,
    int Attack, int Health, int Armor, bool Collectible, bool Quick, string? HeroId,
    string Text, Texture2D Art, Rect2 Region, CardSupport? Support)
{
    public string[] Caption { get; } = CaptionRows(Text, Support);
    public string[] HandCaption { get; } = BalanceRows(Text);

    // Hand cards and the editor sidebar keep the full wording. Balance two lines
    // without splitting a stat such as +1/+1 or starting with punctuation.
    internal static string[] BalanceRows(string text)
    {
        static int Width(char c) => char.IsAscii(c) ? 1 : 2;
        int total = text.Sum(Width);
        if (total <= 17) return [text];
        int left = 0, split = 0, best = int.MaxValue;
        for (int i = 1; i < text.Length; i++)
        {
            left += Width(text[i - 1]);
            if (text[i] is '，' or '。' || char.IsAscii(text[i - 1])) continue;
            int score = Math.Abs(2 * left - total);
            if (text[i - 1] is '，' or '。') score -= 4;
            if (i >= 2 && text[(i - 2)..i] is "英雄" or "友军" or "敌军") score -= 3;
            if (score >= best) continue;
            best = score;
            split = i;
        }
        return split == 0 ? [text] : [text[..split], text[split..]];
    }

    // Keep support on its own tinted line. Longer base effects get two lines.
    private static string[] CaptionRows(string text, CardSupport? support)
    {
        text = text.TrimEnd('。');
        if (support != null && text.LastIndexOf("。" + support.Label, StringComparison.Ordinal) is > 0 and int marker)
            return [.. BalanceRows(text[..marker]), text[(marker + 1)..]];
        if (text.Length <= 10) return [text];
        string[] endings = ["，", "。", "选择", "消灭", "随从时", "移至", "单位", "攻击者", "基地", "随从",
            "友军", "敌军", "最左空格", "时", "获得", "召唤"];
        int split = (text.Length + 1) / 2;
        foreach (var word in endings)
        {
            int limit = Math.Min(text.Length - 3, word is "，" or "。" ? 12 : 10);
            int index = text.AsSpan(0, limit).LastIndexOf(word);
            if (index < 0 || text.Length - index - word.Length > 10) continue;
            split = index + word.Length;
            break;
        }
        return [text[..split].TrimEnd('。', '，'), text[split..]];
    }

    public bool Hero => Kind == "hero";
    public bool Spell => Kind == "spell";
    public bool Signature => HeroId != null && GameMatch.SignatureCards[HeroId] == Id;
    public string Type => Hero ? "承光者" : Spell ? "法术" : Collectible ? "随从" : "衍生随从";
    public Color Tint => FactionTint(Faction);
    public static Color FactionTint(string faction) => new(faction switch { "red" => "ff805d", "green" => "67ebb1", _ => "7cbdff" });
}

internal sealed record HeroSkill(string Name, string Text, int Cost, int Cooldown)
{
    public string[] Caption { get; } = Card.BalanceRows(Text);
    public string Timing => $"冷却 {Cooldown} 轮";
    public static HeroSkill Read(JsonElement skill) => new(skill.GetProperty("name").GetString()!,
        skill.GetProperty("text").GetString()!, skill.TryGetProperty("cost", out var cost) ? cost.GetInt32() : 0,
        skill.TryGetProperty("cooldown", out var cooldown) ? cooldown.GetInt32() : 0);
}

internal sealed record HeroProfile(Card Hero, string Theme, Card Partner, string Combo, Card[] Cards, Card[] Tokens,
    HeroSkill Passive, HeroSkill Active)
{
    public Card Signature { get; } = Cards.Single(card => card.Signature);
}

internal sealed class CardLibrary
{
    // Each atlas has two columns of square paintings, read in row order.
    private static readonly Dictionary<string, string[]> Atlas = new()
    {
        ["ember"] = ["HERO_RED", "R01", "R02", "R03"],
        ["vanguard"] = ["R04", "R05", "R06", "R07"],
        ["fire"] = ["R08", "R09", "R10", "R11"],
        ["grove"] = ["HERO_GREEN", "G01", "G02", "G03"],
        ["wilds"] = ["G04", "G05", "G06", "G07"],
        ["bloom"] = ["G08", "G09", "G10", "G11"],
        ["tide"] = ["HERO_BLUE", "B01", "B02", "B03"],
        ["void"] = ["B04", "B05", "B06", "B07"],
        ["frost"] = ["B08", "B09", "B10", "G12"],
        ["stampede"] = ["R12", "R13", "R14", "R15"],
        ["moonwood"] = ["G13", "G14", "G15", "WOLF"],
        ["reflections"] = ["B11", "B12", "B13", "B14"],
        ["rally"] = ["R16", "G16", "G17", "B15"],
        ["khanate"] = ["HERO_FALCON", "HERO_FORGE", "HERO_BREACH", "HERO_SUN"],
        ["council"] = ["HERO_DUEL", "HERO_BRIAR", "HERO_MOON", "HERO_SPRING"],
        ["academy"] = ["HERO_STAR", "HERO_VOID", "HERO_MIRROR", "HERO_FROST"],
        ["flank"] = ["R17", "R18", "R19", "R20"],
        ["caldera"] = ["R21", "R22", "R23", "R24"],
        ["oath"] = ["R25", "G18", "G19", "G20"],
        ["thicket"] = ["G21", "G22", "G23", "G24"],
        ["solstice"] = ["G25", "BUD", "B16", "B17"],
        ["archive"] = ["B18", "B19", "B20", "B21"],
        ["winter"] = ["B22", "B23", "B24", "B25"],
        ["cavalry"] = ["R26", "R27", "R28", "R29"],
        ["breach"] = ["R30", "R31", "R32", "R33"],
        ["sunrise"] = ["R34", "R35", "G26", "G27"],
        ["briars"] = ["G28", "G29", "G30", "G31"],
        ["verdure"] = ["G32", "G33", "G34", "G35"],
        ["orrery"] = ["B26", "B27", "B28", "B29"],
        ["undertow"] = ["B30", "B31", "B32", "B33"],
        ["glacier"] = ["B34", "B35"]
    };

    public Dictionary<string, Card> All { get; } = new();
    public Dictionary<string, HeroProfile> Heroes { get; } = new();

    public CardLibrary()
    {
        var text = JsonSerializer.Deserialize<Dictionary<string, string>>(
            Godot.FileAccess.GetFileAsString("res://data/descriptions.json"))!;
        foreach (var (atlas, quadrants) in Atlas)
        {
            var image = GD.Load<Texture2D>($"res://assets/cards/{atlas}.png")
                ?? throw new InvalidDataException(atlas);
            var size = Vector2.One * (image.GetWidth() * .5f);
            for (int i = 0; i < quadrants.Length; i++)
            {
                var id = "PF1_" + quadrants[i];
                var card = GameMatch.Cards.GetProperty(id);
                var data = card.GetProperty("data");
                var name = data.GetProperty("name");
                int Stat(string key) => data.TryGetProperty("tags", out var tags) && tags.TryGetProperty(key, out var stat)
                    ? stat.GetInt32() : 0;
                var crop = new Rect2(new Vector2(i % 2, i / 2) * size, size).Grow(-4);
                All.Add(id, new(id, name.GetProperty("zh").GetString()!, name.GetProperty("en").GetString()!,
                    data.GetProperty("kind").GetString()!, data.GetProperty("colors")[0].GetString()!,
                    data.TryGetProperty("cost", out var cost) ? cost.GetInt32() : 0,
                    Stat("atk"), Stat("health"), Stat("armor"), data.GetProperty("collectible").GetBoolean(),
                    data.TryGetProperty("quick", out var quick) && quick.GetBoolean(),
                    data.TryGetProperty("hero", out var owner) ? owner.GetString() : null, text[id], image, crop,
                    CardSupport.Read(card.GetProperty("script"))));
            }
        }
        if (GameMatch.Cards.EnumerateObject().Count() != All.Count) throw new InvalidDataException("卡图数量与卡表不符");
        foreach (var hero in All.Values.Where(c => c.Hero))
        {
            var data = GameMatch.Cards.GetProperty(hero.Id).GetProperty("data");
            var pool = GameMatch.ExclusiveCards(hero.Id).Select(Get).ToArray();
            var tokens = pool.Append(hero).SelectMany(c => CardTools.Objects(GameMatch.Cards.GetProperty(c.Id)
                    .GetProperty("script").Deserialize<JsonObject>()))
                .Where(n => (string?)n["op"] == "act.summon").Select(n => Get((string)n["card"]!)).Distinct().ToArray();
            Heroes.Add(hero.Id, new(hero, data.GetProperty("theme").GetString()!,
                Get(data.GetProperty("partner").GetString()!), data.GetProperty("combo").GetString()!, pool, tokens,
                HeroSkill.Read(GameMatch.Cards.GetProperty(hero.Id).GetProperty("script").GetProperty("passive")),
                HeroSkill.Read(GameMatch.ActiveSkills[hero.Id])));
        }
    }

    // Legacy recordings use synthetic card IDs. Stats always come from the recorded entity.
    public Card Get(string id) => All[id switch
    {
        "GOLDEN_RED_STRIKER" => "PF1_R01",
        "GOLDEN_BLUE_STRIKER" => "PF1_B06",
        "GOLDEN_DIAGONAL" or "GOLDEN_DIAGONAL_NEG" => "PF1_R04",
        "GOLDEN_HERO_BLUE" => "PF1_HERO_BLUE",
        "GOLDEN_HERO_RED" => "PF1_HERO_RED",
        "GOLDEN_THORNS" => "PF1_G06",
        "GOLDEN_BLUE_CARD" => "PF1_B02",
        _ => id
    }];
}
