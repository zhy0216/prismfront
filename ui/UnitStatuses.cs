using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private readonly record struct StatusMark(Glyph Symbol, Color Tint, string Hint, Vector2 Aim = default);
    private static readonly (UnitFlag Flag, StatusMark Mark)[] Conditions =
    [
        (UnitFlag.Stunned,      new(Glyph.Stun, new("91ecff"), "晕眩时无法出击或调遣。")),
        (UnitFlag.Silenced,     new(Glyph.Silence, new("e3afff"), "沉默使自身能力失效。")),
        (UnitFlag.DivineShield, new(Glyph.DivineShield, new("ffe386"), "圣盾可抵挡一次伤害。")),
        (UnitFlag.Taunt,        new(Glyph.Taunt, new("90caff"), "嘲讽只触发一次，后来换入的敌军不受影响。")),
        (UnitFlag.Feeble,       new(Glyph.Feeble, new("ff8378"), "虚弱使基地承受攻击溢伤。")),
        (UnitFlag.Quickstrike,  new(Glyph.Quickstrike, new("ffc461"), "快攻可抢在普通攻击前出手。")),
        (UnitFlag.HeroCrit,     new(Glyph.Hunt, new("ff8ab0"), "猎首使对英雄的攻击伤害翻倍。")),
        (UnitFlag.Fleeting,     new(Glyph.Fleeting, new("bbbcff"), "残影在战斗结束时消散。"))
    ];

    // Preview and impact cues use the same symbols as the persistent marks.
    // Use the effect itself, since the unit may also lose the condition in this batch.
    private static StatusMark? EffectMark(string? kind, Enchantment? grant)
    {
        UnitFlag? flag = kind switch
        {
            "stunned" => UnitFlag.Stunned,
            "silenced" => UnitFlag.Silenced,
            "shield_broken" => UnitFlag.DivineShield,
            "buffed" when grant?.Bonus.Flags is [var first, ..] => first,
            _ => null
        };
        if (flag == null) return null;
        foreach (var (key, mark) in Conditions)
            if (key == flag) return mark;
        return null;
    }

    private void EffectCaption(string text, Vector2 p, int size, float width, Color tint, StatusMark? mark,
        bool impact = false, float alpha = 1)
    {
        if (mark is { } status)
        {
            float icon = size + 2;
            width -= icon + 4;
            var font = impact ? _figures : _sans;
            float length = Math.Min(width, font.GetStringSize(text, fontSize: size).X);
            var at = p - Vector2.Right * (length + 4) * .5f;
            if (impact) Icon(status.Symbol, at + new Vector2(1, 2), icon, Alpha(Shadow, alpha));
            Icon(status.Symbol, at, icon, Alpha(status.Tint, alpha));
            p.X += (icon + 4) * .5f;
            tint = status.Tint;
        }
        if (impact) Hud(text, p.X + 1, p.Y + 2, size, Alpha(Shadow, alpha), width, true);
        Hud(text, p.X, p.Y, size, Alpha(tint, alpha), width, impact);
    }

    // The card and its popover share the same ordered marks. A summoned token
    // can die in the same batch, leaving only its printed traits to display.
    private IEnumerable<StatusMark> UnitMarks(Card card, JsonNode? unit)
    {
        var flags = unit?["flags"];
        foreach (var (flag, mark) in Conditions)
        {
            bool present = unit == null || flag == UnitFlag.Fleeting
                ? GameMatch.Definitions[card.Id].Flags.Contains(flag)
                : (bool?)flags?[flag.Name()] == true;
            if (present) yield return mark;
        }
        int direction = (int?)unit?["tags"]?["direction"] ?? 0;
        if (direction == 0) yield break;
        var aim = new Vector2(direction, (int?)unit?["owner"] == Seat ? -1 : 1);
        string side = direction < 0 ? "左斜攻" : "右斜攻";
        bool forced = (bool?)unit?["forcedDirection"] == true;
        yield return new(Glyph.Arrow, forced ? Steel : Cyan, forced ? $"受嘲讽影响，本次{side}。" : $"{side}，目标离场时改攻正面。", aim);
    }

    private static StatusMark? PassiveMark(JsonNode? unit) => (string?)unit?["cardId"] switch
    {
        "PF1_HERO_TEMPEST" => new(Glyph.Lightning, new("a5dfff"), ""),
        "PF1_HERO_SUN" => new(Glyph.Flame, new("ff985c"), ""),
        "PF1_HERO_FROST" when (int?)unit["passiveCooldown"] > 0 => new(Glyph.Wellspring, Aqua, ""),
        _ => null
    };

    // Stay against the edges of the artwork. Even a stack on a hero leaves
    // room for the crown, passive meter, name and combat numbers.
    private static readonly Vector2[] MarkCenters =
    [
        new(117, 22), new(117, 53), new(117, 84), new(16, 44), new(16, 75),
        new(47, 62), new(78, 62), new(86, 16), new(55, 16)
    ];

    private void StatusIcon(StatusMark mark, Vector2 p, float size)
    {
        if (mark.Symbol != Glyph.Arrow)
        {
            Icon(mark.Symbol, p, size, mark.Tint);
            return;
        }
        var d = mark.Aim * (size * .29f);
        var tip = p + d;
        float weight = size * .15f;
        DrawLine(p - d, tip, mark.Tint, weight, true);
        DrawPolyline([tip - new Vector2(1.52f * d.X, 0), tip, tip - new Vector2(0, 1.52f * d.Y)], mark.Tint, weight, true);
    }

    // Keep the card as the only hit target so a drag can start over any badge.
    private Glyph? _hoveredStatus;

    private void HighlightStatus(StatusMark mark, Rect2 box, Vector2? pointer, float cut)
    {
        if (pointer == null || !box.HasPoint(pointer.Value)) return;
        _hoveredStatus = mark.Symbol;
        Panel(box.Grow(1), Alpha(mark.Tint, .17f), Bright, cut, 2);
    }

    private void StatusBadge(StatusMark mark, Vector2 p, Vector2? pointer)
    {
        var box = Center(p, new(28, 28));
        Panel(box.Grow(1.6f), Alpha(Shadow, .88f), default, 9);
        Panel(box, mark.Tint.Darkened(.84f), mark.Tint, 8, 1.6f);
        Glow(p, 27, 27, Alpha(mark.Tint, .19f));
        HighlightStatus(mark, box, pointer, 8);
        StatusIcon(mark, p, 21);
    }

    private void PassiveMeter(StatusMark mark, JsonNode unit, Vector2? pointer)
    {
        bool spent = mark.Symbol == Glyph.Wellspring;
        Color hue = mark.Tint;
        if (mark.Symbol == Glyph.Flame)
        {
            string count = ((int?)unit["passiveUses"] ?? 0).ToString();
            float width = Math.Min(34, 12 * count.Length);
            var counter = Center(new(67, 98), new(32 + width, 23));
            Panel(counter, Alpha(Ink, .95f), hue, 7, 1.4f);
            HighlightStatus(mark, counter, pointer, 7);
            StatusIcon(mark, new(counter.Position.X + 13, 98), 19);
            Hud(count, 76, 98, 18, Ivory, width, bold: true);
            return;
        }
        float x = spent ? 67 : 49;
        var band = Center(new(67, 98), new(spent ? 24 : 62, 21));
        Panel(band, Alpha(Ink, .91f), Alpha(hue, .6f), 6);
        HighlightStatus(mark, band, pointer, 6);
        StatusIcon(mark, new(x, 98), 18);
        if (spent) return;
        int filled = (int?)unit["charges"] ?? 0;
        for (int i = 0; i < 3; i++)
        {
            var p = new Vector2(64 + i * 11, 98);
            bool active = i < filled;
            if (active) Glow(p, 22, 21, Alpha(hue, .62f));
            Diamond(p, 4, active ? hue : Ink, active ? Ivory : hue.Darkened(.35f), 1.38f, active ? .7f : 0);
        }
    }

    private readonly List<StatusMark> _marks = new(MarkCenters.Length);

    private void DrawUnitStatuses(Card card, Rect2 box, JsonNode? unit)
    {
        _marks.Clear();
        _marks.AddRange(UnitMarks(card, unit));
        var meter = PassiveMark(unit);
        if (_marks.Count == 0 && meter == null) return;
        float scale = box.Size.X / LaneWidth;
        Vector2? pointer = box.HasPoint(_pointer) && !BattleModal && CanReadCard ? (_pointer - box.Position) / scale : null;
        DrawSetTransform(box.Position, 0, Vector2.One * scale);
        float time = _clock + ((int?)unit?["id"] ?? 0) * .37f;
        foreach (var mark in _marks)
            StatusEffect(mark, time);
        if (meter is { } passive) PassiveMeter(passive, unit!, pointer);
        for (int i = 0; i < _marks.Count; i++)
            StatusBadge(_marks[i], MarkCenters[i], pointer);
        DrawSetTransformMatrix(Transform2D.Identity);
    }

    private void StatusEffect(StatusMark mark, float time)
    {
        // Effects are drawn in the portrait's local coordinates, so they ride
        // the unit through lunges, swaps, arrival scaling and the smaller draft row.
        float pulse = .5f + .5f * Mathf.Sin(2.7f * time);
        Color hue = mark.Tint;
        switch (mark.Symbol)
        {
            case Glyph.DivineShield:
                ShieldAura(hue, time, pulse);
                break;
            case Glyph.Stun:
                StunOrbit(hue, time);
                break;
            case Glyph.Silence:
                SilenceSeal(hue, pulse, time);
                break;
            case Glyph.Taunt:
                TauntFrame(hue, pulse);
                break;
            case Glyph.Feeble:
                Fractures(hue, pulse);
                break;
            case Glyph.Quickstrike:
                SpeedLines(hue, time);
                break;
        }
    }

    private void ShieldAura(Color hue, float time, float pulse)
    {
        // A hollow, faceted ward. Only the rim catches the travelling glint.
        ReadOnlySpan<Vector2> rim = [new(67, 6), new(125, 19), new(121, 65), new(105, 88),
            new(67, 105), new(29, 88), new(13, 65), new(9, 19), new(67, 6)];
        DrawColoredPolygon(rim[..8], Alpha(hue, .06f + .04f * pulse), [], null);
        DrawPolyline(rim, Alpha(new("f69830"), .36f + .18f * pulse), 9, true);
        DrawPolyline(rim, Alpha(hue, .92f), 2.3f, true);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var side = new Vector2(67 + sign * 55, 54);
            Glow(side, 47, 133, Alpha(hue, .34f + .24f * pulse));
            Facet(side, new(-sign * 2, 22), 3, hue, .88f);
        }
        float phase = time * 2.1f % 8;
        int edge = (int)phase;
        Spark(rim[edge].Lerp(rim[edge + 1], phase - edge), 9, Ivory);
        Spark(rim[4], 7 + 2 * pulse, hue);
    }

    private void StunOrbit(Color hue, float time)
    {
        var hub = new Vector2(71, 13);
        DrawEllipse(hub, 27, 7, Alpha(Shadow, .88f), false, 4, true);
        DrawEllipse(hub, 27, 7, hue, false, 1.6f, true);
        for (int i = 0; i < 3; i++)
        {
            var point = Vector2.FromAngle(time * 2.9f + i * Mathf.Tau / 3);
            var p = hub + point * new Vector2(27, 7);
            float size = 15 + 4 * point.Y;
            Glow(p, 35, 32, Alpha(hue, .73f));
            Icon(Glyph.Flare, p, size + 6, Ink);
            Icon(Glyph.Flare, p, size, Colors.White);
        }
        Glow(new(67, 92), 168, 48, new("44a6f397"));
        for (int i = 0; i < 9; i++)
        {
            float height = 7 + i * 7 % 10 + 2 * Mathf.Sin(i + time * 2);
            var axis = new Vector2((i - 4) * 1.1f, -height);
            Facet(new Vector2(13 + i * 13.5f, 102 + i % 3 * 2) + axis, axis, 5, hue, .65f);
        }
    }

    private void SilenceSeal(Color hue, float pulse, float time)
    {
        GradientBar(new(1, 15, 132, 95), new("21123645"), new("21123600"), true);
        var center = new Vector2(67, 73);
        Glow(center, 159, 66, Alpha(new("8f38ff"), .34f + .2f * pulse));
        for (int i = -4; i <= 4; i++)
        {
            var p = center + new Vector2(i * 14, -i * i * .86f);
            var along = new Vector2(1, -i * .12f).Normalized();
            var end = along * 5;
            var edge = along.Orthogonal() * 4;
            float sheen = .5f + .5f * Mathf.Sin(i * 1.1f - time * 3);
            ReadOnlySpan<Vector2> loop = [p - end + edge, p + end + edge, p + along * 9, p + end - edge,
                p - end - edge, p - along * 9, p - end + edge];
            DrawPolyline(loop, Alpha(Ink, .86f), 4, true);
            DrawPolyline(loop, hue.Lerp(Bright, sheen * .7f), 1.6f, true);
            if (i != 4) DrawLine(p + along * 4, p + along * 11, hue, 2.2f, true);
        }
        Diamond(center, 13, new("391b55"), hue, 1.08f);
        DrawCircle(center + Vector2.Up * 2, 3.3f, Bright, antialiased: true);
        DrawColoredPolygon([center + Vector2.Up * 3, center + new Vector2(3, 6), center + new Vector2(-3, 6)], Bright);
    }

    private void TauntFrame(Color hue, float pulse)
    {
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 Side(float x, float y) => new(67 + sign * x, y);
            Glow(Side(59, 57), 52, 129, Alpha(new("438bff"), .53f));
            Vector2[] plate = [Side(69, 17), Side(55, 34), Side(55, 78), Side(69, 103), Side(69, 70), Side(62, 58), Side(69, 46)];
            DrawColoredPolygon(plate, new("142c4ef2"));
            DrawPolyline([.. plate, plate[0]], hue, 1.7f, true);
            Facet(Side(59, 56), Vector2.Up * 23, 4, hue, 1);
            float x = 53 - 4 * pulse;
            DrawPolyline([Side(x, 46), Side(x - 7, 57), Side(x, 68)], hue, 3, true);
        }
    }

    private void Fractures(Color hue, float pulse)
    {
        Glow(new(67, 93), 155, 62, Alpha(new("f42934"), .36f + .25f * pulse));
        void Crack(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            ReadOnlySpan<Vector2> points = [a, b, c, d];
            DrawPolylineColors(points, [new("3e060000"), new("410c17cc"), new("410c17cc"), new("3e060000")], 5, true);
            DrawPolylineColors(points, [Alpha(hue, 0), hue, new("ffd1ab"), Alpha(hue, 0)], 1.7f, true);
        }
        Crack(new(1, 51), new(24, 76), new(19, 83), new(53, 105));
        Crack(new(27, 108), new(31, 91), new(33, 82), new(48, 74));
        Crack(new(130, 60), new(98, 82), new(103, 88), new(71, 107));
        Crack(new(86, 60), new(82, 78), new(94, 93), new(98, 108));
        Glow(new(24, 76), 35, 43, Alpha(hue, .32f + .49f * pulse));
        Glow(new(103, 88), 45, 31, Alpha(hue, .75f - .44f * pulse));
    }

    private void SpeedLines(Color hue, float time)
    {
        for (int i = 0; i < 6; i++)
        {
            float t = (time * .95f + .37f * i) % 1;
            var start = new Vector2(4 + i % 3 * 10 + i / 3 * 64, 106);
            var delta = new Vector2(41, -69 + i % 3 * 11);
            var tip = start + delta * t;
            float light = Envelope(t, .28f, .32f);
            var tail = start + delta * Math.Max(0, t - .55f);
            var across = delta.Orthogonal().Normalized() * 3;
            DrawPrimitive([tail, tip + across, tip - across],
                [Alpha(hue, 0), Alpha(hue, .4f * light), Alpha(hue, .4f * light)], []);
            DrawPolylineColors([tail, tip], [Alpha(hue, 0), Alpha(Ivory, light)], 2.3f, true);
            Spark(tip, 5 * light, Ivory);
        }
    }
}
