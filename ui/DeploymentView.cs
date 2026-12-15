using Godot;

namespace Prismfront;

public partial class Front
{
    // The left gutter also takes drops from the staged row to undo a placement.
    private static readonly Rect2 ReserveArea = new(0, 366, 112, 224);

    private static Rect2 PortraitBox(bool mine, int index, int count)
    {
        float spacing = count > 2 ? 71 : 104;
        float size = count > 2 ? 44 : 70;
        float y = Lane(mine, 0).GetCenter().Y - 10 + (index - (count - 1) * .5f) * spacing;
        return Center(new(60, y), Vector2.One * size);
    }

    private void Reserve(bool mine)
    {
        int[] heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
        if (heroes.Length == 0) return;
        bool arranging = mine && DeploymentStage;
        bool withdrawing = arranging && _drag && _draft.ContainsValue(_selected) && ReserveArea.HasPoint(_pointer);
        if (withdrawing) Plate(ReserveArea.Grow(-6), Alpha(Ally, .14f), Cyan, 2);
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
            bool recall = mine && Recalling && Active && TowerIntent("recall", id) != null;
            bool current = id == next && lane < 0 || recall && _selected == id;
            bool resting = (int?)Entity(id)["respawnAt"] > (int)View["round"]!;
            bool enabled = arranging && Eligible(id);
            Color hue = current || recall ? Cyan : resting || lane >= 0 ? Slate : Tone(hero);
            if (recall) Highlight(box, hover);
            if (current || hover) DrawStyleBox(_cardGlow, box);
            Painting(hero.Thumbnail, box, 8, resting && !recall || lane >= 0 ? .52f : 1);
            DrawPolyline([.. Clipped(box, 8), box.Position], hover ? Bright : hue, current ? 2 : 1, true);
            if (arranging && Math.Max(Required, _draft.Count) > 1 && !resting)
            {
                var number = box.Position + new Vector2(8, 9);
                Plate(Center(number, new(23, 23)), current ? Cyan : Ink, hue);
                Figure(i + 1, number.X, number.Y, 15, current ? Ink : hue);
            }
            if (current)
            {
                var tip = new Vector2(box.End.X + 9 + Mathf.Sin(_clock * 5) * 2, p.Y);
                DrawColoredPolygon([tip + new Vector2(0, -8), tip + new Vector2(8, 0), tip + new Vector2(0, 8)], Cyan);
            }
            string state = recall ? hero.Name : lane >= 0 ? $"第 {lane + 1} 格" : resting ? $"第 {Entity(id)["respawnAt"]} 轮归队" : hero.Name;
            float y = box.End.Y + 15;
            DrawRect(Center(new(p.X, y), new(102, 22)), Alpha(Ink, .85f));
            Hud(state, p.X, y, 15, current || lane >= 0 ? Cyan : hue, 101);
            _hits.Add(new(hit, () =>
            {
                if (recall) _selected = id;
                else if (enabled) ChooseHero(id);
                else if (arranging && CanArrange && next > 0 && DeploymentOrder.Contains(id)) Notify($"请先部署{Face(next).Name}");
                else _detail = hero;
            }, hero, enabled || recall ? id : 0));
        }
    }

    private void DeploymentControls()
    {
        const int x = 1426;
        if (!Deploying)
        {
            Hud(_draft.Count > 0 ? "已确认部署" : "本轮无需部署", x, 693, 21, Cyan);
            CommandButton(PassButton, "等待对手", PrimaryAction, true, false, 24);
            return;
        }
        bool ready = DraftReady;
        bool defer = ready && NextHero != 0;
        Hud($"本轮部署    {_draft.Count} / {DeploymentOrder.Count()}", x, 642, 19, ready ? Cyan : Muted);
        CommandButton(new(1302, 668, 119, 52), "自动补齐", FillDeployment, enabled: CanArrange && !ready, size: 18);
        CommandButton(new(1431, 668, 119, 52), "全部撤回", () =>
        {
            ResetDeployment();
            _selected = 0;
        }, enabled: CanArrange && _draft.Count > 0, size: 18);
        CommandButton(PassButton, defer && _draft.Count == 0 ? "暂缓部署" : "确认部署", PrimaryAction,
            true, CanArrange && ready && _selected == 0, 25);
        Hud(defer ? "确认后未部署英雄顺延" : ready ? "空格确认   ·   同时揭示" : "补齐后仍可调整站位", x, 832, 16, Muted);
    }

    // The public pair stays in a separate panel until both sides reveal their positions.
    private void OpponentLineup()
    {
        int[] heroes = Zone(1 - Seat, "fountain");
        foreach (int lane in new[] { 0, 1, 2, 6, 7, 8 }) EmptySlot(Lane(false, lane));
        var panel = Lane(false, 3).Merge(Lane(false, 5));
        Plate(panel, new("0a1b2ad9"), new("416176"));
        Hud("对手首发", 800, 203, 21, Bright);
        DrawLine(new(748, 224), new(852, 224), SlateEdge);
        Hud("同时揭示站位", 800, 246, 15, Muted);
        for (int i = 0; i < heroes.Length; i++)
        {
            var hero = Face(heroes[i]);
            float x = 800 + (i - (heroes.Length - 1) * .5f) * 278;
            var box = Center(new(x, 208), new(114, 114));
            bool hover = box.HasPoint(_pointer) && !_drag;
            Painting(hero.Thumbnail, box, 13, hover ? 1.25f : 1.05f);
            DrawPolyline([.. Clipped(box, 13), box.Position], Tone(hero), 1, true);
            Crown(box.Position, .87f, Tone(hero));
            Hud(hero.Name, x, 286, 17, hover ? Cyan : Bright);
            _hits.Add(new(box.GrowSide(Side.Bottom, 35), () => _detail = hero, hero));
        }
    }

    private void DeploymentSlot(int lane, Rect2 box, int occupant)
    {
        var area = DeploymentHit(lane);
        int actual = _draft.GetValueOrDefault(lane);
        int shown = _projected.GetValueOrDefault(lane);
        bool canDrop = CanStage(StagingHero, lane);
        bool hover = area.HasPoint(_pointer) && CanArrange;
        bool preview = _landing?.Lane == lane;
        if (shown != 0)
        {
            if (_placed is { } recent && (lane == recent.Lane || lane == recent.From) && !_drag)
            {
                float t = Clamp((_clock - recent.Time) / .32f);
                box = ScaleAt(box, 1 + .05f * Mathf.Sin(Mathf.Pi * t));
                Plate(box.Grow(3 + 14 * Ease(t)), default, Alpha(Cyan, 1 - t), 2);
            }
            UnitCard(Face(shown), box, lit: preview || hover, faded: _drag && shown == _selected && !preview);
            if (preview) Highlight(box, true);
            if (preview || hover && _selected == 0 && _hoverTime > .22f)
            {
                var tag = new Vector2(box.End.X - 28, box.Position.Y + 20);
                Plate(Center(tag, new(56, 27)), Ink, Cyan);
                Hud(preview ? "预览" : "撤回", tag.X, tag.Y, 16, Cyan);
            }
        }
        else if (occupant != 0) UnitCard(Face(occupant), box, DisplayUnit(occupant), hover);
        else EmptySlot(box, canDrop);
        if (occupant != 0)
        {
            string label = shown == 0 ? "可顶替" : $"弹回{Face(occupant).Name}";
            Hud(label, box.GetCenter().X, box.End.Y + 21, 16, shown == 0 ? Cyan : Gold, box.Size.X);
        }
        Card? card = actual > 0 ? Face(actual) : occupant > 0 ? Face(occupant) : null;
        _hits.Add(new(area, () => ChooseLane(lane), card, CanArrange ? actual : 0, Slot: lane,
            Unit: actual == 0 ? occupant : 0));
    }
}
