using Godot;

namespace Prismfront;

public partial class Front
{
    private static Rect2 DeploymentConfirm => Center(ScreenRect.GetCenter(), new(228, 54));
    private static Rect2 DeploymentFill => Center(ScreenRect.GetCenter() + Vector2.Left * 200, new(138, 48));
    private static Rect2 DeploymentReset => Center(ScreenRect.GetCenter() + Vector2.Right * 200, new(138, 48));
    private Rect2 ReserveArea => Center(new(56, Lane(true, 0).GetCenter().Y), new(112, 174));

    private Rect2 PortraitBox(bool mine, int index, int count)
    {
        bool compact = count > 2 || DeploymentStage && count > 1;
        float spacing = compact ? 71 : 104;
        float size = compact ? 44 : 70;
        float y = Lane(mine, 0).GetCenter().Y - 10 + (index - (count - 1) * .5f) * spacing;
        if (mine && DeploymentStage && count > 2) y -= 30;
        return Center(new(60, y), Vector2.One * size);
    }

    private void Reserve(bool mine)
    {
        int[] heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
        if (mine && DeploymentStage)
        {
            if (_drag && _draft.ContainsValue(_selected))
            {
                bool over = ReserveArea.HasPoint(_pointer);
                Plate(ReserveArea.Grow(-6), over ? new("155555") : Ink, over ? Cyan : SlateEdge, 2);
                Hud("撤回", 56, ReserveArea.GetCenter().Y, 19, over ? Cyan : Bright);
                return;
            }
            // Never duplicate an offered or staged hero in the fountain.
            heroes = heroes.Except(DeploymentOrder).Except(_draft.Values).ToArray();
        }
        for (int i = 0; i < heroes.Length; i++)
        {
            int id = heroes[i];
            if (Returning(id) || ResolvingCombat && Before(id) == null) continue;
            var hero = Face(id);
            var box = PortraitBox(mine, i, heroes.Length);
            var p = box.GetCenter();
            var hit = box.Grow(7).GrowSide(Side.Bottom, 18);
            bool hover = hit.HasPoint(_pointer) && !_drag && _detail == null;
            bool recall = mine && Recalling && Active && TowerIntent("recall", id) != null;
            bool current = recall && _selected == id;
            bool resting = (int?)Entity(id)["respawnAt"] > (int)View["round"]!;
            Color hue = recall ? Cyan : resting ? Slate : Tone(hero);
            if (recall) Highlight(box, hover);
            if (current || hover) DrawStyleBox(_cardGlow, box);
            Painting(hero.Thumbnail, box, 8, resting && !recall ? .52f : 1);
            DrawPolyline([.. Clipped(box, 8), box.Position], hover ? Bright : hue, current ? 2 : 1, true);
            if (current)
            {
                var tip = new Vector2(box.End.X + 9 + Mathf.Sin(_clock * 5) * 2, p.Y);
                DrawColoredPolygon([tip + new Vector2(0, -8), tip + new Vector2(8, 0), tip + new Vector2(0, 8)], Cyan);
            }
            string state = Entity(id)["deploymentBuff"] != null ? "快速部署 +2攻" :
                resting && !recall ? $"第 {Entity(id)["respawnAt"]} 轮归队" : hero.Name;
            float y = box.End.Y + 15;
            DrawRect(Center(new(p.X, y), new(102, 22)), Alpha(Ink, .85f));
            Hud(state, p.X, y, 15, hue, 101);
            _hits.Add(new(hit, () =>
            {
                if (recall) _selected = id;
                else _detail = hero;
            }, hero, recall ? id : 0, Unit: id));
        }
    }

