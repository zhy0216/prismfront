using Godot;

namespace Prismfront;

public partial class Front
{
    private static readonly Rect2 ReserveArea = new(545, 620, 510, 280);

    private static Rect2 DeploymentCardBox(bool hero, int n, int total)
    {
        float step = hero ? 166 : Math.Min(103, 413f / Math.Max(1, total - 1));
        float x = (hero ? 800 : 273) + (n - .5f * (total - 1)) * step;
        return Center(new(x, hero ? 774 : 761), hero ? new(144, 204) : new(97, 143));
    }

    private void DeploymentRack()
    {
        int[] heroes = Zone(Seat, "fountain");
        int hoverId = ReserveHover(heroes);
        PreviewDeployment(hoverId);
        DeploymentHand(DeploymentColors(hoverId));
        bool withdrawing = _drag && _draft.ContainsValue(_selected) && ReserveArea.HasPoint(_pointer);
        Glow(new(800, 772), 760, 435, Alpha(withdrawing ? Aqua : Gold, withdrawing ? .36f : .12f));
        foreach (int edge in new[] { 545, 1055 })
        {
            DrawLine(new(edge, 648), new(edge, 873), Alpha(Gold, .6f));
            Diamond(new(edge, 648), 4, Ink, Gold, 1.5f);
            Diamond(new(edge, 873), 4, Ink, Gold, 1.5f);
        }
        if (withdrawing) Panel(ReserveArea.Grow(-8), Alpha(Aqua, .08f), Aqua, 14, 2);
        string label = withdrawing ? "松开撤回" : _chosenLane >= 0 ? $"选择英雄   ·   第 {_chosenLane + 1} 格" : "复燃泉   ·   英雄部署";
        Text(label, 800, 644, 22, withdrawing ? Aqua : Gold);
        if (heroes.Length == 0) Text("承光者已出战", 800, 769, 20, Mist, false);
        for (int i = 0; i < heroes.Length; i++)
        {
            int id = heroes[i];
            if (Returning(id)) continue;
            var card = Face(id);
            var box = DeploymentCardBox(true, i, heroes.Length);
            bool enabled = Eligible(id);
            int lane = Location(_projected, id);
            bool hover = box.HasPoint(_pointer) && !_drag && _detail == null;
            bool held = id == _selected;
            float lift = held && !_drag || hover && enabled ? 8 : 0;
            var b = RackMotion(id, true, Offset(box, 0, -lift));
            b = Offset(b, 0, 112 * (1 - Ease(DrawProgress(id))));
            PaintCard(card, b, lit: held || hover && enabled, faded: !enabled || lane >= 0 || held && _drag);
            string? state = lane >= 0 ? $"第 {lane + 1} 格" :
                (int?)Entity(id)["respawnAt"] is int round && round > (int)View["round"]! ? $"第 {round} 轮归队" : null;
            if (state != null)
            {
                var p = b.GetCenter() + Vector2.Up * 12;
                var hue = lane >= 0 ? Aqua : Gold;
                Panel(Center(p, new(122, 37)), Alpha(Ink, .94f), hue);
                Text(state, p.X, p.Y - 1, 18, hue);
            }
            _hits.Add(new(box.Merge(b), () =>
            {
                if (enabled) ChooseHero(id);
                else _detail = card;
            }, card, enabled ? id : 0));
        }
    }

    private void DeploymentHand(HashSet<string> colors)
    {
        var hand = Zone(Seat, "hand");
        int unlocked = hand.Count(id => colors.Contains(Face(id).Faction));
        Text($"手牌   ·   解锁预览  {unlocked} / {hand.Length}", 273, 652, 20, unlocked > 0 ? Aqua : Mist);
        if (hand.Length == 0) Text("暂无手牌", 273, 767, 20, Mist, false);
        int focus = 0;
        Rect2 large = default;
        for (int i = 0; i < hand.Length; i++)
        {
            int id = hand[i];
            var card = Face(id);
            var box = DeploymentCardBox(false, i, hand.Length);
            bool hover = box.HasPoint(_pointer) && !_drag && _detail == null &&
                (i == hand.Length - 1 || !DeploymentCardBox(false, i + 1, hand.Length).HasPoint(_pointer));
            bool open = colors.Contains(card.Faction);
            var b = RackMotion(id, false, Offset(box, 0, hover ? -12 : open ? -6 : 0));
            float t = DrawProgress(id);
            if (t <= 0) continue;
            if (t < 1) b = Center(new Vector2(1455, 614).Lerp(b.GetCenter(), Ease(t)), b.Size * (.25f + .75f * Ease(t)));
            if (hover && t == 1 && !Busy)
            {
                focus = id;
                large = Center(new(Math.Clamp(b.GetCenter().X, 71, 475), 755), new(119, 170));
            }
            else PaintCard(card, b, Entity(id), open, !open);
            if (t == 1)
            {
                var p = new Vector2(box.GetCenter().X, 855);
                if (hand.Length <= 7) Text(open ? "解锁" : "待解锁", p.X, p.Y, 16, open ? Aqua : Mist, false);
                else Diamond(p, 6, open ? card.Tint : Ink, open ? Aqua : Mist);
            }
            _hits.Add(new(box.Merge(b), () => _detail = card, card));
        }
        // Keep the original hit regions stable when the hand overlaps.
        if (focus != 0) PaintCard(Face(focus), large, Entity(focus), lit: true);
    }

