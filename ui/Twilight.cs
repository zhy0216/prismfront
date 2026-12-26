using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

// Battle-only drawing primitives. Keep the collection's gilded cards and typography independent.
public partial class Front
{
    private static readonly Color Ally = new("50ebd8"), Foe = new("ff8572"), Cyan = new("89fff5"),
        Bright = new("eaf5ff"), Muted = new("aec4d7"), Slate = new("93adbf"), SlateEdge = new("425d71");
    private enum Glyph
    {
        Eye, Log, Shift, Hand, Deck, Bolt, Close, Plus, Duel, Menu, Crystal, Sword, Heart, Shield, Flare, Arrow,
        Crown, // spans two cells
        TowerShift = 18, Purify, Bounce, Recall, Initiative, Tower, TowerDraw,
        DivineShield, Stun, Silence, Taunt, Feeble, Quickstrike, Hunt, Fleeting, Flame, Lightning, Wellspring
    }
    private Texture2D _icons = null!, _skillIcons = null!;
    private Font _figures = null!;
    private StyleBoxFlat _targetFrame = null!, _aimFrame = null!, _warningFrame = null!, _cardGlow = null!, _cardShadow = null!;

    private void SetupBattleArt()
    {
        _icons = GD.Load<Texture2D>("res://assets/tactics.svg");
        _skillIcons = GD.Load<Texture2D>("res://assets/skills.webp");
        _ribbon = RibbonTexture();
        _figures = new FontVariation { BaseFont = _sans, VariationEmbolden = .85f };
        SetupBattlefield();
        _targetFrame = FrameStyle(new("84fff4"), 3, 9, 15);
        _aimFrame = FrameStyle(new("fff39c"), 3, 9, 17);
        _warningFrame = FrameStyle(Foe, 3, 9, 17);
        _cardGlow = FrameStyle(new("5bf6e6"), 0, 4, 16);
        _cardShadow = FrameStyle(Shadow, 0, 4, 10);
    }

    private static StyleBoxFlat FrameStyle(Color color, int border, int radius, int shadow)
    {
        var style = new StyleBoxFlat
        {
            BorderColor = color, DrawCenter = false,
            ShadowColor = Alpha(color, color == Shadow ? .95f : .3f), ShadowSize = shadow
        };
        style.SetBorderWidthAll(border);
        style.SetCornerRadiusAll(radius);
        return style;
    }

    private static Color Tone(Card c) => new(c.Faction switch { "red" => "ff8558", "green" => "88ec98", _ => "79ccff" });

    private void Icon(Glyph glyph, Vector2 center, float size, Color? tint = null)
    {
        float width = glyph == Glyph.Crown ? 2 : 1;
        DrawTextureRectRegion(_icons, Center(center, new(width * size, size)),
            new((int)glyph * 96, 0, width * 96, 96), tint ?? Colors.White);
    }

    private void Hud(string value, float x, float y, int size, Color color, float width = 0, bool bold = false,
        HorizontalAlignment alignment = HorizontalAlignment.Center)
    {
        var font = bold ? _figures : _sans;
        if (width > 0)
        {
            float length = font.GetStringSize(value, fontSize: size).X;
            if (length > width) size = Math.Max(1, (int)(size * width / length));
        }
        float baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2;
        float span = width > 0 ? width : 1600;
        if (alignment == HorizontalAlignment.Center) x -= span * .5f;
        DrawString(font, new(Mathf.Round(x), Mathf.Round(y + baseline)), value, alignment, span, size, color);
    }

    private void Figure(int value, float x, float y, int size, Color color) =>
        Hud(value.ToString(), x, y, size, color, bold: true);

    private void GradientBar(Rect2 b, Color from, Color to, bool vertical = false, float skew = 0)
    {
        Vector2 across = new(b.Size.X, 0), slant = new(skew, 0);
        DrawPolygon([b.Position + slant, b.Position + across + slant, b.End - slant, b.End - across - slant],
            [from, vertical ? from : to, to, vertical ? to : from]);
    }

    private void Plate(Rect2 box, Color fill, Color edge, float weight = 1)
    {
        if (fill.A > 0) DrawRect(box, fill);
        if (edge.A > 0) DrawRect(box.Grow(-weight / 2), edge, false, weight);
    }

