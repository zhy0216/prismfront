using Godot;

namespace Prismfront;

public partial class Front
{
    private static Rect2 DeploymentFill => TowerButton.GrowSide(Side.Right, -TowerButton.Size.X / 2 - 4);
    private static Rect2 DeploymentReset => TowerButton.GrowSide(Side.Left, -TowerButton.Size.X / 2 - 4);
    private Rect2 ReserveArea => Center(new(56, Lane(true, 0).GetCenter().Y), new(112, 174));
    private IEnumerable<Hit> FloatingHeroHits => _hits.Where(h => h.Source > 0 && h.Card is { Hero: true } && h.Slot < 0);

    private Rect2 PortraitBox(bool mine, int index, int count)
    {
        if (count > 3)
        {
            int rows = (count + 1) / 2;
            float step = Math.Min(71, 206f / rows);
            float row = index / 2 - (rows - 1) * .5f;
            return Center(new(32 + index % 2 * 56, Lane(mine, 0).GetCenter().Y - 8 + row * step),
                Vector2.One * Math.Min(42, step * .68f));
        }
        bool compact = count > 2;
        float spacing = compact ? 71 : 104;
        float size = compact ? 44 : 70;
        float y = Lane(mine, 0).GetCenter().Y - 10 + (index - (count - 1) * .5f) * spacing;
        return Center(new(60, y), Vector2.One * size);
    }