    private void FloatingHero(int id, int index, int count)
    {
        var hero = Face(id);
        var center = ScreenRect.GetCenter() + new Vector2((index - (count - 1) * .5f) * 306, -102);
        // Keep the hit box still as the portrait bobs, including at its edges.
        var hit = Center(center, new(282, 126));
        bool hover = CanArrange && !_drag && hit.HasPoint(_pointer);
        bool selected = _selected == id;
        float lift = hover || selected ? 5 : Mathf.Sin(_clock * 2.6f + index * 1.4f) * 3;
        var box = Center(center + Vector2.Up * lift, new(274, 110));
        var p = box.Position;
        var hue = Tone(hero);
        var edge = selected || hover ? Cyan : hue;
        var outline = Clipped(box, 16);
        Glow(center, 420, 184, Alpha(edge, hover || selected ? .42f : .22f));
        DrawStyleBox(_cardShadow, Offset(box, 0, 6));
        DrawColoredPolygon(outline, new("102434"));
        var portrait = new Rect2(p + Vector2.One, new(108, 108));
        Painting(hero.Thumbnail, portrait, 8, hover ? 1.25f : 1.1f);
        Crown(p, 1, hue);
        DrawPolyline([.. outline, p], edge, selected || hover ? 3 : 1.5f, true);
        DrawRect(new(p.X, box.End.Y - 4, box.Size.X, 4), hue);
        float x = p.X + 191;
        Hud(hero.Name, x, p.Y + 23, 23, Bright, 146);
        Stats(hero, Center(new(x, p.Y + 55), new(134, 38)));
        var grip = new Vector2(x - 44, p.Y + 87);
        for (int i = 0; i < 6; i++)
            DrawCircle(grip + new Vector2(i % 2 * 6, i / 2 * 5 - 5), 1.7f, Cyan, antialiased: true);
        Hud(selected ? "选择落点" : "拖动部署", x + 10, grip.Y, 17, Cyan);
        if (_drag && selected) DrawColoredPolygon(outline, Alpha(Ink, .64f));
        _hits.Add(new(hit, () => ChooseHero(id), hero, CanArrange ? id : 0));
    }

    private void DeploymentControls()
    {
        var center = DeploymentConfirm.GetCenter();
        if (!Deploying)
        {
            Hud(_draft.Count > 0 ? "已确认部署" : "本轮无需部署", center.X, center.Y - 90, 25, Cyan);
            CommandButton(DeploymentConfirm, "等待对手", PrimaryAction, true, false, 23);
            return;
        }

        int[] pending = DeploymentOrder.Where(id => !_draft.ContainsValue(id)).ToArray();
        for (int i = 0; i < pending.Length; i++) FloatingHero(pending[i], i, pending.Length);
        if (pending.Length == 0)
        {
            Hud("站位就绪", center.X, center.Y - 120, 28, Cyan, bold: true);
            Hud("可继续调整站位，或按空格确认", center.X, center.Y - 76, 18, Bright);
        }
        bool ready = DraftReady;
        string action = !ready ? $"确认部署   {_draft.Count} / {_draft.Count + pending.Length}" :
            _draft.Count == 0 ? "暂缓部署" : "确认部署";
        CommandButton(DeploymentConfirm, action, PrimaryAction, true, CanConfirmDeployment, 23);
        CommandButton(DeploymentFill, "自动补齐", FillDeployment, enabled: CanArrange && !ready, size: 18);
        CommandButton(DeploymentReset, "全部撤回", () =>
        {
            ResetDeployment();
            _selected = 0;
        }, enabled: CanArrange && _draft.Count > 0, size: 18);
    }

    // The public pair stays in a separate panel until both sides reveal their positions.
    private void OpponentLineup()
    {
        int[] heroes = Zone(1 - Seat, "fountain");
        foreach (int lane in new[] { 0, 1, 2, 6, 7, 8 }) EmptySlot(Lane(false, lane));
        var panel = Lane(false, 3).Merge(Lane(false, 5));
        Plate(panel, new("0a1b2ad9"), new("416176"));
        Hud("对手首发", 800, 189, 21, Bright);
        DrawLine(new(748, 209), new(852, 209), SlateEdge);
        Hud("同时揭示站位", 800, 230, 15, Muted);
        for (int i = 0; i < heroes.Length; i++)
        {
            var hero = Face(heroes[i]);
            float x = 800 + (i - (heroes.Length - 1) * .5f) * 278;
            var box = Center(new(x, 191), new(96, 96));
            bool hover = box.HasPoint(_pointer) && !_drag;
            Painting(hero.Thumbnail, box, 13, hover ? 1.25f : 1.05f);
            DrawPolyline([.. Clipped(box, 13), box.Position], Tone(hero), 1, true);
            Crown(box.Position, .87f, Tone(hero));
            Hud(hero.Name, x, 257, 17, hover ? Cyan : Bright);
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
        Card? card = actual > 0 ? Face(actual) : occupant > 0 ? Face(occupant) : null;
        _hits.Add(new(area, () => ChooseLane(lane), card, CanArrange ? actual : 0, Slot: lane,
            Unit: actual == 0 ? occupant : 0));
    }
}
