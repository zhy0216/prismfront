using Godot;
using System.Text.Json;

namespace Prismfront;

internal record Card(string Id, string Name, string English, string Kind, string Faction, int Cost,
    int Attack, int Health, int Armor, bool Collectible, bool Quick, bool Breakthrough,
    string Text, Texture2D Art, Rect2 Region)
{
    public bool Hero => Kind == "hero";
    public bool Spell => Kind == "spell";
    public string Type => Hero ? "承光者" : Spell ? "法术" : Collectible ? "随从" : "衍生随从";
    public Color Tint => new(Faction switch { "red" => "ff805d", "green" => "67ebb1", _ => "7cbdff" });
}

internal sealed class CardLibrary
{
    // Atlas quadrants are ordered left-to-right, then top-to-bottom.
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
        ["rally"] = ["R16", "G16", "G17", "B15"]
    };

    public Dictionary<string, Card> All { get; } = new();

    public CardLibrary()
    {
        var text = JsonSerializer.Deserialize<Dictionary<string, string>>(
            Godot.FileAccess.GetFileAsString("res://data/descriptions.json"))!;
        foreach (var (atlas, quadrants) in Atlas)
        {
            var image = GD.Load<Texture2D>($"res://assets/cards/{atlas}.png")
                ?? throw new InvalidDataException(atlas);
            var size = image.GetSize() * 0.5f;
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
                    card.GetProperty("set").ValueEquals("breakthrough"), text[id], image, crop));
            }
        }
        if (GameMatch.Cards.EnumerateObject().Count() != All.Count) throw new InvalidDataException("卡图数量与卡表不符");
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