    private void Reserve(bool mine)
    {
        int[] heroes = Zone(mine ? Seat : 1 - Seat, "fountain");
        // Leave this line free for an opponent's name or the AI difficulty.
        if (!mine && DeploymentStage && (int)View["round"]! == 1 && PlayerLabel(false) == null)
            Hud("对手首发", 60, 105, 16, Bright);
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
            bool grid = heroes.Length > 3;
            var hit = grid ? box.Grow(2).GrowSide(Side.Bottom, box.Size.Y * .34f)
                : box.Grow(7).GrowSide(Side.Bottom, 18);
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
            if (grid && resting && !recall) state = $"第{Entity(id)["respawnAt"]}轮";
            float height = grid ? Math.Min(17, box.Size.Y * .42f) : 22;
            float width = grid ? 54 : 102;
            float y = box.End.Y + (grid ? height / 2 : 15);
            DrawRect(Center(new(p.X, y), new(width, height)), Alpha(Ink, .85f));
            Hud(state, p.X, y, grid ? (int)(height * .8f) : 15, hue, width - 1);
            _hits.Add(new(hit, () =>
            {
                if (recall) _selected = id;
                else _detail = hero;
            }, hero, recall ? id : 0, Unit: id));
        }
    }

    private const float OfferStep = 306;

    // Offers stay full size even on an eleven-lane board. Check their entire
    // footprint so placing one hero never moves the others to a different row.
    private bool CompactOffers(int count)
    {
        if (count >= 4) return true;
        var enemy = View["slots"]![1 - Seat]!;
        var offers = Center(new(800, Lane(false, 0).GetCenter().Y), new(OfferStep * count, 126));
        for (int i = 0; i < LaneCount; i++)
            if (enemy[i] != null && offers.Intersects(Lane(false, i))) return true;
        return false;
    }

    // Fallen heroes revive at full health. A bounced hero keeps its wounds.
    private Card DeploymentFace(int id)
    {
        var hero = Face(id);
        var unit = Entity(id);
        var stats = unit["tags"]!;
        int health = UnitHealth(hero, unit);
        if (health == 0) health = (int)stats["health"]!;
        if (health == hero.Health && unit["enchants"] == null && unit["deploymentBuff"] == null) return hero;
        var bonus = (string?)unit["deploymentBuff"] is string buff
            ? GameMatch.EnchantmentDefinitions[buff].Bonus.Stats : default;
        return hero with
        {
            Attack = (int)stats["atk"]! + bonus.Attack,
            Health = health + bonus.Health,
            Armor = (int)stats["armor"]! + bonus.Armor
        };
    }

    private void FloatingHero(int id, int index, int count, bool compact)
    {
        var hero = DeploymentFace(id);
        float offset = index - (count - 1) * .5f;
        float step = Math.Min(334, 1336f / count);
        var center = compact ? new Vector2(800 + offset * step, (Lane(true, 0).End.Y + HandBox(0, 1).Position.Y) / 2)
            : new Vector2(800 + offset * OfferStep, Lane(false, 0).GetCenter().Y);
        // Keep the hit box still as the portrait bobs, including at its edges.
        var hit = Center(center, compact ? new(step - 14, 50) : new(282, 126));
        bool hover = CanArrange && !_drag && hit.HasPoint(_pointer);
        bool selected = _selected == id;
        float lift = hover || selected ? 5 : Mathf.Sin(_clock * 2.6f + index * 1.4f) * 3;
        var box = Center(center + Vector2.Up * (compact ? .4f * lift : lift), compact ? new(step - 22, 46) : new(274, 110));
        var p = box.Position;
        var hue = Tone(hero);
        var edge = selected || hover ? Cyan : hue;
        var outline = Clipped(box, compact ? 10 : 16);
        Glow(center, 420, box.Size.Y + 74, Alpha(edge, hover || selected ? .42f : .25f));
        DrawStyleBox(_cardShadow, Offset(box, 0, 5));
        DrawColoredPolygon(outline, new("102434"));
        var portrait = new Rect2(p + Vector2.One, Vector2.One * (box.Size.Y - 2));
        Painting(hero.Thumbnail, portrait, 8, hover ? 1.25f : 1.1f);
        DrawPolyline([.. outline, p], edge, selected || hover ? 3 : 1.5f, true);
        DrawRect(new(p.X, box.End.Y - 3, box.Size.X, 3), hue);
        Vector2 grip;
        if (count > 4)
        {
            float width = box.Size.X - 51;
            float x = p.X + 48 + width / 2;
            Hud(hero.Name, x, p.Y + 11, 16, Bright, width);
            Stats(hero, Center(new(x, p.Y + 32), new(Math.Min(90, width), 24)));
            grip = default;
        }
        else if (compact)
        {
            Hud(hero.Name, p.X + 107, p.Y + 22, 20, Bright, 107);
            Stats(hero, Center(p + new Vector2(226, 22), new(122, 35)));
            grip = p + new Vector2(293, 22);
        }
        else
        {
            Crown(p, 1, hue);
            float x = p.X + 191;
            Hud(hero.Name, x, p.Y + 23, 23, Bright, 146);
            Stats(hero, Center(new(x, p.Y + 55), new(134, 38)));
            grip = new(x - 44, p.Y + 87);
            Hud(selected ? "选择落点" : "拖动部署", x + 10, grip.Y, 17, Cyan);
        }
        for (int i = 0; i < 6 && count <= 4; i++)
            DrawCircle(grip + new Vector2(i % 2 * 6, i / 2 * 5 - 5), 1.7f, Cyan, antialiased: true);
        if (_drag && selected) DrawColoredPolygon(outline, Alpha(Ink, .64f));
        _hits.Add(new(hit, () => ChooseHero(id), hero, CanArrange ? id : 0));
    }

    private void DeploymentControls()
    {
        var center = PassButton.GetCenter();
        if (!Deploying)
        {
            Hud(_draft.Count > 0 ? "已确认部署" : "本轮无需部署", center.X, TowerButton.GetCenter().Y, 21, Cyan);
            CommandButton(PassButton, "等待对手", PrimaryAction, true, false, 25);
            return;
        }

        int[] pending = DeploymentOrder.Where(id => !_draft.ContainsValue(id)).ToArray();
        int total = _draft.Count + pending.Length;
        bool compact = pending.Length > 0 && CompactOffers(total);
        for (int i = 0; i < pending.Length; i++) FloatingHero(pending[i], i, pending.Length, compact);
        bool ready = DraftReady;
        string action = !ready ? $"确认部署   {_draft.Count} / {total}" :
            _draft.Count == 0 ? "暂缓部署" : "确认部署";
        CommandButton(PassButton, action, PrimaryAction, true, CanConfirmDeployment, 23);
        CommandButton(DeploymentFill, "自动补齐", FillDeployment, enabled: CanArrange && !ready, size: 18);
        CommandButton(DeploymentReset, "全部撤回", () =>
        {
            ResetDeployment();
            _selected = 0;
        }, enabled: CanArrange && _draft.Count > 0, size: 18);
        if (CanConfirmDeployment)
            Hud(_draft.Count == 0 ? "空格暂缓部署" : "站位就绪    ·    空格确认", center.X, 832, 16, Muted);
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
            UnitCard(DeploymentFace(shown), box, Entity(shown), lit: preview || hover, faded: _drag && shown == _selected && !preview);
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
        Card? card = actual > 0 ? DeploymentFace(actual) : occupant > 0 ? Face(occupant) : null;
        _hits.Add(new(area, () => ChooseLane(lane), card, CanArrange ? actual : 0, Slot: lane,
            Unit: actual == 0 ? occupant : 0));
    }
}
