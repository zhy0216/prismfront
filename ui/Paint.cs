using Godot;

namespace Prismfront;

// All layout and input use the same 1600 x 900 logical canvas. The viewport
// performs the final scale, keeping the board and each animation in sync.
public partial class Front
{
    private static readonly Rect2 ScreenRect = new(0, 0, 1600, 900);
    private static readonly Color Ink = new("061320"), Gold = new("e0b775"), Ivory = new("fff0cc"),
        Mist = new("b4c6ca"), Aqua = new("7dece6"), Shadow = new("020814"), Coral = new("ff947d"),
        Steel = new("aedfff");
    private Font _serif = null!, _sans = null!;
    private Texture2D _world = null!, _glow = null!;
    private static Color Alpha(Color color, float a) => new(color, Mathf.Clamp(a, 0, 1));
    private static float Clamp(float t) => Mathf.Clamp(t, 0, 1);
    private static float Ease(float t) => 1 - Mathf.Pow(1 - Clamp(t), 3);
    private static Rect2 Center(Vector2 c, Vector2 size) => new(c - size / 2, size);
    private static Rect2 Offset(Rect2 box, float x, float y) => new(box.Position + new Vector2(x, y), box.Size);
    private static Rect2 ScaleAt(Rect2 box, float ratio) => Center(box.GetCenter(), box.Size * ratio);

    private void SetupArt()
    {
        _serif = GD.Load<Font>("res://assets/fonts/Serif-Bold.otf");
        _sans = GD.Load<Font>("res://assets/fonts/Sans-Regular.otf");
        _world = GD.Load<Texture2D>("res://assets/citadel.png");
        _menuArt = GD.Load<Texture2D>("res://assets/menu.svg");
        SetupBattleArt();
        _glow = new GradientTexture2D
        {
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new(0.5f, 0.5f),
            FillTo = new(1, .5f),
            Gradient = new Gradient
            {
                Offsets = [0, .25f, 1],
                Colors = [Colors.White, Alpha(Colors.White, .45f), Alpha(Colors.White, 0)]
            }
        };
    }

    private void Glow(Vector2 center, float width, float height, Color color) =>
        DrawTextureRect(_glow, Center(center, new(width, height)), false, color);

    private void Text(string value, float x, float y, int size, Color color, bool title = true, float width = 0)
    {
        Font font = title ? _serif : _sans;
        if (width > 0)
        {
            float length = font.GetStringSize(value, fontSize: size).X;
            if (length > width) size = (int)(size * width / length);
        }
        float baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2;
        Vector2 p = new(Mathf.Round(x - 800), Mathf.Round(y + baseline));
        if (title) DrawString(font, p + Vector2.Down * 2, value, HorizontalAlignment.Center, 1600, size, Alpha(Shadow, .8f * color.A));
        DrawString(font, p, value, HorizontalAlignment.Center, 1600, size, color);
    }

    private static Vector2[] Corners(Rect2 b, float cut)
    {
        var (x, y) = (b.Position.X, b.Position.Y);
        var (r, u) = (b.End.X, b.End.Y);
        return [new(x + cut, y), new(r - cut, y), new(r, y + cut), new(r, u - cut),
            new(r - cut, u), new(x + cut, u), new(x, u - cut), new(x, y + cut)];
    }

    private void Panel(Rect2 box, Color color, Color edge, float cut = 9, float weight = 1)
    {
        var poly = Corners(box, cut);
        if (color.A > 0) DrawColoredPolygon(poly, color);
        if (edge.A > 0) DrawPolyline([.. poly, poly[0]], edge, weight, true);
    }

    private void Diamond(Vector2 p, float radius, Color fill, Color border, float height = 1, float highlight = .38f)
    {
        var top = p - Vector2.Down * radius * height;
        var bottom = p + Vector2.Down * radius * height;
        var left = p - Vector2.Right * radius;
        var right = p + Vector2.Right * radius;
        DrawColoredPolygon([top, left, bottom, right], fill);
        DrawColoredPolygon([top, left, p], fill.Lightened(highlight));
        DrawColoredPolygon([bottom, right, p], fill.Darkened(.42f));
        DrawPolyline([top, left, bottom, right, top], border, 1.3f, true);
    }

    private void Spark(Vector2 p, float r, Color color)
    {
        if (r < 1.5f) return;
        Glow(p, r * 4, r * 4, Alpha(color, color.A * .35f));
        for (int i = 0; i < 2; i++)
        {
            Vector2 a = i == 0 ? new(r, 0) : new(0, r * 1.5f);
            var side = a.Orthogonal() * .1f;
            DrawColoredPolygon([p - a, p + side, p + a, p - side], color);
        }
    }

