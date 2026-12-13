using Godot;

namespace Prismfront;

public partial class Front
{
    // Portraits live in the margin beside each battle line, away from the hand.
    private static readonly Rect2 ReserveArea = new(0, 317, 122, 224);

    private static Rect2 PortraitBox(bool mine, int index, int count)
    {
        float spacing = count > 2 ? 71 : 104;
        float size = count > 2 ? 44 : 70;
        float y = (mine ? 418 : 194) + (index - (count - 1) * .5f) * spacing;
        return Center(new(63, y), Vector2.One * size);
    }

    private void Reserve(bool mine)
    {
        int[] heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
        if (heroes.Length == 0) return;
        bool arranging = mine && DeploymentStage;
        bool withdrawing = arranging && _drag && _draft.ContainsValue(_selected) && ReserveArea.HasPoint(_pointer);
        if (withdrawing) Panel(ReserveArea.Grow(-6), Alpha(Aqua, .14f), Aqua, 12, 2);
        int next = arranging ? NextHero : 0;
        for (int i = 0; i < heroes.Length; i++)
        {
            int id = heroes[i];
            if (Returning(id) || ResolvingCombat && Before(id) == null) continue;
            var hero = Face(id);
            var box = PortraitBox(mine, i, heroes.Length);
            var p = box.GetCenter();
            var hit = box.Grow(7).GrowSide(Side.Bottom, 18);
            bool hover = hit.HasPoint(_pointer) && !_drag && _detail == null;
            int lane = arranging ? Location(_drag ? _projected : _draft, id) : -1;
            bool current = id == next && lane < 0;
            bool resting = (int?)Entity(id)["respawnAt"] > (int)View["round"]!;
            bool enabled = arranging && Eligible(id);
            Color hue = lane >= 0 ? Aqua : resting ? Mist : hero.Tint;
            if (current || hover)
            {
                Glow(p, 160, 153, Alpha(current ? Aqua : hue, .47f));
                Panel(box.Grow(7), Ink, hover || id == _selected ? Ivory : Gold, 9, 2);
            }
            Panel(box.Grow(3), Ink, hue, 5, 2);
            DrawTextureRectRegion(hero.Art, box, hero.Region, resting || lane >= 0 ? new Color(.52f, .55f, .59f) : Colors.White);
            if (arranging && Math.Max(Required, _draft.Count) > 1 && !resting)
            {
                var number = box.Position + new Vector2(3, 9);
                Diamond(number, 13, current ? Gold : Ink, current ? Ivory : hue, 1.13f);
                Text((i + 1).ToString(), number.X, number.Y - 1, 17, current ? Ink : Ivory, false);
            }
            if (current)
            {
                var tip = new Vector2(box.End.X + 18 + Mathf.Sin(_clock * 5) * 2, p.Y);
                DrawColoredPolygon([tip + new Vector2(0, -8), tip + new Vector2(8, 0), tip + new Vector2(0, 8)], Gold);
            }
            string state = lane >= 0 ? $"第 {lane + 1} 格" : resting ? $"第 {Entity(id)["respawnAt"]} 轮归队" : hero.Name;
            float y = box.End.Y + 16;
            Panel(Center(new(p.X, y), new(106, 23)), Alpha(Ink, .93f), default, 5);
            Text(state, p.X, y - 1, 16, current ? Ivory : hue, false, 101);
            _hits.Add(new(hit, () =>
            {
                if (enabled) ChooseHero(id);
                else if (arranging && CanArrange && next > 0 && DeploymentOrder.Contains(id)) Notify($"请先部署{Face(next).Name}");
                else _detail = hero;
            }, hero, enabled ? id : 0));
        }
    }

    private void DeploymentControls()
    {
        const int x = 1443;
        if (!Deploying)
        {
            Spark(new(x, 717), 16 + 4 * Mathf.Sin(_clock * 4), Gold);
            Text(_draft.Count > 0 ? "已确认部署" : "本轮无需部署", x, 772, 23, Aqua);
            Text("等待对手", x, 811, 19, Mist, false);
            return;
        }
        bool full = _draft.Count == Required;
        Text($"本轮部署    {_draft.Count} / {Required}", x, 655, 22, full ? Aqua : Ivory);
        Button(new(1311, 688, 128, 48), "自动补齐", FillDeployment, enabled: CanArrange && !full, size: 19);
        Button(new(1447, 688, 128, 48), "全部撤回", () =>
        {
            ResetDeployment();
            _selected = 0;
        }, enabled: CanArrange && _draft.Count > 0, size: 19);
        Button(new(1311, 755, 264, 67), "确认部署", PrimaryAction, true, CanArrange && full && _selected == 0, 25);
        Text(full ? "空格确认   ·   同时揭示" : "补齐后仍可调整站位", x, 855, 18, Mist, false);
    }

