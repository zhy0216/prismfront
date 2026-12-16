using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Prismfront;

// Read the badge from the effect itself, independent of the localized text.
internal sealed record CardSupport(string Faction)
{
    public string ColorName => Faction switch { "red" => "红", "green" => "绿", _ => "蓝" };
    public string Label => ColorName + "援";
    public Color Tint => Card.FactionTint(Faction);
    public string Rule => $"{Label}  ·  己方有{ColorName}色英雄在场时，额外效果生效。";

    public static CardSupport? Read(PlayScript play) =>
        play.Actions.OfType<EffectAction.Support>().FirstOrDefault() is { } support ? new(support.Color) : null;
}

internal readonly record struct CardArt(Texture2D Texture, Rect2 Region);

internal record Card(string Id, string Name, string English, string Kind, string Faction, int Cost,
    int Attack, int Health, int Armor, bool Collectible, bool Quick, string? HeroId,
    string Text, CardArt Thumbnail, CardSupport? Support)
{
    // Only heroes have separate card art. A small portrait never needs to load the scene.
    private readonly Lazy<CardArt>? _scene = Kind == "hero" ? new(() =>
    {
        var texture = GD.Load<Texture2D>($"res://assets/heroes/{Id}.webp") ?? throw new InvalidDataException(Id);
        return new(texture, new(Vector2.Zero, texture.GetSize()));
    }) : null;
    public CardArt Illustration => _scene?.Value ?? Thumbnail;

    public string[] Caption { get; } = CaptionRows(Text, Support);
    public string[] HandCaption { get; } = BalanceRows(Text);

    // These common phrases need no tooltip, but read better on one line.
    private static readonly Regex CaptionPhrase = new(
        @"[敌友]军|[敌友己]方|[一两][名格次]|最左空格|基地|攻击者|恢复|回复|清除|超过|依次|造成");

    // Hand cards and the editor sidebar keep the full wording. Balance two lines
    // without splitting a keyword or stat, or starting with punctuation.
    internal static string[] BalanceRows(string text)
    {
        static int Width(char c) => char.IsAscii(c) ? 1 : 2;
        int total = text.Sum(Width);
        if (total <= 17) return [text];
        var keywords = CardKeywords.Find(text).ToArray();
        var phrases = CaptionPhrase.Matches(text);
        int left = 0, split = 0, best = int.MaxValue;
        for (int i = 1; i < text.Length; i++)
        {
            left += Width(text[i - 1]);
            if (text[i] is '，' or '。' || char.IsAscii(text[i - 1])) continue;
            if (keywords.Any(k => k.Index < i && i < k.Index + k.Word.Length)) continue;
            int score = Math.Abs(2 * left - total);
            if (phrases.Any(p => p.Index < i && i < p.Index + p.Length)) score += 8;
            if (text[i - 1] is '，' or '。') score -= 4;
            if (i >= 2 && text[(i - 2)..i] is "英雄" or "友军" or "敌军" or "小兵") score -= 3;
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
        return BalanceRows(text).Select(row => row.TrimEnd('。', '，')).ToArray();
    }

    public bool Hero => Kind == "hero";
    public bool Spell => Kind == "spell";
    public bool Signature => HeroId != null && GameMatch.SignatureCards[HeroId] == Id;
    public string Type => Hero ? "英雄" : Spell ? "法术" : Collectible ? "小兵" : "衍生小兵";
    public Color Tint => FactionTint(Faction);
    public static Color FactionTint(string faction) => new(faction switch { "red" => "ff805d", "green" => "67ebb1", _ => "7cbdff" });
}

internal sealed record HeroSkill(string Name, string Text, int Cost, int Cooldown)
{
    public string[] Caption { get; } = Card.BalanceRows(Text);
    public string Timing => $"冷却 {Cooldown} 轮";
    public static HeroSkill? Read(JsonElement script, string key) =>
        script.TryGetProperty(key, out var skill) ? new(skill.GetProperty("name").GetString()!,
            skill.GetProperty("text").GetString()!, skill.TryGetProperty("cost", out var cost) ? cost.GetInt32() : 0,
            skill.TryGetProperty("cooldown", out var cooldown) ? cooldown.GetInt32() : 0) : null;
}

internal sealed record HeroProfile(Card Hero, string Theme, Card Partner, string Combo, Card[] Cards, Card[] Tokens,
    HeroSkill? Passive, HeroSkill? Active)
{
    public Card Signature { get; } = Cards.Single(card => card.Signature);
    public int SkillCount => (Passive == null ? 0 : 1) + (Active == null ? 0 : 1);
}

internal sealed class CardLibrary
{
    // Row order. The larger Rising atlases reserve the last of 16 cells.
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
        ["glacier"] = ["B34", "B35"],
        ["rising"] = [
            "HERO_TIGER", "HERO_RIDER", "HERO_BULL", "HERO_KITE", "HERO_LIONESS",
            "HERO_HERBALIST", "HERO_HERON", "HERO_SHELL", "HERO_STAG", "HERO_PANTHER",
            "HERO_ECLIPSE", "HERO_SURF", "HERO_CLOCK", "HERO_TEMPEST", "HERO_WHALE"
        ],
        ["outliers"] = [
            "R36", "R37", "R38", "R43", "R44", "R45", "R50", "R51", "R52",
            "R57", "R58", "R59", "R64", "R65", "R66"
        ],
        ["pact"] = [
            "R39", "R40", "R41", "R46", "R47", "R48", "R53", "R54", "R55",
            "R60", "R61", "R62", "R67", "R68", "R69"
        ],
        ["woodland"] = [
            "G36", "G37", "G38", "G43", "G44", "G45", "G50", "G51", "G52",
            "G57", "G58", "G59", "G64", "G65", "G66"
        ],
        ["orchard"] = [
            "G39", "G40", "G41", "G46", "G47", "G48", "G53", "G54", "G55",
            "G60", "G61", "G62", "G67", "G68", "G69"
        ],
        ["seers"] = [
            "B36", "B37", "B38", "B43", "B44", "B45", "B50", "B51", "B52",
            "B57", "B58", "B59", "B64", "B65", "B66"
        ],
        ["tempest"] = [
            "B39", "B40", "B41", "B46", "B47", "B48", "B53", "B54", "B55",
            "B60", "B61", "B62", "B67", "B68", "B69"
        ],
        ["omens"] = [
            "R42", "R49", "R56", "R63", "R70", "G42", "G49", "G56", "G63",
            "G70", "B42", "B49", "B56", "B63", "B70"
        ]
    };

    public Dictionary<string, Card> All { get; } = new();
    public Dictionary<string, HeroProfile> Heroes { get; } = new();

    public CardLibrary()
    {
        var text = JsonSerializer.Deserialize<Dictionary<string, string>>(
            Godot.FileAccess.GetFileAsString("res://data/descriptions.json"))!;
        foreach (var (atlas, cells) in Atlas)
        {
            var image = GD.Load<Texture2D>($"res://assets/cards/{atlas}.png")
                ?? throw new InvalidDataException(atlas);
            int columns = cells.Length > 4 ? 4 : 2;
            var size = Vector2.One * ((float)image.GetWidth() / columns);
            for (int i = 0; i < cells.Length; i++)
            {
                var id = "PF1_" + cells[i];
                var definition = GameMatch.Definitions[id];
                var data = GameMatch.Cards.GetProperty(id).GetProperty("data");
                var name = data.GetProperty("name");
                var stats = definition.Stats;
                var crop = new Rect2(new Vector2(i % columns, i / columns) * size, size).Grow(-4);
                All.Add(id, new(id, name.GetProperty("zh").GetString()!, name.GetProperty("en").GetString()!,
                    definition.Kind, definition.Colors[0], definition.Cost ?? 0, stats.Attack, stats.Health, stats.Armor,
                    data.GetProperty("collectible").GetBoolean(), definition.Quick,
                    data.TryGetProperty("hero", out var owner) ? owner.GetString() : null, text[id], new(image, crop),
                    CardSupport.Read(definition.Play)));
            }
        }
        if (GameMatch.Cards.EnumerateObject().Count() != All.Count) throw new InvalidDataException("卡图数量与卡表不符");
        foreach (var hero in All.Values.Where(c => c.Hero))
        {
            var card = GameMatch.Cards.GetProperty(hero.Id);
            var data = card.GetProperty("data");
            var script = card.GetProperty("script");
            var pool = GameMatch.ExclusiveCards(hero.Id).Select(Get).ToArray();
            var tokens = pool.Append(hero).SelectMany(c => CardTools.Objects(GameMatch.Cards.GetProperty(c.Id)
                    .GetProperty("script").Deserialize<JsonObject>()))
                .Where(n => (string?)n["op"] == "act.summon").Select(n => Get((string)n["card"]!)).Distinct().ToArray();
            Heroes.Add(hero.Id, new(hero, data.GetProperty("theme").GetString()!,
                Get(data.GetProperty("partner").GetString()!), data.GetProperty("combo").GetString()!, pool, tokens,
                HeroSkill.Read(script, "passive"), HeroSkill.Read(script, "active")));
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