    private void CommandButton(Rect2 box, string label, Action click, bool primary = false, bool enabled = true, int size = 20)
    {
        bool hover = enabled && box.HasPoint(_pointer) && _detail == null;
        var p = box.GetCenter();
        if (primary)
        {
            var a = box.Position;
            var b = box.End;
            Color left = !enabled ? new("304858") : hover ? new("a2fff9") : new("87f2ea");
            Color right = !enabled ? new("203647") : hover ? new("5af5da") : new("40d7c2");
            if (enabled) Glow(p, box.Size.X * 1.65f, box.Size.Y * 2, Alpha(Ally, hover ? .32f : .14f));
            DrawPolygon([a + new Vector2(13, 0), new(b.X, a.Y), b - new Vector2(0, 13),
                b - new Vector2(13, 0), new(a.X, b.Y), a + new Vector2(0, 13)], [left, right, right, right, left, left]);
        }
        else Plate(box, !enabled ? new("112231") : hover ? new("215271") : new("173045"),
            !enabled ? new("364f5d") : hover ? new("92c2d9") : new("6f96a6"));
        Hud(label, p.X, p.Y, size, !enabled ? new("7992a6") : primary ? new("092a32") : Bright, box.Size.X - 16);
        if (enabled) _hits.Add(new(box, click));
    }

    private void EmptySlot(Rect2 box, bool target = false, bool hover = false)
    {
        // Keep empty slots faint so the hero under the cursor stands out.
        bool available = target && DeploymentStage && _selected == 0;
        Plate(box, available ? new("10313e96") : target ? new("104e5596") : new("08162591"),
            available ? new("64d7d37d") : new("acc9de40"));
        Color corner = target ? Cyan : new("cfaf7c9c");
        Vector2 x = Vector2.Right * 13, y = Vector2.Down * 13;
        DrawPolyline([box.Position + x, box.Position, box.Position + y], corner, 2);
        DrawPolyline([box.End - x, box.End, box.End - y], corner, 2);
        if (!target)
        {
            DrawPrimitive([box.Position, box.Position + x * .53f, box.Position + y * .53f], [corner], []);
            DrawPrimitive([box.End, box.End - x * .53f, box.End - y * .53f], [corner], []);
        }
        Icon(Glyph.Plus, box.GetCenter(), 24, target ? Cyan : new("8bb6ce60"));
        if (target && !available) Highlight(box, hover);
    }

