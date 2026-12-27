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
    string Text, CardArt Thumbnail, CardSupport? Support, bool IsCopy = false)
{
    // Only heroes have separate card art. A small portrait never needs to load the scene.
    private readonly Lazy<CardArt>? _scene = Kind == "hero" && !IsCopy ? new(() =>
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
    public bool CopiesSelf => Hero && !IsCopy && GameMatch.Definitions[Id].Active?.Play.Actions is [EffectAction.CopyHero];
    public bool Spell => Kind == "spell";
    public string Type => Hero ? "英雄" : Spell ? "法术" : Collectible ? "小兵" : "衍生小兵";
    public Color Tint => FactionTint(Faction);
    public static Color FactionTint(string faction) => new(faction switch { "red" => "ff805d", "green" => "67ebb1", _ => "7cbdff" });
}

internal sealed record HeroSkill(string Name, string Text, int Cost, int Cooldown, bool IsActive, Rect2 Icon)
{
    // Two heroes per row in skills.webp, passive then active. Keep both
    // cells even for a hero with a single skill so card edits don't shift art.
    private static readonly string[] AtlasHeroes =
    [
        "PF1_HERO_RED", "PF1_HERO_BREACH", "PF1_HERO_TIGER", "PF1_HERO_RIDER", "PF1_HERO_BULL", "PF1_HERO_LIONESS",
        "PF1_HERO_GREEN", "PF1_HERO_DUEL", "PF1_HERO_BRIAR", "PF1_HERO_MOON", "PF1_HERO_SPRING",
        "PF1_HERO_HERBALIST", "PF1_HERO_SHELL", "PF1_HERO_STAG",
        "PF1_HERO_BLUE", "PF1_HERO_STAR", "PF1_HERO_VOID", "PF1_HERO_MIRROR", "PF1_HERO_FROST",
        "PF1_HERO_ECLIPSE", "PF1_HERO_CLOCK", "PF1_HERO_TEMPEST",
        "PF1_HERO_CHARIOT", "PF1_HERO_DRUMMER", "PF1_HERO_FERRY", "PF1_HERO_ORACLE"
    ];

    public string[] Caption { get; } = Card.BalanceRows(Text);
    public string Timing => $"冷却 {Cooldown} 轮";

    public static HeroSkill? Read(JsonElement card, bool active)
    {
        if (!card.GetProperty("script").TryGetProperty(active ? "active" : "passive", out var skill)) return null;
        string hero = card.GetProperty("id").GetString()!;
        int index = Array.IndexOf(AtlasHeroes, hero);
        if (index < 0) throw new InvalidDataException(hero);
        const int side = 160;
        int cell = 2 * index + (active ? 1 : 0);
        var region = new Rect2(cell % 4 * side, cell / 4 * side, side, side).Grow(-4);
        var timing = skill.TryGetProperty("triggers", out var triggers) ? triggers[0] : skill;
        return new(skill.GetProperty("name").GetString()!, skill.GetProperty("text").GetString()!,
            active ? skill.GetProperty("cost").GetInt32() : 0,
            timing.TryGetProperty("cooldown", out var cooldown) ? cooldown.GetInt32() : 0, active, region);
    }
}

internal sealed record HeroProfile(Card Hero, string Theme, Card[] Cards, Card[] Tokens,
    HeroSkill? Passive, HeroSkill? Active)
{
    public HeroSkill[] Skills { get; } = new[] { Passive, Active }.OfType<HeroSkill>().ToArray();
    public int SkillCount => Skills.Length;
}

internal sealed class CardLibrary
{
    // Row order. Null cells preserve the positions of the remaining artwork.
    private static readonly Dictionary<string, string?[]> Atlas = new()
    {
        ["ember"] = ["HERO_RED", "R01", "R02", "R03"],
        ["vanguard"] = [null, null, null, "R07"],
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
        ["khanate"] = [null, null, "HERO_BREACH", null],
        ["council"] = ["HERO_DUEL", "HERO_BRIAR", "HERO_MOON", "HERO_SPRING"],
        ["academy"] = ["HERO_STAR", "HERO_VOID", "HERO_MIRROR", "HERO_FROST"],
        ["flank"] = ["R17", null, null, null],
        ["oath"] = [null, "G18", "G19", "G20"],
        ["thicket"] = ["G21", "G22", "G23", "G24"],
        ["solstice"] = ["G25", "BUD", "B16", "B17"],
        ["archive"] = ["B18", "B19", "B20", "B21"],
        ["winter"] = ["B22", "B23", "B24", "B25"],
        ["cavalry"] = ["R26", "R27", null, null],
        ["breach"] = [null, null, "R32", "R33"],
        ["sunrise"] = [null, null, "G26", "G27"],
        ["briars"] = ["G28", "G29", "G30", "G31"],
        ["verdure"] = ["G32", "G33", "G34", "G35"],
        ["vitality"] = ["G71", "G72", "G73", null],
        ["orrery"] = ["B26", "B27", "B28", "B29"],
        ["undertow"] = ["B30", "B31", "B32", "B33"],
        ["glacier"] = ["B34", "B35"],
        ["echoes"] = ["ECHO", "TREE"],
        ["rising"] = [
            "HERO_TIGER", "HERO_RIDER", "HERO_BULL", null, "HERO_LIONESS",
            "HERO_HERBALIST", null, "HERO_SHELL", "HERO_STAG", null,
            "HERO_ECLIPSE", null, "HERO_CLOCK", "HERO_TEMPEST", null
        ],
        ["outliers"] = [
            "R36", "R37", "R38", "R43", "R44", "R45", "R50", "R51", "R52",
            null, null, null, "R64", "R65", "R66"
        ],
        ["pact"] = [
            "R39", "R40", "R41", "R46", "R47", "R48", "R53", "R54", "R55",
            null, null, null, "R67", "R68", "R69"
        ],
        ["woodland"] = [
            "G36", "G37", "G38", null, null, null, "G50", "G51", "G52",
            "G57", "G58", "G59", null, null, null
        ],
        ["orchard"] = [
            "G39", "G40", "G41", null, null, null, "G53", "G54", "G55",
            "G60", "G61", "G62", null, null, null
        ],
        ["seers"] = [
            "B36", "B37", "B38", null, null, null, "B50", "B51", "B52",
            "B57", "B58", "B59", null, null, null
        ],
        ["tempest"] = [
            "B39", "B40", "B41", null, null, null, "B53", "B54", "B55",
            "B60", "B61", "B62", null, null, null
        ],
        ["omens"] = [
            "R42", "R49", "R56", null, "R70", "G42", null, "G56", "G63",
            null, "B42", null, "B56", "B63", null
        ],
        ["wayfarers"] = ["HERO_CHARIOT", "HERO_DRUMMER", "HERO_FERRY", "HERO_ORACLE"],
        ["outriders"] = ["R71", "R72", "R73", "R74"],
        ["roadfire"] = ["R75", "R76", "R77", "R78"],
        ["warband"] = ["R79", "R80", "R81", "R82"],
        ["sundown"] = ["R83", "R84", "G74", "G75"],
        ["ferrymen"] = ["G76", "G77", "G78", "G79"],
        ["archway"] = ["G80", "B71", "B72", "B73"],
        ["starfall"] = ["B74", "B75", "B76", "B77"]
    };

    public Dictionary<string, Card> All { get; } = new();
    public Dictionary<string, HeroProfile> Heroes { get; } = new();
    private readonly Dictionary<(string Id, bool Dawn, int Attack, int Health, int Armor), Card> _copies = new();

    // Copies share a roster ID, but keep their own portrait and printed stats in every view.
    public Card ForUnit(JsonNode unit)
    {
        var card = Get((string)unit["cardId"]!);
        if (unit["heroCopy"] is not JsonObject copy) return card;
        var stats = copy["stats"]!;
        return CopyFace(card, (int)copy["number"]!, (int)stats["attack"]!, (int)stats["health"]!, (int)stats["armor"]!);
    }

    private Card CopyFace(Card card, int number, int attack, int health, int armor)
    {
        bool dawn = number % 2 == 1;
        var key = (card.Id, dawn, attack, health, armor);
        if (_copies.TryGetValue(key, out var face)) return face;
        var art = card.Illustration;
        string name = card.Name + "·分身";
        if (card.Id == "PF1_HERO_MIRROR")
        {
            var variant = dawn ? "DAWN" : "DUSK";
            var texture = GD.Load<Texture2D>($"res://assets/heroes/{card.Id}_{variant}.webp");
            art = new(texture, new(Vector2.Zero, texture.GetSize()));
            name = dawn ? "使者·晓镜" : "使者·暮镜";
        }
        return _copies[key] = new(card.Id, name, card.English, card.Kind, card.Faction, 0,
            attack, health, armor, false, false, null, "无技能英雄分身。沉默不会令其消失。", art, null, IsCopy: true);
    }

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
                if (cells[i] == null) continue;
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
            var pool = GameMatch.ExclusiveCards(hero.Id).Select(Get).ToArray();
            var tokens = pool.Append(hero).SelectMany(c => CardTools.Objects(GameMatch.Cards.GetProperty(c.Id)
                    .GetProperty("script").Deserialize<JsonObject>()))
                .Where(n => (string?)n["op"] is "act.summon" or "act.transform")
                .Select(n => Get((string)n["card"]!)).Distinct().ToArray();
            if (hero.Id == "PF1_HERO_MIRROR" && hero.CopiesSelf)
                tokens = [CopyFace(hero, 1, hero.Attack, hero.Health, hero.Armor),
                    CopyFace(hero, 2, hero.Attack, hero.Health, hero.Armor)];
            Heroes.Add(hero.Id, new(hero, data.GetProperty("theme").GetString()!, pool, tokens,
                HeroSkill.Read(card, active: false), HeroSkill.Read(card, active: true)));
        }
    }

    // Legacy recordings use synthetic card IDs. Stats always come from the recorded entity.
    public Card Get(string id) => All[id switch
    {
        "GOLDEN_RED_STRIKER" => "PF1_R01",
        "GOLDEN_BLUE_STRIKER" => "PF1_B06",
        "GOLDEN_DIAGONAL" or "GOLDEN_DIAGONAL_NEG" => "PF1_R44",
        "GOLDEN_HERO_BLUE" => "PF1_HERO_BLUE",
        "GOLDEN_HERO_RED" => "PF1_HERO_RED",
        "GOLDEN_THORNS" => "PF1_G06",
        "GOLDEN_BLUE_CARD" => "PF1_B02",
        _ => id
    }];
}
