using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    // The marker belongs to the lane. In a forecast use the actual sequence
    // of falls so a swap, a newly summoned blocker or a second star is visible.
    private void StarMarkers()
    {
        if (ResolvingCombat) return;
        bool preview = ShowPrediction;
        if (View["stars"] == null && (!preview || _skillPrompt == null)) return;
        var marks = preview ? _forecast!.BeforeCombat.Where(e => (string?)e["name"] == "star_fell")
            : View["stars"]!.AsArray().OfType<JsonObject>();
        foreach (var lane in marks.GroupBy(e => (Owner: (int)e["owner"]!, Slot: (int)e["slot"]!)))
        {
            bool mine = lane.Key.Owner != Seat;
            var box = Lane(mine, lane.Key.Slot);
            var hue = mine ? Coral : Cyan;
            int count = lane.Count();
            bool empty = preview ? lane.First()["target"] == null :
                View["slots"]![1 - lane.Key.Owner]![lane.Key.Slot] == null;
            string label = empty ? $"{(mine ? "敌" : "我")}抽{count}" :
                $"悬星 {lane.First()["amount"]}" + (count > 1 ? $"×{count}" : "");
            var p = new Vector2(box.GetCenter().X, box.Position.Y + 4);
            float width = Math.Min(box.Size.X, count > 1 ? 94 : 78);
            Plate(box.Grow(2), default, Alpha(hue, .67f), 2);
            Panel(Center(p, new(width, 23)), Ink, hue, 6);
            Spark(p + new Vector2(14 - width / 2, 0), 6, Gold);
            Hud(label, p.X + 9, p.Y, 15, Ivory, width - 28);
        }
    }

    private void FallingStar(Cue cue, float t)
    {
        var to = Lane(cue.Via != Seat, cue.Lane).GetCenter();
        var from = to - new Vector2(91, 208);
        var p = from.Lerp(to, t * t);
        Ribbon(from, to, Vector2.Zero, Math.Max(0, t * t - .49f), t * t, Cyan, 27, .9f);
        Spark(p, 22, Bright);
        Glow(p, 95, 95, Alpha(Gold, .48f));
        if (cue.Id == 0) Hud("空格 · 抽牌", to.X, to.Y + 38, 17, Ivory);
    }

    // Spells and summoned units inherit their hero's visual theme. This only
    // chooses the artwork. Sources, targets and timing come from public events.
    private enum Motif { Flame, Forge, Hunt, Bloom, Thorn, Moon, Frost, Storm, Prism, Void, Stars, Tide, Clock }

    private static Motif ThemeOf(Card card) => (card.HeroId ?? card.Id) switch
    {
        "PF1_HERO_BULL" or "PF1_HERO_BREACH" or "PF1_HERO_CHARIOT" => Motif.Forge,
        "PF1_HERO_LIONESS" or "PF1_HERO_TIGER" => Motif.Hunt,
        "PF1_HERO_DUEL" or "PF1_HERO_BRIAR" or "PF1_HERO_SHELL" or "PF1_HERO_STAG" => Motif.Thorn,
        "PF1_HERO_MOON" or "PF1_WOLF" => Motif.Moon,
        "PF1_HERO_FROST" => Motif.Frost,
        "PF1_HERO_TEMPEST" => Motif.Storm,
        "PF1_HERO_BLUE" or "PF1_HERO_MIRROR" or "PF1_ECHO" => Motif.Prism,
        "PF1_HERO_VOID" => Motif.Void,
        "PF1_HERO_STAR" or "PF1_HERO_ECLIPSE" or "PF1_HERO_ORACLE" => Motif.Stars,
        "PF1_HERO_CLOCK" => Motif.Clock,
        _ => card.Faction switch { "green" => Motif.Bloom, "blue" => Motif.Prism, _ => Motif.Flame }
    };

    // Tower actions and anonymous events have no public card illustration.
    private Motif SourceTheme(int id) => (string?)Entity(id)?["cardId"] is { } key && key != "__base"
        ? ThemeOf(_library.Get(key)) : Motif.Prism;

    private static Color MagicColor(Motif motif) => new(motif switch
    {
        Motif.Flame => "ff641c", Motif.Forge => "ffaa32",
        Motif.Hunt => "ff3960", Motif.Bloom => "64ff96", Motif.Thorn => "b2e84c", Motif.Moon => "9fffd9",
        Motif.Frost => "53dfff", Motif.Storm => "9270ff", Motif.Prism => "53abff",
        Motif.Void => "cf65ff", Motif.Stars => "8eabff", Motif.Tide => "1ce9ec", _ => "ffd680"
    });

    // Normalized eye height in the square paintings. The narrow cut-in
    // shows less than a third of the scene, even at the end of the pan.
    private static float EyeHeight(string id) => id switch
    {
        "PF1_HERO_SHELL" => .12f,
        "PF1_HERO_VOID" or "PF1_HERO_GREEN" or "PF1_HERO_MOON" => .15f,
        "PF1_HERO_BLUE" or "PF1_HERO_TEMPEST" or "PF1_HERO_BULL" => .19f,
        "PF1_HERO_TIGER" or "PF1_HERO_RED" or "PF1_HERO_BRIAR" => .26f,
        "PF1_HERO_STAG" => .28f,
        "PF1_HERO_CLOCK" or "PF1_HERO_ECLIPSE" or "PF1_HERO_STAR" or "PF1_HERO_BREACH" or "PF1_HERO_MIRROR" => .31f,
        "PF1_HERO_LIONESS" => .32f,
        _ => .215f
    };

    // Keep the cut-in over the inactive hand, clear of the ranks, timer and totals.
    private void SkillBanner(Card hero, string name, Color hue, float t)
    {
        float light = Envelope(t, .12f, .22f);
        if (light <= 0) return;
        float slide = 120 * (Ease(t * 5) - 1) + 84 * (1 - Ease((1 - t) * 5));
        var mid = new Vector2(800 + slide, 737);
        var left = mid + new Vector2(-296, -65);
        var right = mid + new Vector2(296, 65);
        Color ink = Alpha(Ink, light);
        Color accent = Alpha(hue, light);
        Color white = Alpha(Ivory, light);
        Glow(mid, 1050, 265, Alpha(Shadow, light));
        Glow(mid, 910, 214, Alpha(hue, light * .6f));
        GradientBar(new(left, right - left), Alpha(hue.Darkened(.7f), light), ink, skew: 29);
        // A moving crop of the painting, sampled at its original aspect ratio.
        var art = hero.Illustration;
        var x = left + Vector2.Right * 30;
        Vector2 slant = new(-58, 130), across = new(348, 0);
        Vector2 uv = new(.214f - .056f * t, EyeHeight(hero.Id) - .12f + .017f * t);
        var scale = art.Region.Size / art.Texture.GetSize();
        uv = art.Region.Position / art.Texture.GetSize() + uv * scale;
        var du = across / 446 * scale;
        var dv = slant / 446 * scale;
        Color top = new(1.12f, 1.12f, 1.12f, light);
        DrawPrimitive([x, x + across, x + slant + across, x + slant], [top, top, top, top],
            [uv, uv + du, uv + dv + du, uv + dv], art.Texture);
        GradientBar(new(left.X + 206, left.Y, 148, 130), Alpha(Ink, 0), ink, skew: 29);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var edge = mid + new Vector2(-29, 65) * sign;
            Ribbon(edge - Vector2.Right * (510 * sign), edge + Vector2.Right * (324 * sign),
                Vector2.Zero, 0, 1, hue, 13, light);
            for (int i = 0; i < 3; i++)
            {
                var pos = mid + Vector2.Right * ((305 + i * 12 + 20 * t) * sign);
                var side = slant * (.5f - .115f * i);
                DrawLine(pos - side, pos + side, Alpha(hue, light * (1 - .28f * i)), i == 0 ? 5 : 2, true);
            }
            Flare(edge + Vector2.Right * ((-302 + 604 * t) * sign), hue, 38, light);
        }
        float title = mid.X + 137;
        var line = mid.Y - 34;
        Hud(hero.Name, title, line, 20, white, 180);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var point = new Vector2(title + sign * 72, line);
            Facet(point, Vector2.Up * 6, 3, hue, light);
            DrawLine(point, point + Vector2.Right * sign * 35, accent, 1, true);
        }
        Glow(new(title, mid.Y + 23), 245, 105, Alpha(hue, light * .38f));
        Text(string.Join(" ", name.ToCharArray()), title, mid.Y + 17, 54, white, width: 210);
    }

    private void Seal(Vector2 p, Motif motif, float radius, float angle, float light)
    {
        if (light <= 0) return;
        Color hue = MagicColor(motif);
        int points = motif switch { Motif.Frost or Motif.Prism => 6, Motif.Clock => 12, Motif.Bloom => 5, _ => 8 };
        float step = Mathf.Tau / points;
        DrawCircle(p, radius, Alpha(hue, light * .62f), false, 1.5f, true);
        DrawCircle(p, radius * .81f, Alpha(hue, light * .42f), false, 1, true);
        for (int i = 0; i < points; i++)
        {
            float a = angle + step * i;
            var v = Vector2.FromAngle(a);
            var node = p + v * radius;
            float length = motif switch { Motif.Flame => 23, Motif.Clock => 8, _ => 14 };
            if (motif == Motif.Thorn)
            {
                var tip = v.Rotated(-.74f) * 28;
                Facet(node, tip, 5, hue, light);
                Facet(node + tip * .45f, v * 12, 3, Gold, light);
            }
            else Facet(node, v * length, motif == Motif.Clock ? 2 : 5, hue, light);
            DrawArc(p, radius * 1.06f, a + step * .11f, a + step * .89f, 12, Alpha(hue, light), 2.5f, true);
            DrawArc(p, radius * .9f, -a, -a + step * .63f, 12, Alpha(Ivory, light * .73f), 1.4f, true);
            if (i % 2 == 0) Spark(node, 8 * light, Alpha(Colors.White, light));
        }
    }

    private void SkillFlash(Cue cue, float t)
    {
        var profile = _library.Heroes[Face(cue.Source).Id];
        var motif = ThemeOf(profile.Hero);
        var hue = MagicColor(motif);
        var p = Site(cue.Source);
        float light = Envelope(t, .14f, .43f);
        Glow(p, 285, 280, Alpha(hue, .46f * light));
        if (cue.Kind == "skill_used")
        {
            var focus = p + Vector2.Up * (p.Y < AxisY ? -8 : 11);
            float radius = 43 + 41 * Ease(3 * t) + 14 * t;
            float angle = motif == Motif.Clock ? 0 : Ease(t) * 1.67f;
            Seal(focus, motif, radius, angle, light);
            if (motif == Motif.Clock) ClockHands(focus, radius, t, light);
            if (motif == Motif.Stars) Constellation(focus, t, light);
            if (motif == Motif.Forge) Sparks(focus, hue, t, 155, 32);
            if (motif == Motif.Moon)
            {
                var moon = focus + Vector2.Up * (p.Y < AxisY ? -53 : 53);
                DrawCircle(moon, 44, Alpha(Ivory, light), antialiased: true);
                DrawCircle(moon + new Vector2(11, -7), 41, Alpha(Ink, light), antialiased: true);
                Spark(moon + new Vector2(18, 0), 19 * light, Bright);
            }
            Flare(focus, hue, 68, Envelope(t / .45f, .48f, .52f));
            SkillBanner(profile.Hero, profile.Active?.Name ?? "主动技能", hue, t);
        }
        else
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var side = p + Vector2.Right * (sign * (66 + t * 12));
                GradientBar(new(side.X - 2, side.Y - 91, 4, 170), Alpha(hue, 0), Alpha(hue, light), true);
            }
        }
    }

    private void PassiveLabel(Cue cue, float t)
    {
        var profile = _library.Heroes[Face(cue.Source).Id];
        var hue = MagicColor(ThemeOf(profile.Hero));
        float light = Envelope(t, .14f, .27f);
        var label = Site(cue.Source) + Vector2.Down * (104 - 7 * Ease(t));
        Plate(Center(label, new(112, 31)), Alpha(Ink, .96f * light), Alpha(hue, light));
        Hud(profile.Passive?.Name ?? "被动技能", label.X, label.Y - 1, 20, Alpha(Ivory, light), 102);
        for (int sign = -1; sign <= 1; sign += 2)
            Spark(label + Vector2.Right * sign * 56, 10 * light, Alpha(hue, light));
    }

    private void ClockHands(Vector2 p, float radius, float t, float light)
    {
        foreach (float angle in new[] { -t * Mathf.Tau, -.8f - t * 2 })
        {
            var tip = p + Vector2.Up.Rotated(angle) * radius * .77f;
            DrawLine(p, tip, Alpha(Gold, light), 4, true);
            Spark(tip, 9 * light, Ivory);
        }
        Flare(p, Gold, 21, light);
    }

    private void Constellation(Vector2 p, float t, float light)
    {
        var prev = p;
        for (int i = 0; i < 9; i++)
        {
            var point = p + Vector2.FromAngle(i * 2.4f + t) * (i % 2 == 0 ? 54 : 103);
            DrawLine(prev, point, Alpha(Steel, .68f * light), 1.4f, true);
            Spark(point, (9 + 4 * Mathf.Sin(i + t * 9)) * light, i % 2 == 0 ? Ivory : Bright);
            prev = point;
        }
    }

    private void SpellReveal(Card card, float t)
    {
        var motif = ThemeOf(card);
        var hue = MagicColor(motif);
        var point = new Vector2(800, AxisY);
        float light = Envelope(t);
        float scale = .19f + .86f * Math.Min(Ease(3 * t), Ease(3 * (1 - t)));
        Glow(point, 760, 508, Alpha(hue, .53f * light));
        Seal(point, motif, 125 + 56 * Ease(t), 1.5f * Ease(t), light);
        Sparks(point, hue, t, 235, 22);
        Palm(card, point, -.16f * (1 - Ease(3 * t)), scale, lit: true);
    }

    // A bolt ends at the instant damage is revealed. Let the residual light
    // decay inside the hit label's existing lifetime without holding input.
    private const float BoltFade = .42f;
    private void SpellBolt(Cue cue, float t)
    {
        var motif = SourceTheme(cue.Source);
        var hue = MagicColor(motif);
        var from = Site(cue.Via == 0 ? cue.Source : cue.Via);
        var to = Site(cue.Id);
        float after = Clamp((_elapsed - cue.End) / BoltFade);
        float light = Clamp(t * 6) * Clamp(1 - after * 2);
        var aim = (to - from).Normalized();
        var bend = aim.Orthogonal() * Math.Min(61, .18f * from.DistanceTo(to));
        if (motif == Motif.Storm)
        {
            Lightning(from, from.Lerp(to, t), hue, light, cue.Id);
        }
        else if (motif == Motif.Flame)
        {
            var tip = from.Lerp(to, t);
            Ribbon(from, to, Vector2.Zero, after, t, hue, 76 * light, light);
            Ribbon(from, to, Vector2.Zero, after, t, new("ffdc59"), 37 * light, light);
            for (int sign = -1; sign <= 1; sign += 2)
                Ribbon(from, to, bend * sign * .61f, after, t, hue, 16, light);
            Flare(tip, hue, 59, light);
            for (int i = 0; i < 15; i++)
            {
                float u = Clamp(t - i * .054f);
                var ember = from.Lerp(to, u) + aim.Orthogonal() * (Mathf.Sin(i * 7 + t * 9) * (23 + 48 * after));
                Facet(ember, aim * (9 + i % 5), 2, i % 2 == 0 ? Gold : hue, light * u);
            }
        }
        else if (light > 0)
        {
            float tail = Math.Max(0, t - .76f + after * 1.52f);
            var tip = Curve(from, to, bend, t);
            var axis = (to - from + 4 * bend * (1 - 2 * t)).Normalized();
            Ribbon(from, to, bend, tail, t, hue, 36, light);
            Flare(tip, hue, 39, light);
            switch (motif)
            {
                case Motif.Frost:
                case Motif.Prism:
                    Facet(tip, axis * 36, 12, hue, light);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var splinter = tip - axis * 27 + axis.Orthogonal() * sign * 18;
                        Facet(splinter, axis * 18, 6, Steel, light);
                    }
                    break;
                case Motif.Void:
                    Eclipse(tip, hue, 25, t, light);
                    break;
                case Motif.Bloom:
                case Motif.Thorn:
                case Motif.Tide:
                    Ribbon(from, to, -bend, tail, t, Cyan, 17, light);
                    Flare(Curve(from, to, -bend, t), Cyan, 21, light);
                    for (int i = 0; i < 8; i++)
                    {
                        var v = Vector2.FromAngle(i * .95f + t * 4);
                        Facet(tip + v * 22, v.Rotated(.8f) * 12, 5, hue, light);
                    }
                    break;
                default:
                    Spark(tip, 27 * light, Ivory);
                    break;
            }
        }

        if (_elapsed < cue.End) return;
        float fade = 1 - after;
        Flare(to, hue, 71, fade * fade);
        switch (motif)
        {
            case Motif.Frost:
                Freeze(to, after);
                break;
            case Motif.Storm:
                var p = to + Vector2.Up * 10;
                DrawCircle(p, 26 + 58 * Ease(after), Alpha(hue, fade), false, 3 * fade, true);
                for (int i = 0; i < 3; i++)
                    Lightning(p, p + Vector2.FromAngle(i * 2.1f + after) * 87, hue, fade * .76f, cue.Id + i);
                break;
            case Motif.Flame:
                DrawCircle(to, 15 + 70 * Ease(after), Alpha(Gold, fade), false, 5 * fade, true);
                Sparks(to, hue, after, 135, 23, cue.Id);
                break;
            case Motif.Prism:
                for (int i = 0; i < 12; i++)
                {
                    var ray = Vector2.FromAngle(i * 2.4f);
                    var shard = to + ray * (27 + 86 * Ease(after)) + Vector2.Down * 46 * after * after;
                    Facet(shard, ray.Rotated(i + 3 * after) * (i % 4 * 5 + 9), 7, i % 3 == 0 ? Cyan : hue, fade);
                }
                break;
            case Motif.Void:
                Eclipse(to, hue, 74 * (1 - after * after), after, fade);
                break;
            case Motif.Clock:
                Seal(to, motif, 74, 0, fade);
                ClockHands(to, 74, after, fade);
                break;
            case Motif.Stars:
                Constellation(to, after, fade);
                break;
        }
    }

    private void Lightning(Vector2 a, Vector2 b, Color hue, float light, int seed)
    {
        float length = a.DistanceTo(b);
        if (light < .02f || length < 2) return;
        int count = Math.Clamp((int)(length / 16), 5, 34);
        Span<Vector2> arc = stackalloc Vector2[count + 1];
        var normal = (b - a).Orthogonal().Normalized();
        arc[0] = a;
        arc[count] = b;
        // A continuous phase keeps the same lightning pattern at any frame rate.
        float phase = seed * 7.2f + _elapsed * 31;
        for (int i = 1; i < count; i++)
        {
            float u = (float)i / count;
            float jag = Mathf.Sin(i * 17.7f + phase) + .55f * Mathf.Sin(i * 8.7f - phase);
            var p = arc[i] = a.Lerp(b, u) + normal * (jag * Math.Min(16, length / 12));
            if (i % 5 != 3) continue;
            var fork = normal * (i % 2 == 0 ? 1 : -1);
            var end = p + fork * 37 - normal.Orthogonal() * 42;
            DrawPolyline([p, p + fork * 24, end - fork * 22, end], Alpha(Steel, light * .88f), 1.8f, true);
            Spark(end, 6 * light, Bright);
        }
        DrawPolyline(arc, Alpha(hue, light * .22f), 24, true);
        DrawPolyline(arc, Alpha(hue, light * .8f), 9, true);
        DrawPolyline(arc, Alpha(Colors.White, light), 3.2f, true);
        Flare(b, hue, 35, light);
    }

    private void Freeze(Vector2 p, float t)
    {
        float radius = 36 + 48 * Ease(t * 2);
        float light = 1 - t * t;
        Color ice = MagicColor(Motif.Frost);
        Glow(p, 218, 250, Alpha(ice, light * .64f));
        for (int i = 0; i < 6; i++)
        {
            var v = Vector2.FromAngle((i + .5f) * Mathf.Tau / 6);
            var tip = p + v * radius;
            Facet(tip, v * (17 + 13 * light), 9 * light, ice, light);
            DrawLine(p, tip, Alpha(Bright, light), 3, true);
            var joint = p + v * radius * .57f;
            var side = v.Orthogonal() * radius * .21f;
            var outwards = joint + v * radius * .18f;
            DrawPolyline([outwards - side, joint, outwards + side], Alpha(Colors.White, light), 3, true);
            Spark(tip, 9 * light, Bright);
        }
        Sparks(p, Steel, t, 145, 13);
    }

    private void Eclipse(Vector2 p, Color hue, float radius, float t, float light)
    {
        Glow(p, radius * 3, radius * 3, Alpha(hue, light));
        DrawCircle(p, radius * .78f, Alpha(Shadow, light), antialiased: true);
        for (int i = 0; i < 3; i++)
        {
            float angle = i * Mathf.Tau / 3 + t * 6;
            var ray = Vector2.FromAngle(angle) * radius;
            DrawArc(p, radius, angle, angle + 1.77f, 24, Alpha(hue, light), 4, true);
            DrawArc(p, radius * .8f, angle, angle + 1.57f, 24, Alpha(Bright, light), 2, true);
            Spark(p + ray, 12 * light, Ivory);
        }
    }

    private void Bloom(Vector2 p, Color hue, float t, bool healing = false)
    {
        float light = Envelope(t, .17f, .5f);
        var root = p + Vector2.Down * 79;
        var end = p - Vector2.Down * 111;
        Glow(p, 227, 311, Alpha(hue, .62f * light));
        DrawEllipse(root, 84 * Ease(t), 19 * Ease(t), Alpha(hue, light), false, 2.6f, true);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var bend = Vector2.Right * (sign * 69);
            float head = Ease(1.45f * t);
            Ribbon(root, end, bend, .72f * t * t, head, hue, 20, light);
            for (int i = 0; i < 7; i++)
            {
                float u = .07f + i * .135f;
                if (head <= u) continue;
                var leaf = Curve(root, end, bend, u);
                var v = new Vector2(sign * (i % 2 == 0 ? 1 : -.55f), -.75f);
                float length = 12 * light * Ease((head - u) * 10);
                Facet(leaf + v * length, v * length, length * .51f, i % 2 == 0 ? hue : Gold, light);
            }
            Spark(Curve(root, end, bend, head), light * 16, Bright);
        }
        if (!healing) return;
        for (int i = 0; i < 8; i++)
        {
            var pos = root + new Vector2(55 * Mathf.Sin(i * 11 + t * 4), -(i * 39 % 58) - 154 * t);
            float size = (4 + i % 5) * light;
            DrawLine(pos - Vector2.Up * size, pos + Vector2.Up * size, Alpha(Bright, light), 3, true);
            DrawLine(pos - Vector2.Left * size, pos + Vector2.Left * size, Alpha(Bright, light), 3, true);
        }
    }

    private void Guard(Vector2 p, Color hue, float t)
    {
        float light = Envelope(t, .1f, .56f);
        float radius = 33 + 49 * Ease(t * 2);
        var crown = p - Vector2.Down * radius;
        var point = p + Vector2.Down * radius;
        Glow(p, 242, 260, Alpha(hue, .81f * light));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var top = p + new Vector2(.84f * sign, -.72f) * radius;
            var mid = p + new Vector2(.71f * sign, .37f) * radius;
            Color dark = Alpha(hue, light * .15f), bright = Alpha(hue, light * .65f);
            DrawPrimitive([crown, top, mid, point], [dark, bright, dark, bright], []);
            DrawPolyline([crown, top, mid, point], Alpha(hue, light), 5 * light, true);
            DrawPolyline([crown, top, mid, point], Alpha(Ivory, light), 1.8f, true);
            Facet(top, Vector2.Up * light * 16, 6, hue, light);
            for (int i = 0; i < 4; i++)
            {
                var blade = new Vector2(sign * 43, -26 + i * 6) * light;
                var origin = top.Lerp(mid, i * .23f);
                Facet(origin + blade * .72f, blade * (1 - i * .15f), 8, hue, light);
            }
        }
        Sparks(p, hue, t, 130, 14);
    }

    private void Wings(Vector2 p, Color hue, float t)
    {
        float light = Envelope(t, .14f, .48f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var root = p + Vector2.Right * sign * 39;
            for (int i = 0; i < 5; i++)
            {
                float spread = Ease((t - .028f * i) * 3);
                if (spread <= 0) break;
                var tip = root + new Vector2(sign * (119 - i * 16), -87 + 31 * i + t * 19) * spread;
                var bend = Vector2.Down * (14 + i * 3);
                Ribbon(root, tip, bend, 0, 1, hue, 26 - i * 2, light);
                Facet(tip, (tip - root - bend * 3).Normalized() * 15, 3, hue, light);
            }
        }
    }

    private void Undertow(Vector2 center, float t)
    {
        var hue = MagicColor(Motif.Tide);
        float light = Envelope(t, .18f, .56f);
        for (int i = 0; i < 3; i++)
        {
            float radius = (106 - i * 19) * (1 - .76f * t * t);
            DrawEllipse(center, radius, radius * .43f, Alpha(hue, light * .6f), false, 3, true);
            for (int j = 0; j < 7; j++)
            {
                var ray = Vector2.FromAngle(i + j * Mathf.Tau / 7 + 5 * t);
                var crest = center + ray * new Vector2(1, .43f) * radius;
                Facet(crest, ray.Orthogonal() * new Vector2(15, 7), 3, Cyan, light);
                var spray = crest + new Vector2(ray.X * 23, -70 - 17 * (j % 4)) * t;
                Spark(spray, (7 + i) * light, i == 0 ? Ivory : hue);
            }
        }
    }

    private void Empower(Cue cue, Vector2 p, float t)
    {
        bool Together(Cue c) => c.Id == cue.Id && c.Begin == cue.Begin;
        // One effect for the whole set of simultaneous grants. Healing and
        // cooldown changes supply their own animations when present.
        if (!ReferenceEquals(cue, _cues.Find(c => Together(c) && c.Kind == "buffed"))) return;
        if (_cues.Exists(c => Together(c) && c.Kind is "healed" or "skill_cooled" or "skill_refreshed")) return;
        var motif = SourceTheme(cue.Source);
        var hue = MagicColor(motif);
        if (_cues.Exists(c => Together(c) && c.Kind == "buffed" && c.Grant is { } grant &&
            (grant.Bonus.Stats.Armor > 0 || grant.Bonus.Flags.Contains(UnitFlag.DivineShield))))
            Guard(p, hue, t);
        else if (cue.Grant?.Bonus.Flags.Contains(UnitFlag.Quickstrike) == true)
            Wings(p, hue, t);
        else if (cue.Grant?.SetsDirection == true)
        {
            var aim = new Vector2(cue.Grant.Bonus.Stats.Direction * LaneStep, p.Y > AxisY ? -246 : 246);
            Trail(p, p + aim, 0, hue, t);
        }
        else
        {
            float light = Envelope(t);
            Glow(p, 208, 240, Alpha(hue, .67f * light));
            for (int i = 0; i < 12; i++)
            {
                var root = p + new Vector2(i * 43 % 131 - 65, i * 27 % 57 + 43);
                var tip = root - Vector2.Down * (125 + 19 * (i % 4));
                Ribbon(root, tip, Vector2.Zero, t * t, Ease(t), hue, 10, light);
                Spark(root.Lerp(tip, Ease(t)), (6 + i % 6) * light, Ivory);
            }
        }
    }

    private void MovementWake(Cue cue, Flight path)
    {
        float t = path.Progress;
        if (t <= 0) return;
        if (cue.Source == 0)
        {
            Trail(path.Start, path.End, path.Arch, Tone(Face(cue.Id)), t);
            return;
        }
        var theme = SourceTheme(cue.Source);
        var hue = MagicColor(theme);
        var bend = Vector2.Down * path.Arch;
        float light = Envelope(t);
        var normal = (path.End - path.Start).Orthogonal().Normalized();
        if (theme is Motif.Hunt or Motif.Prism)
        {
            // Silhouettes sample the same arc as the real unit. Only the
            // leading copy carries stats or a skill name.
            for (int i = 3; i > 0; i--)
            {
                float u = Math.Max(0, t - i * .105f);
                var point = Curve(path.Start, path.End, bend, u);
                var box = Center(point, new Vector2(130, 144) * (1 - i * .07f));
                DrawCardArt(Face(cue.Id).Illustration, box, Alpha(hue, light * (.58f - i * .12f)));
            }
        }
        if (theme is Motif.Prism or Motif.Tide)
        {
            var portal = t < .5f ? path.Start : path.End;
            float power = Mathf.Abs(1 - t * 2) * Envelope(cue.Progress(_elapsed), .13f, .13f);
            if (theme == Motif.Tide) Undertow(path.Start, t);
            Glow(portal, 168, 299, Alpha(hue, power));
            DrawEllipse(portal, 42, 105, Alpha(hue, power), false, 5, true);
            DrawEllipse(portal, 30, 90, Alpha(Bright, power), false, 2, true);
        }
        for (int i = -2; i <= 2; i++)
        {
            var side = normal * (i * 29);
            Ribbon(path.Start + side, path.End + side, bend * (1 + i * .22f),
                Math.Max(0, t - .68f), t, hue, i == 0 ? 67 : 14, light);
        }
        Flare(path.At, hue, 98, light);
    }
}