    // Only the public roster is visible here. No opponent placement is inferred.
    private void OpponentLineup()
    {
        int[] heroes = Zone(1 - Seat, "fountain");
        var panel = new Rect2(475, 119, 650, 156);
        Panel(panel, Alpha(Ink, .83f), Alpha(Gold, .67f), 17);
        Text("对手首发", 581, 179, 23, Ivory);
        Text("同时揭示站位", 581, 216, 17, Mist, false);
        DrawLine(new(687, 148), new(687, 246), Alpha(Gold, .56f));
        for (int i = 0; i < heroes.Length; i++)
        {
            var hero = Face(heroes[i]);
            float x = 904 + (i - (heroes.Length - 1) * .5f) * 190;
            var portrait = Center(new(x, 179), new(84, 84));
            bool hover = portrait.HasPoint(_pointer) && !_drag;
            Panel(portrait.Grow(3), Ink, hover ? Ivory : hero.Tint, 5);
            DrawTextureRectRegion(hero.Art, portrait, hero.Region);
            Text(hero.Name, x, 245, 19, hover ? Ivory : hero.Tint);
            _hits.Add(new(portrait.GrowSide(Side.Bottom, 39), () => _detail = hero, hero));
        }
    }

    private void DeploymentSlot(int lane, Rect2 box)
    {
        var area = DeploymentHit(lane);
        int actual = _draft.GetValueOrDefault(lane);
        int shown = _projected.GetValueOrDefault(lane);
        bool canDrop = _selected > 0 ? CanStage(_selected, lane) : CanArrange && _draft.Count < Required;
        bool hover = area.HasPoint(_pointer) && CanArrange;
        bool preview = _landing?.Lane == lane;
        var p = box.GetCenter();
        float pulse = .5f + .5f * Mathf.Sin(_clock * 4 + lane * .36f);
        Color edge = preview ? Ivory : shown > 0 ? Gold : canDrop ?
            Alpha(Aqua, hover ? 1 : .57f + .25f * pulse) : Alpha(Gold, .36f);
        if (preview) Glow(p, 249, 300, Alpha(Aqua, .56f));
        Panel(box.Grow(4), Alpha(Ink, .54f), edge, 14, preview ? 3 : 1.5f);
        if (shown != 0)
        {
            if (_placed is { } recent && (lane == recent.Lane || lane == recent.From) && !_drag)
            {
                float t = Clamp((_clock - recent.Time) / .32f);
                box = ScaleAt(box, 1 + .05f * Mathf.Sin(Mathf.Pi * t));
                Panel(box.Grow(3 + 14 * Ease(t)), default, Alpha(Gold, 1 - t), 13, 2);
            }
            PaintCard(Face(shown), box, lit: preview || hover, faded: _drag && shown == _selected && !preview);
            if (preview) Panel(box, Alpha(Aqua, .16f), Aqua, 10, 2);
            if (preview || hover && _selected == 0 && _hoverTime > .22f)
            {
                var tag = new Vector2(box.End.X - 31, box.Position.Y + 21);
                Panel(Center(tag, new(61, 30)), Alpha(Ink, .93f), preview ? Aqua : Gold, 6);
                Text(preview ? "预览" : "撤回", tag.X, tag.Y, 17, preview ? Aqua : Ivory);
            }
            else Spark(new(p.X, box.Position.Y + 3), 5 + pulse * 4, Gold);
        }
        else
        {
            Panel(box.Grow(-3), default, Alpha(edge, .4f), 11);
            if (canDrop)
            {
                Glow(p, 150, 222, Alpha(Aqua, hover ? .4f : .1f + pulse * .07f));
                Diamond(p, 18, Ink, edge);
                DrawLine(p - Vector2.Right * 7, p + Vector2.Right * 7, edge, 2, true);
                DrawLine(p - Vector2.Down * 7, p + Vector2.Down * 7, edge, 2, true);
            }
            else Diamond(p, 7, Ink, edge, 1.56f);
        }
        Card? card = actual > 0 ? Face(actual) : null;
        _hits.Add(new(area, () => ChooseLane(lane), card, CanArrange ? actual : 0, Slot: lane));
    }
}
