using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private const float HandTop = 612;
    private static readonly Vector2 PalmSize = new(158, 212);
    private int _hoveredCard;
    private float _liftStarted;

    // Rotate about the point 75% down each card. Compress the spacing and
    // curvature together past six cards, leaving both HUD columns unobstructed.
    private static float HandOffset(int index, int count) =>
        (index - (count - 1) * .5f) * Math.Min(1, 5f / Math.Max(1, count - 1));

    private static float Tilt(int index, int count) => Mathf.DegToRad(3.2f * HandOffset(index, count));

    private static Rect2 HandBox(int index, int count)
    {
        float offset = HandOffset(index, count);
        var pivot = new Vector2(800 + offset * 150, HandTop + PalmSize.Y * .75f + offset * offset * 5);
        return Center(pivot + (Vector2.Up * (PalmSize.Y * .25f)).Rotated(Tilt(index, count)), PalmSize);
    }

    private Rect2 LiftedHand(int i, int count, int id)
    {
        float offset = HandOffset(i, count);
        // Leave the floating heroes and all drop targets reachable while inspecting a hand card.
        if (DeploymentStage) return Center(new(800 + 150 * offset, 722), PalmSize * 1.04f);
        // Don't cover the recipient's stats while previewing a whole row.
        bool instant = GameMatch.Definitions.TryGetValue(Face(id).Id, out var card) && card is { Kind: "spell", Play.RequiresChoice: false };
        return Center(new(800 + 150 * offset, instant ? 698 : 668), PalmSize * 1.22f);
    }

    private bool HandSupport(int id, string faction, HashSet<string> colors)
    {
        // A spell can bounce the only supporting hero before it checks color.
        if (_prediction?.Mover == id && _completePrediction && _forecast != null)
            return _forecast.BeforeCombat.Any(e => (string?)e["name"] == "support_activated" && (int?)e["source"] == id);
        return colors.Contains(faction);
    }

    // Only the roster is public before the reserve debuts. It can differ from
    // the hero printed on the card, especially after a draft or a deck edit.
    private string? DebutHint(Card card)
    {
        if ((int?)View["round"] != 1 || View["deckLists"] is not JsonArray { Count: 2 } decks ||
            decks[Seat]?["heroes"] is not JsonArray { Count: 3 } heroes ||
            (string?)heroes[2] is not string id || GameMatch.HeroColors.GetValueOrDefault(id) != card.Faction ||
            Zone(Seat, "board").Any(unit => Face(unit) is { Hero: true } hero && hero.Faction == card.Faction))
            return null;
        return $"第 2 轮部署「{_library.Get(id).Name}」后解锁";
    }

    private void Rack()
    {
        int[] hand = Zone(Seat, "hand");
        if (ResolvingCombat || ResolvingDuel)
            hand = hand.Where(id => !_cues.Any(c => c.Kind == "card_drawn" && c.Id == id && _elapsed < c.Begin)).ToArray();
        var colors = DeploymentStage ? DeploymentColors() :
            Zone(Seat, "board").Select(Face).Where(c => c.Hero).Select(c => c.Faction).ToHashSet();
        if (hand.Length == 0) Hud("暂无手牌", 800, 745, 20, Muted);
        int hovered = -1;
        if (!_drag && !BattleModal &&
            !SuppressDeploymentHover && At(_pointer) is not { Unit: > 0 })
        {
            for (int i = hand.Length - 1; i >= 0; i--)
            {
                var box = HandBox(i, hand.Length);
                if (RotatedHit(box, Tilt(i, hand.Length), _pointer) ||
                    (_hoveredCard == hand[i] && _pointer.Y < HandTop && !Choosing &&
                    LiftedHand(i, hand.Length, hand[i]).HasPoint(_pointer)))
                {
                    hovered = i;
                    break;
                }
            }
        }
        int focus = hovered < 0 ? 0 : hand[hovered];
        if (focus != _hoveredCard)
        {
            _hoveredCard = focus;
            _liftStarted = _clock;
        }
        // Draw the lifted card last, but keep the underlying fan's hit order.
        Action? raised = null;
        for (int i = 0; i < hand.Length; i++)
        {
            int id = hand[i];
            if (Returning(id)) continue;
            Card card = Face(id);
            var option = Option(id);
            bool enabled = Active && View["pendingInput"] == null && (bool?)option?["legal"] == true;
            var box = HandBox(i, hand.Length);
            float angle = Tilt(i, hand.Length);
            bool selected = id == _selected;
            bool locked = DeploymentStage ? !colors.Contains(card.Faction) :
                (string?)option?["reason"] == "color_locked";
            // Support counts every hero in play. A present but locked color means all its heroes are stunned.
            string? lockReason = !locked ? null : colors.Contains(card.Faction) ? "同色英雄已晕眩" :
                card.Faction switch { "red" => "缺红色英雄", "green" => "缺绿色英雄", _ => "缺蓝色英雄" };
            bool supported = card.Support is { } support && HandSupport(id, support.Faction, colors);
            bool dim = DeploymentStage ? locked : !enabled && !Watching;
            var dest = RackMotion(id, box);
            float draw = DrawProgress(id, i);
            Rect2? extension = null;
            if (draw > 0)
            {
                Vector2 center = dest.GetCenter();
                float scale = dest.Size.X / PalmSize.X;
                if (draw < 1)
                {
                    var deck = new Vector2(255, 832);
                    center = deck.Lerp(center, Ease(draw)) - Vector2.Down * (80 * Mathf.Sin(draw * Mathf.Pi));
                    Glow(center, 285, 332, Alpha(card.Tint, Envelope(draw) * .51f));
                    Palm(card, center, Mathf.Lerp(-.46f, angle, Ease(draw)), Mathf.Lerp(.2f, scale, Ease(draw)),
                        dim: dim, lockReason: lockReason, supported: supported, unit: Entity(id));
                }
                else if (i == hovered)
                {
                    var top = LiftedHand(i, hand.Length, id);
                    if (!Choosing) extension = top;
                    float t = Ease((_clock - _liftStarted) / .16f);
                    raised = () => Palm(card, center.Lerp(top.GetCenter(), t), angle * (1 - t),
                        Mathf.Lerp(scale, top.Size.X / PalmSize.X, t), lit: true, lockReason: lockReason, supported: supported, unit: Entity(id));
                }
                else
                {
                    if (selected) center.Y -= 9;
                    Palm(card, center, angle, selected ? 1.025f : scale, selected, dim || _drag && selected, lockReason, supported, Entity(id));
                }
            }
            _hits.Add(new(box, () =>
            {
                if (Watching || DeploymentStage) _detail = card;
                else SelectCard(id, enabled, lockReason);
            }, card, enabled ? id : 0, ColorLocked: locked, HandId: id, Rotation: angle, Extension: extension));
        }
        raised?.Invoke();
    }

    private void Palm(Card card, Vector2 center, float angle, float scale, bool lit = false, bool dim = false,
        string? lockReason = null, bool? supported = null, JsonNode? unit = null)
    {
        DrawSetTransform(center - (PalmSize * (scale * .5f)).Rotated(angle), angle, new(scale, scale));
        var box = new Rect2(Vector2.Zero, PalmSize);
        var corners = Clipped(box, 15);
        var hue = Tone(card);
        DrawStyleBox(lit ? _cardGlow : _cardShadow, lit ? box : Offset(box, -4, 5));
        DrawColoredPolygon(corners, new("10212d"));
        // Crop the picture to leave space for the base without shrinking card text.
        var art = card.Illustration;
        var crop = Center(art.Region.GetCenter(), art.Region.Size * new Vector2(1, 108f / 130));
        Painting(new(art.Texture, crop), new(1, 3, 156, 108), 12);
        GradientBar(new(1, 64, 156, 48), new("0c0e1000"), new("0c0e10ea"), true);
        DrawRect(new(1, 94, 156, 32), new("101d28ed"));
        Hud(card.Name, 79, 109, 19, new("f3f7ff"), 145);
        GradientBar(new(15, 124, 64, 1), Alpha(hue, 0), hue);
        GradientBar(new(79, 124, 64, 1), hue, Alpha(hue, 0));
        var rows = card.HandCaption;
        for (int line = 0; line < rows.Length; line++)
            Hud(rows[line], 77, rows.Length == 1 ? 152 : 142 + 20 * line, 15, new("d2e3f0"), 132);
        if (card.Spell) Icon(Glyph.Flare, new(79, 193), 20, hue);
        else Stats(card, box, unit, hand: true);
        DrawRect(new(1, 3, 37, 42), new("0b101bea"));
        DrawRect(new(1, 43, 37, 2), hue);
        Figure(card.Cost, 19, 22, 25, Colors.White);
        if (card.Quick) Icon(Glyph.Bolt, new(135, 26), 22);
        if (card.Support is { } support)
        {
            Color tint = supported == false ? Muted : support.Tint;
            Plate(new(40, 4, 76, 25), Ink, tint);
            string status = supported switch { true when lockReason != null => "就绪", true => "生效", false => "未启", _ => "" };
            Hud(support.Label + status, 78, 16, 15, tint);
        }
        DrawPolyline([.. corners, corners[0]], new("789cab73"), 1, true);
        DrawColoredPolygon([new(0, 0), new(143, 0), new(146, 3), new(0, 3)], hue);
        DrawRect(new(0, box.End.Y - 3, 158, 3), new("456071"));
        if (dim) DrawColoredPolygon(corners, new("0b18248a"));
        if (lockReason != null)
        {
            var p = new Vector2(21, 72);
            Plate(new(5, 56, lit ? 129 : 32, 32), new("0c1f32e6"), SlateEdge);
            if (lit) Hud(lockReason, 83, p.Y, 16, Bright, 96);
            DrawArc(p + Vector2.Up * 4, 6, Mathf.Pi, Mathf.Tau, 16, Bright, 2.5f, true);
            DrawRect(Center(p + Vector2.Down * 4, new(17, 12)), Bright);
            DrawCircle(p + Vector2.Down * 4, 2, Ink, antialiased: true);
        }
        DrawSetTransformMatrix(Transform2D.Identity);
    }

    private void Controls()
    {
        const int x = 1426;
        if (PositionLesson)
        {
            PositionLessonControls();
            return;
        }
        if (PreviewingSkill)
        {
            SkillPreviewControls();
            return;
        }
        if (Watching)
        {
            bool end = LastReplayFrame;
            if (LessonEnded && _recording?.Opening is { } opening)
                CommandButton(TowerButton, Seat == 0 ? "用相同起手牌练习" : "练习玩家 1 的开局",
                    () => Start("pve", opening), size: 19);
            else
                CommandButton(TowerButton, "下一步", () => { _paused = true; NextStep(); }, enabled: !end && !Busy);
            CommandButton(PassButton, end ? "重新播放" : _paused ? "继续" : "暂停", PrimaryAction, true, !Busy, 25);
            Hud($"{_index + 1}  /  {_recording!.Frames.Count}", x, 832, 17, Muted);
            return;
        }
        if (DeploymentStage)
        {
            DeploymentControls();
            return;
        }
        if (Busy && MyPrompt)
        {
            Hud(Face((int)Prompt!["source"]!).Name, x, 694, 22, Cyan);
            Hud(PhaseLabel(), x, 769, 24, Muted);
            return;
        }
        if (MyPrompt || Choosing)
        {
            string name = _skillPrompt != null ? _library.Heroes[Face((int)_skillPrompt["source"]!).Id].Active?.Name ?? "主动技能" :
                MyPrompt ? Face((int)Prompt!["source"]!).Name : _selected > 0 ? Face(_selected).Name : "";
            if ((string?)Prompt?["kind"] == "choose_one")
            {
                if (SelectingDirection) Hud("选传导方向，遇空格停止", x, 617, 16, Muted, 255);
                else if (Prompt["options"]!.AsArray().Any(option => (string?)option is "left" or "right"))
                    Hud("所选方向无人时改攻正面", x, 617, 16, Muted, 255);
                Hud(name, x, 652, 21, Cyan);
                foreach (var branch in BranchChoices())
                    CommandButton(branch.Box, branch.Label, () => Respond(branch.Key), enabled: Active);
                if (Choosing) CommandButton(new(1302, 813, 248, 50), "取消选择", Back, size: 19);
                return;
            }
            if (Moving || _towerSkill != null) TowerSelection(Cyan);
            else Hud(name, x, 694, 22, Cyan);
            if (InstantSpellSelected)
            {
                Hud(OverBattlefield ? "松开施放" : "松开取消", x, 769, 24, OverBattlefield ? Cyan : Muted);
                Hud("拖回手牌取消", x, 832, 16, Muted);
                return;
            }
            if ((string?)Prompt?["kind"] == "select_amount")
            {
                foreach (var choice in AmountChoices())
                    CommandButton(choice.Box, $"{choice.Amount} 点", () => Respond(choice.Amount), enabled: Active, size: 20);
            }
            else if ((bool?)Prompt?["optional"] == true)
                CommandButton(PassButton, "不转移", () => Send(new() { ["t"] = "respond", ["chosen"] = null }), enabled: Active);
            else if (Choosing) CommandButton(PassButton, "取消选择", Back, true, true, 24);
            else Hud("选择目标", x, 769, 24, Muted);
            Hud(Hint(), x, 832, 16, Muted, 255);
            return;
        }

        TowerCommand();
        if (StoryBattle)
        {
            CommandButton(PassButton, Busy ? "结算中" : PuzzleMode ? "结算本题" : "结算本关",
                PrimaryAction, true, CanPass && Active, 25);
            Hud("仅此一轮   ·   空格结算", x, 832, 17, Muted, 255);
            return;
        }
        string action = RevealingDeployment || ResolvingPreRound || ResolvingAfterCombat ? "结算中" :
            Busy && _combat ? "战斗中" :
            AutoPassing ? "自动让过" :
            CanPass ? (int?)View["consecutivePasses"] > 0 ? "让过并战斗" : "让 过" : "等待对手";
        CommandButton(PassButton, action, PrimaryAction, true, CanPass && Active, 25);
        string hint = Hint();
        if (hint.Length > 15) hint = hint.Split("    ")[0];
        Hud(hint, x, 832, 16, Muted, 255);
    }
}