    private void Rule(float x, float y, float width)
    {
        var mid = new Vector2(x, y);
        foreach (int sign in new[] { -1, 1 })
        {
            var side = mid + Vector2.Right * sign * width / 2;
            DrawLine(mid + Vector2.Right * sign * 12, side, Alpha(Gold, .75f), 1, true);
            Diamond(side, 3, Gold, Gold);
        }
        Diamond(mid, 6, Ink, Gold, 1.5f);
    }

    private void Button(Rect2 box, string label, Action click, bool primary = false, bool enabled = true, int size = 22,
        Color? accent = null)
    {
        bool hover = enabled && box.HasPoint(_pointer) && _detail == null;
        Color edge = !enabled ? Alpha(Mist, .4f) : hover ? Ivory : primary ? Gold : Alpha(Gold, .76f);
        Color fill = !enabled ? Alpha(Ink, .85f) : primary ? accent?.Darkened(.56f) ?? new("146571") : Alpha(new("0a1c2c"), .94f);
        if (primary && enabled) Glow(box.GetCenter(), box.Size.X * 1.55f, box.Size.Y * 2, Alpha(accent ?? Aqua, .22f));
        Panel(Offset(box, 0, 4), Alpha(Shadow, .64f), default, 12);
        Panel(box, hover ? fill.Lightened(.13f) : fill, edge, 12, primary ? 2 : 1);
        if (primary || hover)
        {
            Panel(box.Grow(-4), default, Alpha(edge, .56f), 9);
            Diamond(new(box.Position.X + 3, box.GetCenter().Y), 5, edge, Ivory, 1.7f);
            Diamond(new(box.End.X - 3, box.GetCenter().Y), 5, edge, Ivory, 1.7f);
        }
        Text(label, box.GetCenter().X, box.GetCenter().Y - 1, size, !enabled ? Mist : Ivory, true, box.Size.X - 20);
        if (enabled) _hits.Add(new(box, click));
    }

    private void Backdrop()
    {
        if (_page == Page.Match) return;
        bool menu = _page == Page.Home;
        float dx = (800 - _pointer.X) * .009f;
        var world = Offset(ScreenRect.Grow(12), dx, 4 * Mathf.Sin(.23f * _clock));
        DrawTextureRect(_world, world, false);
        if (menu)
        {
            Glow(new(235, 440), 1500, 1700, Alpha(Shadow, .94f));
            Glow(new(420, 490), 920, 1230, Alpha(Ink, .64f));
            var prism = world.Position + world.Size * new Vector2(.741f, .224f);
            Spark(prism, 23 + 9 * Mathf.Sin(2 * _clock), Alpha(Ivory, .86f));
        }
        else DrawRect(ScreenRect, Alpha(Ink, _page == Page.Gallery ? .86f : .8f));
        for (int i = 0; i < 72; i++)
        {
            float phase = (i * 0.4831f + _clock * .035f) % 1;
            Vector2 p = new(i * 1133 % 1600 + 16 * Mathf.Sin(i + 7 * phase), 920 - phase * 940);
            float a = .65f * Mathf.Sin(phase * Mathf.Pi);
            if (i % 8 == 0) Spark(p, 4, Alpha(Gold, a));
            else DrawCircle(p, i % 3 * .5f + .8f, Alpha(Ivory, a));
        }
    }

    private void DrawIllustration(Card card, Rect2 box)
    {
        if (card.Hero) DrawTextureRect(_library.Heroes[card.Id].Illustration, box, false);
        else DrawTextureRectRegion(card.Art, box, card.Region);
    }