    private void Highlight(Rect2 box, bool hover)
    {
        var frame = box.Grow(6);
        DrawStyleBox(hover ? _aimFrame : _targetFrame, frame);
        if (!hover) return;
        float sweep = .5f + .45f * Mathf.Sin(_clock * 4);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var corner = sign < 0 ? frame.Position : frame.End;
            var p = corner - Vector2.Right * (sweep * frame.Size.X * sign);
            Flare(p, Gold, 18, .94f);
            DrawLine(p, p + Vector2.Right * (sign * 12), Ivory, 2, true);
        }
    }

    private static Vector2[] Clipped(Rect2 b, float cut) =>
        [b.Position, new(b.End.X - cut, b.Position.Y), new(b.End.X, b.Position.Y + cut), b.End, new(b.Position.X, b.End.Y)];

    // Clip the upper right corner so the sky shows through.
    private void Painting(CardArt art, Rect2 b, float cut, float brightness = 1)
    {
        var points = Clipped(b, cut);
        var size = art.Texture.GetSize();
        var uv = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            uv[i] = (art.Region.Position + (points[i] - b.Position) / b.Size * art.Region.Size) / size;
        DrawColoredPolygon(points, new Color(brightness, brightness, brightness), uv, art.Texture);
    }

    private void UnitCard(Card card, Rect2 box, JsonNode? unit = null, bool lit = false, bool faded = false,
        Reinforcement? summon = null, Hit? board = null)
    {
        // Staged heroes keep their cooldowns, but DeploymentFace supplies their
        // restored health, armor and any bonus for returning from the fountain.
        var skillState = unit;
        if (unit != null && unit["slot"] == null && DeploymentStage) unit = null;
        float k = box.Size.X / LaneWidth;
        var p = box.Position;
        var hue = Tone(card);
        var edge = card.Hero ? hue : new("b2cfeb54");
        var corners = Clipped(box, 15 * k);
        bool stunned = (bool?)unit?["flags"]?["stunned"] == true;
        DrawStyleBox(_cardShadow, box);
        DrawColoredPolygon(corners, new("182733"));
        var art = new Rect2(p + Vector2.One * k, new(box.Size.X - 2 * k, box.Size.Y * .79f - k));
        Painting(card.Illustration, art, 14 * k, stunned ? .73f : lit ? 1.26f : 1.12f);
        if (stunned) DrawColoredPolygon(Clipped(art, 14 * k), new("29394f4a"));
        float start = p.Y + box.Size.Y * .45f;
        GradientBar(new(art.Position.X, start, art.Size.X, art.End.Y - start), new("06121a00"), new("06101ef7"), true);
        DrawPolyline([.. corners, corners[0]], edge, Math.Max(1, k), true);
        DrawRect(new(p.X, box.End.Y - 3 * k, box.Size.X, 3 * k), hue);
        if (card.Hero) Crown(p, k, hue);
        if (unit != null || summon != null) DrawUnitStatuses(card, box, unit);
        if (card.Hero && !card.IsCopy && skillState != null && Legal["useSkill"] != null)
            UnitSkills(_library.Heroes[card.Id], box, skillState, board);
        Hud(card.Name, box.GetCenter().X, p.Y + box.Size.Y * .696f, Math.Max(1, Mathf.RoundToInt(19 * k)),
            Colors.White, box.Size.X - 6 * k);
        Stats(card, box, unit, summon);
        if (faded) DrawColoredPolygon(corners, Alpha(Ink, .42f));
    }

    private void Crown(Vector2 p, float k, Color hue)
    {
        DrawColoredPolygon([p, p + new Vector2(46, 0) * k, p + new Vector2(39, 26) * k, p + new Vector2(0, 26) * k],
            new("0e1a27bf"));
        Icon(Glyph.Crown, p + new Vector2(22, 13) * k, 23.5f * k);
        Diamond(p + new Vector2(22, 14) * k, 4 * k, hue, new("ffecb3"), 1.5f);
    }

    private static int UnitHealth(Card card, JsonNode? unit) =>
        Math.Max(0, ((int?)unit?["tags"]?["health"] ?? card.Health) - ((int?)unit?["damage"] ?? 0));

    private void Stats(Card card, Rect2 box, JsonNode? unit = null, Reinforcement? summon = null, bool hand = false)
    {
        int atk = summon?.Attack ?? (int?)unit?["tags"]?["atk"] ?? card.Attack;
        int damage = (int?)unit?["damage"] ?? 0;
        int hp = summon?.Health ?? UnitHealth(card, unit);
        int armor = summon?.Armor ?? (int?)unit?["armorLeft"] ?? card.Armor;
        bool shield = armor > 0 || (int?)unit?["tags"]?["armor"] > 0;
        float k = box.Size.X / (hand ? 158 : LaneWidth);
        float y = box.End.Y - (hand ? 20 : 19) * k;
        float inset = box.Size.X * (hand ? .12f : shield ? .06f : .08f);
        float icon = (shield ? 17 : 20) * k;
        int size = Math.Max(1, Mathf.RoundToInt((hand ? 18 : shield ? 20 : 21) * k));
        var text = new Color("fff7e5");
        void Stat(float center, Glyph glyph, int n, Color color)
        {
            float shift = icon * .5f + (shield ? 1 : 2) * k;
            float number = size * (n > 9 ? 1.05f : .56f);
            Icon(glyph, new(center - number * .5f - k, y), icon, n == 0 ? Slate : Colors.White);
            Hud(n.ToString(), center + shift, y, size, color, shield ? 19 * k : 30 * k, true);
        }
        float Width(int n) => icon + 2 * k + size * (n > 9 ? 1.05f : .56f);
        Stat(box.Position.X + inset + Width(atk) / 2, Glyph.Sword, atk, atk > card.Attack ? Cyan : text);
        if (shield) Stat(box.GetCenter().X, Glyph.Shield, armor, armor == 0 ? Slate : text);
        Stat(box.End.X - inset - Width(hp) / 2, Glyph.Heart, hp, damage > 0 ? new("ff9680") : text);
    }
}