    private void DeploymentControls()
    {
        const int x = 1327;
        if (!Deploying)
        {
            Spark(new(x, 728), 16 + 4 * Mathf.Sin(_clock * 4), Gold);
            Text(_draft.Count > 0 ? "已确认部署" : "本轮无需部署", x, 783, 25, Aqua);
            Text("等待对手", x, 825, 19, Mist, false);
            return;
        }
        bool full = _draft.Count == Required;
        Text($"本轮部署    {_draft.Count} / {Required}", x, 656, 23, full ? Aqua : Ivory);
        Button(new(1142, 689, 178, 48), "自动补齐", FillDeployment, enabled: CanArrange && !full, size: 20);
        Button(new(1334, 689, 178, 48), "全部撤回", () =>
        {
            ResetDeployment();
            _selected = 0;
        }, enabled: CanArrange && _draft.Count > 0, size: 20);
        Button(new(1142, 758, 370, 69), "确认部署", PrimaryAction, true, CanArrange && full && _selected == 0, 26);
        Text(full ? "空格确认   ·   双方同时揭示" : "补齐后仍可调整站位", x, 858, 18, Mist, false);
    }

    // Only the public roster is visible here. No opponent placement is inferred.
    private void OpponentLineup()
    {
        int[] heroes = Zone(1 - Seat, "fountain");
        var panel = new Rect2(378, 119, 844, 156);
        Panel(panel, Alpha(Ink, .83f), Alpha(Gold, .67f), 17);
        Text("对手阵容", 492, 179, 23, Ivory);
        Text("同时揭示站位", 492, 216, 17, Mist, false);
        DrawLine(new(595, 148), new(595, 246), Alpha(Gold, .56f));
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
        bool chosen = _chosenLane == lane;
        bool preview = _landing?.Lane == lane;
        var p = box.GetCenter();
        float pulse = .5f + .5f * Mathf.Sin(_clock * 4 + lane * .36f);
        Color edge = chosen || preview ? Ivory : shown > 0 ? Gold : canDrop ?
            Alpha(Aqua, hover ? 1 : .57f + .25f * pulse) : Alpha(Gold, .36f);
        if (preview || chosen) Glow(p, 249, 300, Alpha(Aqua, .56f));
        Panel(box.Grow(4), Alpha(Ink, .54f), edge, 14, preview || chosen ? 3 : 1.5f);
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
            else if (hover && _selected == 0 && _hoverTime > .22f)
            {
                var tag = new Vector2(box.End.X - 31, box.Position.Y + 21);
                Panel(Center(tag, new(61, 30)), Alpha(Ink, .93f), Gold, 6);
                Text("撤回", tag.X, tag.Y, 17, Ivory);
            }
            else Spark(new(p.X, box.Position.Y + 3), 5 + pulse * 4, Gold);
        }
        else
        {
            Panel(box.Grow(-3), default, Alpha(edge, .4f), 11);
            if (canDrop)
            {
                Glow(p, 150, 222, Alpha(Aqua, chosen || hover ? .4f : .1f + pulse * .07f));
                var marker = p + Vector2.Up * (chosen || hover ? 16 : 0);
                Diamond(marker, 18, Ink, edge);
                DrawLine(marker - Vector2.Right * 7, marker + Vector2.Right * 7, edge, 2, true);
                DrawLine(marker - Vector2.Down * 7, marker + Vector2.Down * 7, edge, 2, true);
                if (chosen || hover) Text("选择英雄", p.X, p.Y + 23, 18, Ivory);
            }
            else Diamond(p, 7, Ink, edge, 1.56f);
        }
        Card? card = actual > 0 ? Face(actual) : null;
        _hits.Add(new(area, () => ChooseLane(lane), card, CanArrange ? actual : 0, Slot: lane));
    }
}
