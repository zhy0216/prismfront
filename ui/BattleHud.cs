using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static readonly Rect2 PreviewButton = new(1258, 36, 176, 46), LogButton = new(1446, 36, 46, 46),
        MenuButton = new(1504, 36, 46, 46), TowerButton = new(1302, 668, 248, 52), PassButton = new(1302, 735, 248, 70);

    private void Axis()
    {
        const float y = AxisY;
        DrawLine(AxisEnd(-1), AxisEnd(1), new("cea5688c"));
        DrawAstrolabes();
        // Keep the fine brass outline continuous on small landscape screens.
        float trim = Mathf.Clamp(.8f / GetViewport().GetStretchTransform().Scale.X, 1, 2.5f);
        for (int i = 0; i < LaneCount; i++)
        {
            float x = Lane(true, i).GetCenter().X;
            if (DeploymentStage && View["slots"]![Seat]![i] is { } unit &&
                (_draft.ContainsKey(i) || CanStage(StagingHero, i)))
            {
                bool replacing = _projected.ContainsKey(i);
                string label = replacing ? $"弹开{Face((int)unit).Name}" : "可顶替";
                float width = replacing ? Math.Min(144, LaneStep - 5) : 94;
                Plate(Center(new(x, y), new(width, 29)), new("122231"), SlateEdge);
                Hud($"{i + 1}   {label}", x, y - 1, 16, replacing ? Gold : Cyan, width - 6);
                continue;
            }
            var mark = Center(new(x, y), new(36, 30));
            DrawColoredPolygon(Corners(Offset(mark, 0, 3), 7), Shadow);
            Panel(mark, new("132433"), new("aa8a58"), 7, trim);
            Figure(i + 1, x, y - 1, 17, new("f3e4cd"));
        }
    }

    private void BattleHeader()
    {
        const float x = 180;
        int round = (int)DisplayedRound["round"]!;
        foreach (int sign in new[] { -1, 1 })
        {
            var edge = new Color("75c6cf50");
            GradientBar(new(x + (sign < 0 ? -135 : 105), 32, 30, 1), sign < 0 ? default : edge, sign < 0 ? edge : default);
            for (int i = 0; i < 4; i++)
            {
                var shade = Alpha(Ally, .56f - .09f * i);
                GradientBar(new(x - 2 + sign * (64 + i * 10), 26, 5, 12), shade, shade, skew: -2 * sign);
            }
        }
        if (StoryBattle) StoryBattleHeader();
        else
        {
            Hud("第", x - 36, 32, 18, Muted);
            Figure(round, x - 12, 31, 21, Muted);
            Hud("回 合", x + 24, 32, 18, Muted);
        }
        string phase = PhaseLabel();
        Glow(new(x, 70), 257, 69, Alpha(Ally, .095f));
        Hud(phase.Length <= 6 ? string.Join(" ", phase.ToCharArray()) : phase, x, 69, 30, Cyan, 280);
        if (Watching || DeploymentStage)
        {
            if (Busy) Glow(new(800, 111), 1130, 44, Alpha(Ink, .8f));
            Hud(PickingPosition ? SurvivorHint() ?? Hint() : Hint(), 800, 111, 18, Bright, 890);
        }
        else if (!BattleModal) SpellHint();
        ActionClock(1145, 99);
        Utility(PreviewButton, Glyph.Eye, TogglePreview, _previewOn, CanPreview);
        Utility(LogButton, Glyph.Log, OpenHistory);
        Utility(MenuButton, Glyph.Menu, OpenMatchMenu);
    }

    private void SpellHint()
    {
        if (!Busy && View["stars"] is JsonArray stars)
            foreach (var mark in stars)
            {
                var lane = Lane((int)mark!["owner"]! != Seat, (int)mark["slot"]!);
                if (!Center(new(lane.GetCenter().X, lane.Position.Y + 4), new(88, 23)).HasPoint(_pointer)) continue;
                Hud($"悬星 · 战前对第 {(int)mark["slot"]! + 1} 格的单位造成 {mark["amount"]} 伤，空格则施放方抽 1 张", 800, 109, 18, Cyan, 620);
                return;
            }
        if (HoveredSpellWarning() is { } warning)
        {
            var entity = Entity(warning.Target);
            bool mine = (int)entity["owner"]! == Seat;
            var box = entity["slot"] is { } slot ? Lane(mine, (int)slot) : Nexus(mine);
            DrawStyleBox(_warningFrame, box.Grow(6));
            Hud(warning.Message, 800, 109, 18, Coral, 620);
            return;
        }
        if (SurvivorHint() is { } result)
        {
            Hud(result, 800, 109, 18, Cyan, 620);
            return;
        }
        if (!_hoverPreview || !_completePrediction || MyPrompt || _prediction is not { Mover: > 0 } move) return;
        var spell = Face(move.Mover);
        if (!spell.Spell) return;
        string hint = InstantSpellSelected ? spell.Name : "点击立即施放";
        var group = _forecast!.GroupTargets;
        if (spell.Id == "PF1_B33")
            hint += "  ·  " + ShattertideSummary(move.Mover, Seat, _forecast.BeforeCombat);
        else if (group.Length > 0)
        {
            int allies = group.Count(id => (_forecast.Summons.TryGetValue(id, out var spawn)
                ? spawn.Seat : (int)Entity(id)["owner"]!) == Seat);
            string side = allies == group.Length ? "友军" : allies == 0 ? "敌军" : "单位";
            hint += $"  ·  影响 {group.Length} 名{side}";
        }
        Hud(hint, 800, 109, 18, Cyan, 620);
    }

    private long ClockAge => Math.Max(0, (_clockPausedAt ?? System.Environment.TickCount64) - _current!.Received);

    // Draft and setup have independent deadlines and only need a compact counter.
    private void ActionClock(float x, float y)
    {
        if (View["actionSecondsLeft"] is not { } seconds || View["winner"] != null) return;
        if (ShowBattleClock) return;
        int left = _current!.Clock?.Elapse(ClockAge).SecondsLeft() ?? Math.Max(0, (int)seconds - (int)(ClockAge / 1000));
        Hud(_session.CanSubmit ? $"{left} 秒" : "暂停", x, y, 17, left <= 8 ? Coral : Muted);
    }

    private bool ShowBattleClock => _current?.Clock != null && View["draft"] == null && View["winner"] == null && !Watching;
    private Rect2 BattleClockBox => _battlePanel == BattlePanel.Decks ? new(12, 608, 224, 72) : new(45, 608, 270, 72);

    private void DrawBattleClock()
    {
        if (!ShowBattleClock) return;
        var clock = _current!.Clock!.Value.Elapse(ClockAge);
        var rules = View["rules"]!;
        bool paused = !_session.CanSubmit, resolving = clock.DelayMs > 0 || Busy;
        bool deploy = clock.Actor < 0;
        int left = clock.SecondsLeft();
        bool shortTurn = !deploy && clock.Bank(clock.Actor).Shortened;
        // Older hosts use the normal action limit for deployment as well.
        int limit = deploy && rules["preparationSeconds"] is { } preparation ? (int)preparation :
            (int)rules[shortTurn ? "shortActionSeconds" : "actionSeconds"]!;
        bool urgent = !paused && !resolving && left <= 5;
        var accent = urgent ? Coral : deploy ? Cyan : clock.Actor == Seat ? Ally : Foe;
        var box = BattleClockBox;
        float x = box.GetCenter().X, w = box.Size.X;
        Plate(box, new("0b1c2afa"), new("426074"));
        void Bank(int side, float center)
        {
            var bank = clock.Bank(side);
            int total = (bank.Millis + 999) / 1000;
            bool acting = clock.Actor == side && !paused && !resolving;
            var color = side == Seat ? Ally : Foe;
            if (acting)
                GradientBar(new(center - w / 4 + 2, 611, w / 2 - 4, 29), Alpha(color, .19f), Alpha(color, .04f));
            Hud(side == Seat ? "我方" : "对手", center - 30, 625, 16, color);
            Hud($"{total / 60}:{total % 60:00}", center + 20, 624, 22,
                total <= 15 ? Coral : acting ? Bright : Muted, 61, true);
        }
        Bank(Seat, x - w / 4);
        Bank(1 - Seat, x + w / 4);
        DrawLine(new(x, 616), new(x, 634), SlateEdge);

        string label = deploy ? "部署" : shortTurn ? "限时" : "行动";
        string status = paused ? "暂停" : resolving ? "结算中" :
            deploy ? "双方共用" : clock.Bank(clock.Actor).Millis + clock.GraceMs <= clock.ActionMs ? "余时将尽" :
            !shortTurn && clock.Actor != Seat && clock.Bank(Seat).Shortened ? $"下次限 {rules["shortActionSeconds"]} 秒" :
            clock.GraceMs > 0 ? $"免计 {(clock.GraceMs + 999) / 1000} 秒" :
            shortTurn && clock.Actor == Seat ? "操作后恢复" : "计时中";
        Hud($"{label}  {left} 秒", x - w / 4, 656, 18, urgent || shortTurn ? Gold : Bright, w / 2 - 8, true);
        Hud(status, x + w / 4, 656, 16, urgent ? Coral : Muted, w / 2 - 8);
        var rail = new Rect2(box.Position.X + 10, 672, w - 20, 4);
        DrawRect(rail, SlateEdge);
        DrawRect(new(rail.Position, new(rail.Size.X * Clamp(clock.RemainingMs() / (1000f * limit)), 4)),
            paused || resolving ? Slate : accent);
        if (BattleModal || _drag || _popover != null || !box.HasPoint(_pointer) || _hoverTime < .22f) return;
        var tip = new Rect2(box.Position.X, box.Position.Y - 150, 394, 140);
        DrawStyleBox(_cardShadow, tip);
        Plate(tip, new("102234"), new("568485"));
        void Line(int row, string text, Color color) =>
            Hud(text, tip.Position.X + 16, tip.Position.Y + 26 + row * 29, 17, color, tip.Size.X - 32, alignment: HorizontalAlignment.Left);
        Line(0, $"每人 {rules["initialBankSeconds"]} 秒，第二回合起每回合 +{rules["roundBonusSeconds"]} 秒", Cyan);
        Line(1, $"行动限 {rules["actionSeconds"]} 秒，前 {rules["actionGraceSeconds"]} 秒不扣时。时间用完判负。", Bright);
        Line(2, $"超时自动让过，后续行动限 {rules["shortActionSeconds"]} 秒。", Gold);
        Line(3, "主动操作或让过后恢复。部署单独计时。", Muted);
    }

    private void OpenMatchMenu()
    {
        if (Watching) Back();
        else
        {
            _confirm = true;
            _hits.Clear();
        }
    }

    private void SwitchTrack(Vector2 track, bool on, Color text)
    {
        Color rail = on ? new("60eade") : new("354d64");
        DrawLine(track - Vector2.Right * 8, track + Vector2.Right * 8, rail, 21);
        for (int sign = -1; sign <= 1; sign += 2)
            DrawCircle(track + Vector2.Right * 8 * sign, 10.5f, rail, antialiased: true);
        DrawCircle(track + Vector2.Right * (on ? 8 : -8), 7.5f, on ? new("13303d") : text, antialiased: true);
    }

    private void Utility(Rect2 box, Glyph glyph, Action click, bool on = false, bool enabled = true)
    {
        bool hover = enabled && box.HasPoint(_pointer) && !BattleModal;
        bool lit = on || hover;
        Color text = !enabled ? new("738899") : lit ? new("95fff1") : new("d9e8f5");
        Plate(box, lit ? new("103f42") : new("142838b8"), lit ? new("5ad4c1") : new("61819691"));
        Vector2 p = box.GetCenter();
        if (glyph == Glyph.Eye)
        {
            Icon(glyph, p - new Vector2(63, 0), 21, text);
            Hud("战斗预判", p.X - 12, p.Y, 17, text);
            SwitchTrack(p + new Vector2(55, 0), on, text);
        }
        else Icon(glyph, p, 21, text);
        if (enabled) _hits.Add(new(box, click));
        if (hover && !_drag)
        {
            string hint = glyph == Glyph.Eye ? "战斗预判  P" : glyph == Glyph.Log ? "行动记录" :
                PreviewingSkill ? "返回图鉴" : Watching ? "退出回放" : "对局菜单  Esc";
            Hud(hint, Math.Min(1520, p.X), 100, 15, Muted);
        }
    }

    private void BaseHealth(bool mine)
    {
        int side = mine ? Seat : 1 - Seat;
        int id = (int)View["players"]![side]!["baseId"]!;
        var nexus = Nexus(mine);
        int hp = DisplayHealth(id);
        int maxHp = (int)Entity(id)["tags"]!["health"]!;
        var center = nexus.GetCenter();
        float x = center.X, y = center.Y - 6;
        bool selectable = Target(id);
        Color hue = mine ? Ally : Foe;
        if (Busy) Glow(center, 370, 110, Ink);
        Glow(center, 310, 87, Alpha(hue, .18f));
        Hud(hp.ToString(), x, y - 1, 40, hue, 50, true);
        string label = _mode == "hotseat" || Watching ? $"玩家 {side + 1}" : BaseName(side);
        Icon(Glyph.Tower, new(x - 112, y), 22, hue);
        Hud(label, x - 65, y, 18, Bright, 70);
        int loss = ShowPrediction ? _forecast!.BaseDamage[side] : 0;
        if (loss > 0)
        {
            Hud($"→ {Math.Max(0, hp - loss)}", x + 56, y, 19, hue, 50, true);
            Hud($"−{loss}", x + 104, y, 18, Coral, 40, true);
        }
        else Hud($"/ {maxHp}", x + 55, y, 19, Muted, 50);
        HealthBar(id, nexus, hue, hp, maxHp, loss);
        if (selectable) Highlight(nexus, nexus.HasPoint(_pointer));
        if (selectable || AimingSpell) _hits.Add(new(nexus, () => Respond(id)));
    }

    private void StatusRow(bool mine)
    {
        if (StoryBattle && !mine) return;
        int side = mine ? Seat : 1 - Seat;
        var player = DisplayedRound["players"]![side]!;
        float y = mine ? 832 : Nexus(false).GetCenter().Y;
        if (PlayerLabel(mine) is { } label)
        {
            float nameY = mine ? 700 : 105;
            Panel(Center(new(180, nameY), new(276, 27)), Alpha(Ink, .84f), default, 6);
            Hud(label, 180, nameY, 17, mine ? Ally : Foe, 260);
        }
        CrystalRow(side, (int)player["crystals"]!, (int)player["crystalCap"]!);
        if ((bool?)player["quickReady"] == true)
        {
            var badge = new Vector2(mine ? 186 : 469, mine ? 739 : 94);
            if (mine) Panel(Center(badge, new(206, 25)), Alpha(Ink, .84f), default, 6);
            Icon(Glyph.Initiative, badge - new Vector2(80, 0), 17, Gold);
            Hud($"下次行动获{CardKeywords.Quickcast}", badge.X + 7, badge.Y, 16, Gold);
        }
        if (mine)
        {
            if (ShowPrediction && _forecast != null)
            {
                var (drawn, restored, remaining) = _forecast.Resources[side];
                if (drawn > 0 || restored > 0 || remaining != (int)player["crystals"]!)
                {
                    string draw = drawn > 0 ? $"抽{drawn}张 · " : "";
                    string refill = restored > 0 ? $"回{restored}魔力 · " : "";
                    Hud($"预计{draw}{refill}剩余{remaining}魔力", 182, 790, 16, Cyan, 265);
                }
            }
            DrawLine(new(50, 804), new(315, 804), new("bcd9ff40"));
        }
        else
        {
            bool used = (int?)player["towerUses"] > 0;
            var (icon, name, _) = TowerInfo((string?)player["towerSkill"] ?? GameMatch.DefaultTowerSkill);
            Icon(icon, new(944, y), 19, Slate);
            Hud($"{name} {(used ? "已用" : "未用")}", 992, y, 16, used ? Muted : Bright, 73);
            DrawLine(new(1033, y - 12), new(1033, y + 12), new("aecddd47"));
        }
        void Count(Glyph icon, string name, string zone, float x)
        {
            Icon(icon, new(x, y), 23, Slate);
            Hud(name, x + 35, y, 16, Muted);
            Figure(DisplayedCount(side, zone), x + 69, y - 1, 19, Bright);
        }
        Count(Glyph.Hand, "手牌", "hand", mine ? 65 : 1060);
        if (HasDeckLists || HasPuzzleDeck) DeckButton(mine, side);
        else Count(Glyph.Deck, "牌库", "deck", mine ? 231 : 1159);
    }

    private void HealthBar(int id, Rect2 nexus, Color color, int hp, int cap, int loss)
    {
        float x = nexus.Position.X + 3, y = nexus.End.Y - 11, w = nexus.Size.X - 6;
        float full = w * Clamp((float)hp / cap);
        float remaining = w * Clamp((float)(hp - loss) / cap);
        GradientBar(new(x, y, w, 9), new("303e49"), new("303e49"), skew: 1);
        if (full > 0)
        {
            Glow(new(x + full / 2, y + 4), full * 1.6f, 35, Alpha(color, .28f));
            GradientBar(new(x, y, full, 9), color, color, skew: 1);
        }
        // A hot edge trails the actual total even when several attacks land
        // close together. Forecast stripes remain a separate, idle-only cue.
        if (Busy)
        {
            float trail = 0;
            foreach (var cue in _cues)
                if (cue.Id == id && cue.Kind == "damaged" && _elapsed >= cue.Begin)
                    trail += cue.Amount * (1 - Ease((cue.Progress(_elapsed) - .18f) / .82f));
            if (trail > .05f)
            {
                float extent = Math.Min(w - full, w * trail / cap);
                GradientBar(new(x + full, y, extent, 9), Ivory, Coral, skew: 1);
                Flare(new(x + full + extent, y + 4), Gold, 18, Clamp(trail));
            }
        }
        for (int i = 1; i < 6; i++)
            GradientBar(new(x + w * i / 6, y, 1, 9), new("0d0c1499"), new("0d0c1499"), skew: 1);
        if (loss <= 0) return;
        GradientBar(new(x + remaining, y, full - remaining, 9), new("08101a40"), new("08101a40"), skew: 1);
        for (float px = remaining; px < full - 4; px += 8)
            DrawLine(new(x + px - 1, y + 9), new(x + px + 5, y), new("142433d1"), 3, true);
    }
}
