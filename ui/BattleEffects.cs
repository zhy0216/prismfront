using Godot;
using static Prismfront.BattleTimeline;

namespace Prismfront;

public partial class Front
{
    // The effects use the same logical canvas as the cards. A single feathered
    // texture stretches across the width of every curved blade and comet tail.
    private GradientTexture2D _ribbon = null!;
    private static GradientTexture2D RibbonTexture() => new()
    {
        Width = 8, Height = 128, FillFrom = new(.5f, 0), FillTo = new(.5f, 1),
        Gradient = new Gradient
        {
            Offsets = [0, .25f, .44f, .5f, .56f, .75f, 1],
            Colors = [Alpha(Colors.White, 0), Alpha(Colors.White, .16f), Alpha(Colors.White, .87f),
                Colors.White, Alpha(Colors.White, .87f), Alpha(Colors.White, .16f), Alpha(Colors.White, 0)]
        }
    };
    private static readonly Vector2[] RibbonUv = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];

    private static float Envelope(float t, float rise = .14f, float fall = .35f) =>
        Math.Min(Clamp(t / rise), Clamp((1 - t) / fall));

    private static Vector2 Curve(Vector2 start, Vector2 end, Vector2 bend, float t) =>
        start.Lerp(end, t) + bend * (4 * t * (1 - t));

    // A tapered stroke with a bright inner edge. Keeping both ends on the
    // same curve lets a swing draw on, pass through its target and thin out.
    private void Ribbon(Vector2 start, Vector2 end, Vector2 bend, float tail, float head,
        Color hue, float width, float light = 1)
    {
        if (head <= tail || light <= 0 || width < .1f || start.IsEqualApprox(end)) return;
        int segments = bend == Vector2.Zero ? 4 : 12;
        Span<Vector2> points = stackalloc Vector2[segments + 1];
        Span<Color> colors = stackalloc Color[segments + 1];
        Vector2 edge = default;
        Color tint = default;
        for (int i = 0; i <= segments; i++)
        {
            float f = (float)i / segments;
            float u = Mathf.Lerp(tail, head, f);
            var p = points[i] = Curve(start, end, bend, u);
            var across = (end - start + 4 * bend * (1 - 2 * u)).Orthogonal().Normalized();
            var next = across * (width * Mathf.Sqrt(f) * (1.6f - f));
            var color = Alpha(hue, light * Clamp(2 * f));
            if (i > 0)
            {
                var prev = points[i - 1];
                DrawPrimitive([prev - edge, p - next, p + next, prev + edge], [tint, color, color, tint], RibbonUv.AsSpan(), _ribbon);
            }
            colors[i] = Alpha(Colors.White, light * f);
            edge = next;
            tint = color;
        }
        DrawPolylineColors(points, colors, Math.Max(1, width * .095f), true);
    }

    private void Flare(Vector2 p, Color hue, float radius, float light)
    {
        if (light <= .01f) return;
        Glow(p, radius * 3, radius * 3, Alpha(hue, light * .74f));
        Glow(p, radius * 5, radius * .53f, Alpha(hue, light));
        Glow(p, radius, radius, Alpha(Colors.White, light));
        Spark(p, radius * light * .42f, Alpha(Colors.White, light));
    }

    // Two faces catch the light independently, so one shape also works for
    // a tumbling glass shard, a steel spur, or a leaf blowing off a vine.
    private void Facet(Vector2 p, Vector2 axis, float width, Color hue, float light)
    {
        if (light <= .01f || width < .1f) return;
        var side = axis.Orthogonal().Normalized() * width;
        var a = p - axis;
        var b = p + axis;
        var dark = Alpha(hue, light * .52f);
        var mid = Alpha(hue, light);
        var tip = Alpha(Colors.White, light);
        DrawPrimitive([a, p - side, b], [dark, mid, tip], []);
        DrawPrimitive([a, b, p + side], [mid, tip, Alpha(hue.Lightened(.65f), light)], []);
    }

    private void Sparks(Vector2 p, Color hue, float t, float radius, int count, float angle = 0)
    {
        float fade = 1 - t;
        for (int i = 0; i < count; i++)
        {
            var ray = Vector2.FromAngle(angle + i * 2.4f);
            float reach = radius * (.42f + (i * 37 % 59) * .01f);
            var pos = p + ray * (reach * Ease(t)) + Vector2.Down * (radius * .47f * t * t);
            var axis = ray * (1.5f + (8 + i % 10) * fade * fade);
            Facet(pos, axis, (i % 3 + 1) * fade, i % 4 == 0 ? Ivory : hue, fade);
        }
    }

    private void StrikeEffect(Cue cue, float t)
    {
        var from = Site(cue.Source);
        var to = Site(cue.Id);
        bool quick = cue.Label == "快攻";
        bool direct = (string?)Entity(cue.Id)?["cardId"] == "__base";
        Color hue = quick ? new("ffbe39") : from.Y > AxisY ? new("28eeda") : new("ff533d");
        float weight = Clamp(cue.Amount / 7f);
        float flight = Clamp(t * StrikeSpan / StrikeContact);
        float head = flight * flight;
        float fade = Clamp((1 - t) * 2.3f);
        var normal = (to - from).Orthogonal().Normalized();
        var bend = direct ? Vector2.Down * (from.Y > AxisY ? 74 : -74) : normal * (quick ? 64 : 37);
        float tail = Ease((t - .35f) / .65f);
        Ribbon(from, to, bend, tail, head, hue, (quick ? 48 : 35) + weight * 18, fade);
        Ribbon(from, to, bend * 1.52f, tail, head, hue, 9, fade * .8f);
        if (quick) Ribbon(from, to, -bend * .52f, tail, head, Gold, 21, fade);
        if (flight < 1)
        {
            Flare(Curve(from, to, bend, head), hue, 26 + 14 * weight, Envelope(flight, .24f, .09f));
            return;
        }
        float cut = (t * StrikeSpan - StrikeContact) / (StrikeSpan - StrikeContact);
        var blade = new Vector2(1, from.Y > AxisY ? -.87f : .87f) * (64 + 23 * weight);
        if (SourceTheme(cue.Source) == Motif.Hunt)
        {
            // The centre claw strikes first. The two outer cuts fan away from it.
            for (int i = -1; i <= 1; i++)
            {
                var axis = blade.Rotated(.085f * i);
                var offset = blade.Orthogonal() * (.23f * i);
                Ribbon(to + offset - axis, to + offset + axis, blade.Orthogonal() * .16f,
                    cut * cut, .41f + .59f * Ease(cut) - .09f * Math.Abs(i), MagicColor(Motif.Hunt), 26 * fade, fade);
            }
        }
        else
            Ribbon(to - blade, to + blade, blade.Orthogonal() * .17f, cut * cut, .55f + .45f * Ease(cut),
                hue, 58 * fade, fade);
        if (quick)
        {
            blade.X *= -1;
            Ribbon(to - blade, to + blade, Vector2.Zero, cut * cut, .55f + .45f * Ease(cut), Gold, 48 * fade, fade);
        }
    }

    private void Landing(Vector2 p, Color hue, float t, bool hero)
    {
        float light = Envelope(t, .29f, .54f);
        float radius = (hero ? 116 : 87) * Ease(t);
        var foot = p + Vector2.Down * 76;
        Glow(foot, 2.8f * radius, 125, Alpha(hue, light * .87f));
        DrawEllipse(foot, radius, radius * .26f, Alpha(hue, light), false, 2.5f, true);
        DrawEllipse(foot, radius * .78f, radius * .19f, Alpha(Ivory, light), false, 1.5f, true);
        if (!hero) return;
        for (int i = -3; i <= 3; i++)
        {
            float height = (260 + i * i * 11) * Ease(t);
            var tip = foot + new Vector2(i * 22, 0);
            GradientBar(new(tip.X - 10, tip.Y - height, 21, height), Alpha(hue, 0), Alpha(hue, .52f * light), true);
            var star = tip - Vector2.Down * height * (.5f + i * i * .04f);
            Facet(star, Vector2.Up * (14 * light), 3, hue, light);
        }
    }

    private void ManaStream(Cue cue)
    {
        bool mine = (int)Entity(cue.Id)["owner"]! == Seat;
        var from = Site(cue.Source);
        var to = ManaIcon(mine);
        float since = _elapsed - cue.Begin;
        var bend = Vector2.Down * (mine ? -92 : 92);
        for (int i = 0; i < cue.Amount; i++)
        {
            float u = Clamp((since - ManaStagger * i) / ManaFlight);
            if (u is <= 0 or >= 1) continue;
            var arch = bend * (1 - .4f * i);
            var p = Curve(from, to, arch, u);
            Ribbon(from, to, arch, Math.Max(0, u - .42f), u, Ally, 14, Envelope(u));
            Glow(p, 66, 66, Alpha(Ally, .72f));
            Icon(Glyph.Crystal, p, 23);
        }
        float flash = Envelope((_elapsed - cue.ManaArrival + .04f) / .24f);
        Flare(to, Cyan, 45, flash);
        if (flash > 0) Hud($"+{cue.Amount}", to.X, to.Y - 30, 22, Alpha(Cyan, flash), bold: true);
    }

    private void ResultCrest(string result, Color hue)
    {
        float t = Clamp((_elapsed - _duration) / .86f);
        float sweep = Ease(t);
        float pulse = .5f + .5f * Mathf.Sin(_clock * 2);
        var crest = new Vector2(800, 249 - (1 - sweep) * 54);
        var title = new Vector2(800, 360 + (1 - sweep) * 15);
        Glow(title, 580, 225, Alpha(hue, .19f + .07f * pulse));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var side = Vector2.Right * sign;
            var tip = title + side * (178 + sweep * 132);
            var root = title + side * 170;
            Ribbon(tip, root, Vector2.Zero, 0, 1, hue, 9, .8f);
            Facet(root, Vector2.Up * 11, 6, hue, 1);
            Flare(tip, hue, 13 + 32 * (1 - t) + 6 * pulse, 1);
            if (t < 1) Ribbon(crest, crest + side * 375, Vector2.Zero, t * t, sweep, hue, 26, Envelope(t));
        }
        if (t < 1) Sparks(crest, hue, t, 154, 28);
        PrismCrest(crest, 108 + 27 * (1 - sweep));
        Flare(crest + Vector2.Up * 6, hue, 85, Envelope(t, .2f, .8f));
        Text(result, title.X, title.Y, 58, Ivory, width: 300);
    }

    // Split only the painting. Labels and numbers stay upright on the field.
    // The UVs come from the original cell, even for a token in a shared atlas.
    private void Shatter(Card card, Rect2 box, float t)
    {
        var art = card.Illustration;
        var textureSize = art.Texture.GetSize();
        var size = box.Size * new Vector2(1, .79f);
        var cell = size / 3;
        var fade = Alpha(Colors.White, 1 - t * t);
        var tint = Alpha(card.Tint, 1 - t);
        float scatter = Ease(t);
        for (int i = 0; i < 18; i++)
        {
            var origin = new Vector2(i / 2 % 3, i / 6) * cell;
            var a = i % 2 == 0 ? origin : origin + cell;
            var b = origin + Vector2.Right * cell.X;
            var c = origin + Vector2.Down * cell.Y;
            var center = (a + b + c) / 3;
            var velocity = (center - size * .5f) * .71f + Vector2.FromAngle(i * 2.4f) * 26;
            var pos = box.Position + center + velocity * scatter + Vector2.Down * (108 * t * t - 45 * scatter);
            float angle = Mathf.Sin(i * 7) * t * 2.5f;
            Vector2 Vertex(Vector2 v) => pos + (v - center).Rotated(angle) * (1 - t * .83f);
            Vector2 Uv(Vector2 v) => (art.Region.Position + v / size * art.Region.Size) / textureSize;
            var first = Vertex(a);
            var second = Vertex(b);
            DrawPrimitive([first, second, Vertex(c)], [fade, fade, tint], [Uv(a), Uv(b), Uv(c)], art.Texture);
            DrawLine(first, second, tint, 1.4f, true);
        }
        Shards(box.GetCenter(), card.Tint, t);
    }
}