    private void PaintCard(Card c, Rect2 b, bool lit = false, bool faded = false, bool preview = false)
    {
        Color hue = c.Tint;
        float w = b.Size.X, x = b.GetCenter().X;
        float k = w / 150;
        float rim = 4 * k, cut = 11 * k;
        if (lit) Glow(b.GetCenter(), w * 1.95f, b.Size.Y * 1.7f, Alpha(hue, .58f));
        Panel(Offset(b, 1, rim), Alpha(Shadow, .9f), default, cut);
        Panel(b, hue.Darkened(.77f), lit ? Ivory : c.Hero ? Gold : hue, cut, lit ? 3 : 1.6f);
        var frame = b.Grow(-rim);
        // Keep the entire square painting visible at every card height.
        var art = new Rect2(frame.Position, Vector2.One * frame.Size.X);
        if (preview) DrawIllustration(c, art);
        else DrawTextureRectRegion(c.Art, art, c.Region);
        var title = new Rect2(frame.Position.X, art.End.Y, frame.Size.X, frame.End.Y - art.End.Y);
        DrawRect(title, Alpha(Ink, .94f));
        DrawLine(title.Position, new(title.End.X, title.Position.Y), hue, 1.3f);
        float nameY = title.Position.Y + title.Size.Y * .36f;
        float statsY = title.Position.Y + title.Size.Y * .77f;
        Text(c.Name, x, nameY, (int)(19 * k), Ivory, true, w * .78f);

        var tl = frame.Position;
        var tr = new Vector2(frame.End.X, frame.Position.Y);
        foreach (int sign in new[] { 1, -1 })
        {
            var p = sign == 1 ? tl : tr;
            DrawColoredPolygon([p, p + new Vector2(sign * cut, 0), p + new Vector2(0, cut)], hue.Darkened(.74f));
            DrawLine(p + new Vector2(sign * cut, 0), p + new Vector2(0, cut), Gold, 1.4f, true);
        }
        if (c.Hero)
        {
            Diamond(new(x, b.Position.Y + 3), 8 * k, hue, Gold, 1.35f);
            Spark(new(x, b.Position.Y + 3), 4 * k, Ivory);
        }
        else if (c.Collectible)
        {
            var cost = tl + new Vector2(11, 15) * k;
            Diamond(cost, 20 * k, hue.Darkened(.63f), Ivory, 1.13f);
            Text(c.Cost.ToString(), cost.X, cost.Y - 1, (int)(22 * k), Colors.White);
        }
        if (c.Quick)
        {
            var tag = tr + new Vector2(-23, 14) * k;
            Panel(Center(tag, new Vector2(54, 27) * k), Ink, Gold, 5 * k);
            Text("迅捷", tag.X, tag.Y, Math.Max(1, (int)(16 * k)), Gold);
        }
        if (c.Signature)
        {
            var tag = art.End - new Vector2(27, 14) * k;
            Panel(Center(tag, new Vector2(54, 27) * k), new("503114"), Gold, 4 * k);
            Text("招牌", tag.X, tag.Y, (int)(17 * k), Ivory);
        }
        if (c.Support is { } support)
        {
            bool missing = _page == Page.DeckEditor && !HasSupport(support);
            Color tint = missing ? Mist : support.Tint;
            var tag = art.End - new Vector2(27, 14) * k;
            Panel(Center(tag, new Vector2(54, 27) * k), Ink, tint, 4 * k);
            Text(support.Label, tag.X, tag.Y, (int)(17 * k), tint);
        }
        if (!c.Hero && !c.Collectible)
        {
            var tag = tl + new Vector2(23, 14) * k;
            Panel(Center(tag, new Vector2(54, 27) * k), Ink, hue, 5 * k);
            Text("衍生", tag.X, tag.Y, Math.Max(1, (int)(16 * k)), hue);
        }
        if (!c.Spell)
        {
            DrawLine(new(x - w * .22f, statsY), new(x + w * .22f, statsY), Alpha(hue, .6f), 1);
            if (c.Armor > 0) ArmorBadge(new(x, statsY), c.Armor, k);
            else Diamond(new(x, statsY), 3 * k, hue, hue);
            Badge(new(b.Position.X + 14 * k, statsY), c.Attack, k, new("844919"), Ivory);
            Badge(new(b.End.X - 14 * k, statsY), c.Health, k, new("882f3c"), Ivory);
        }
        else Text("法术", x, statsY, (int)(13 * k), hue, false);
        if (faded) Panel(b, Alpha(Shadow, .36f), default, cut);
    }

    private void ArmorBadge(Vector2 p, int armor, float k)
    {
        Vector2 Corner(int x, int y) => p + new Vector2(x, y) * k;
        Vector2[] shield = [Corner(0, -16), Corner(15, -12), Corner(13, 6),
            Corner(0, 17), Corner(-13, 6), Corner(-15, -12)];
        DrawColoredPolygon(shield, armor > 0 ? new("20557c") : Ink);
        DrawPolyline([.. shield, shield[0]], armor > 0 ? Steel : Mist, 1.6f * k, true);
        Text(armor.ToString(), p.X, p.Y - k, Math.Max(1, (int)(19 * k)), armor > 0 ? Colors.White : Mist);
    }

    private void Badge(Vector2 p, int value, float k, Color fill, Color text)
    {
        DrawCircle(p, 16 * k, Shadow);
        DrawCircle(p, 14 * k, fill);
        DrawCircle(p, 15 * k, Gold, false, 1.6f, true);
        Text(value.ToString(), p.X, p.Y - k, (int)(20 * k), text);
    }
}
