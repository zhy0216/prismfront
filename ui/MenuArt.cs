using Godot;

namespace Prismfront;

public partial class Front
{
    private enum MenuIcon { Players, Globe, Quill, Cards, Shuffle }
    private Texture2D _menuArt = null!;

    private bool MenuHover(Rect2 box) => box.HasPoint(_pointer) && _deckDialog == DeckDialog.None && _detail == null;

    private void PrismCrest(Vector2 center, float size)
    {
        Glow(center, size * 2, size * 1.6f, Alpha(Gold, .18f));
        DrawTextureRectRegion(_menuArt, Center(center, Vector2.One * size), new(640, 0, 384, 384));
        Spark(center, size * (.1f + .03f * Mathf.Sin(_clock * 2)), Ivory);
    }

    private void TitleCrest(Vector2 center)
    {
        foreach (int sign in new[] { -1, 1 })
        {
            Vector2 P(float x, float y = 0) => center + new Vector2(sign * x, y);
            DrawPolygon([P(40), P(96, -1.8f), P(211), P(96, 1.8f)], [Gold, Ivory, Alpha(Gold, 0), Gold]);
            DrawPolyline([P(31, -12), P(55, -5), P(107, -5)], Alpha(Gold, .62f), 1, true);
            DrawPolyline([P(31, 12), P(55, 5), P(107, 5)], Alpha(Gold, .62f), 1, true);
            Diamond(P(121), 4, Ink, Gold, 1.5f);
            Spark(P(168), 3, Gold);
        }
        PrismCrest(center, 96);
    }

    private void BattleButton(Rect2 box, string label, Action click)
    {
        bool hover = MenuHover(box);
        bool held = hover && _pressed?.Box == box;
        _hits.Add(new(box, click));
        if (held) box = Offset(box, 0, 3);
        var p = box.GetCenter();
        float w = box.Size.X / 2, h = box.Size.Y / 2;
        Color edge = hover ? Ivory : Gold;
        Glow(p, box.Size.X * 1.45f, 202, Alpha(Aqua, hover ? .39f : .22f));

        Vector2[] Frame(float inset) =>
        [
            new(p.X - w + inset, p.Y), new(p.X - w + 34 + inset, p.Y - h + inset),
            new(p.X + w - 34 - inset, p.Y - h + inset), new(p.X + w - inset, p.Y),
            new(p.X + w - 34 - inset, p.Y + h - inset), new(p.X - w + 34 + inset, p.Y + h - inset)
        ];
        var border = Frame(0);
        var face = Frame(5);
        DrawColoredPolygon(border, Ink);
        DrawPolyline([.. border, border[0]], edge, 2, true);
        Color top = hover ? new("3abab0") : new("268f8e"), bottom = new("073341"), side = new("115263");
        DrawPolygon(face, [side, top, top, side, bottom, bottom]);
        DrawPolyline([.. face, face[0]], Alpha(Ivory, .73f), 1, true);
        Glow(p, box.Size.X * .94f, 80, Alpha(Aqua, hover ? .44f : .2f));
        foreach (int sign in new[] { -1, 1 })
        {
            Vector2 P(float x, float y = 0) => p + new Vector2(sign * (w - x), y);
            DrawPolygon([P(8), P(40, 4 - h), P(113, 4 - h), P(63)],
                [Alpha(Aqua, .08f), Alpha(Aqua, .35f), Alpha(Aqua, 0), Alpha(Aqua, .06f)]);
            DrawPolyline([P(56, 6 - h), P(26), P(56, h - 6)], Alpha(edge, .68f), 1.4f, true);
            DrawPolyline([P(145, -h), P(34, -h), P(0)], Ivory, 1.7f, true);
            DrawLine(P(38), P(99), Alpha(edge, .8f), 1, true);
            Diamond(P(49), 4, edge, Ivory, 1.5f);
            Diamond(P(9), 12, Ink, edge, 1.54f);
            Diamond(P(9), 7, Aqua, Ivory, 1.6f);
            Spark(P(9), hover ? 11 : 6, Ivory);
        }
        Icon(Glyph.Duel, p - new Vector2(88, 0), 33, Ivory);
        Text(label, p.X + 23, p.Y - 1, 32, Colors.White);
    }

    private void MenuButtonFace(Rect2 box, string label, MenuIcon icon, Action click, bool selected = false)
    {
        bool hover = MenuHover(box);
        _hits.Add(new(box, click));
        if (hover && _pressed?.Box == box) box = Offset(box, 0, 2);
        var p = box.GetCenter();
        Color edge = hover ? Ivory : selected ? Aqua : Gold;
        Color top = selected ? new("197a7e") : hover ? new("32516a") : new("20364b");
        var rim = Corners(box, 13);
        DrawPolygon(rim, [top, top, top, Ink, Ink, Ink, Ink, top]);
        DrawPolyline([.. rim, rim[0]], Alpha(edge, hover || selected ? 1 : .82f), 1.3f, true);
        Panel(box.Grow(-4), default, Alpha(edge, hover ? .48f : .2f), 10);
        if (hover || selected) Glow(p, box.Size.X, box.Size.Y, Alpha(Aqua, .18f));
        DrawTextureRectRegion(_menuArt, Center(p - new Vector2(label.Length * 11 + 7, 0), new(29, 29)),
            new((int)icon * 128, 0, 128, 128), edge);
        Text(label, p.X + 20, p.Y - 1, 22, Ivory);
    }

    private void DeckArrow(int x, int y, int sign, Action click)
    {
        var p = new Vector2(x, y);
        var box = Center(p, new(54, 50));
        bool hover = MenuHover(box);
        var edge = hover ? Ivory : Gold;
        if (hover) Glow(p, 78, 70, Alpha(Gold, .3f));
        var tip = p + Vector2.Right * sign * (hover ? 10 : 6);
        DrawPolyline([tip + new Vector2(-sign * 11, -12), tip, tip + new Vector2(-sign * 11, 12)], edge, 3, true);
        Diamond(tip - Vector2.Right * sign * 11, 3, edge, edge);
        _hits.Add(new(box, click));
    }

    private void CardBack(Rect2 box)
    {
        var p = box.GetCenter();
        bool hover = MenuHover(box);
        Panel(box, new("0d2438"), hover ? Ivory : Gold, 11, 1.6f);
        Panel(box.Grow(-6), Ink, Alpha(Gold, .67f), 8);
        Glow(p, 170, 260, Alpha(Aqua, hover ? .4f : .15f));
        Diamond(p, 74, new("0e2d42"), Alpha(Gold, .56f), 1.48f, .08f);
        Diamond(p, 65, new("09182a"), Gold, 1.49f, .04f);
        foreach (int sign in new[] { -1, 1 })
        {
            var tip = p + Vector2.Down * sign * 72;
            Diamond(tip, 5, Ink, Gold, 1.8f);
            Spark(tip, 3, Ivory);
        }
        PrismCrest(p, 98);
    }
}
