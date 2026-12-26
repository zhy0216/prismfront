using Godot;

namespace Prismfront;

public partial class Front
{
    private int _detailUnit;
    private enum BattlePanel { None, History, Decks }
    private BattlePanel _battlePanel;
    private bool BattleModal => _battlePanel != BattlePanel.None || _detail != null || _spellWarning != null || _confirm || _handover;

    private void OpenBattlePanel(BattlePanel panel)
    {
        _battlePanel = panel;
        _pressed = null;
        _popover = null;
        _hoverTime = 0;
        _hits.Clear();
    }

    private void BattleToast(string message)
    {
        float width = Math.Clamp(_sans.GetStringSize(message, fontSize: 20).X + 36, 350, 1160);
        float y = DeploymentStage ? 109 : AxisY;
        var box = Center(new(800, y), new(width, DeploymentStage ? 36 : 46));
        var deep = new Color("061623f5");
        DrawRect(box, deep);
        GradientBar(new(box.Position.X - 86, box.Position.Y, 86, box.Size.Y), Alpha(deep, 0), deep);
        GradientBar(new(box.End.X, box.Position.Y, 86, box.Size.Y), deep, Alpha(deep, 0));
        Hud(message, 800, y, 20, new("b9fff9"), width - 28);
    }

    private void BattleDialog(Rect2 box, string title, Action close)
    {
        _hits.Clear();
        _hits.Add(new(ScreenRect, close));
        _hits.Add(new(box, null));
        DrawRect(ScreenRect, new("04080ec4"));
        DrawStyleBox(_cardShadow, box);
        Plate(box, new("102234"), new("568485"));
        var button = new Rect2(box.End.X - 51, box.Position.Y + 14, 37, 37);
        Icon(Glyph.Close, button.GetCenter(), 21, button.HasPoint(_pointer) ? Cyan : Bright);
        _hits.Add(new(button, close));
        Hud(title, 800, box.Position.Y + 46, 24, Cyan, box.Size.X - 120);
    }

    private void SpellWarningDialog(SpellWarning warning)
    {
        var plan = warning.Plan;
        var card = Face(plan.Source);
        // Keep both actions below the unit row so a double click cannot cast.
        BattleDialog(new(496, 366, 608, 296), $"确认施放「{card.Name}」", Back);
        ActionClock(552, 412);
        Hud(warning.Message, 800, 469, 24, Coral, 560);
        Hud(card.Text, 800, 515, 19, Bright, 554);
        CommandButton(new(548, 566, 238, 60), "重选目标", Back, true, size: 22);
        CommandButton(new(814, 566, 238, 60), $"仍要施放  ·  {card.Cost} 魔力", () =>
        {
            _spellWarning = null;
            _hits.Clear();
            Play(plan.Source, 0, plan);
        }, enabled: _session.CanSubmit);
    }

    private void InspectCard(Card card)
    {
        var unit = _detailUnit > 0 && (string?)Entity(_detailUnit)?["cardId"] == card.Id ? Entity(_detailUnit) : null;
        var profile = card.Hero && !card.IsCopy && Legal["useSkill"] != null ? _library.Heroes[card.Id] : null;
        var box = Center(new(800, 450), new(544, profile == null ? 672 : 580 + 79 * profile.SkillCount));
        BattleDialog(box, card.Name, Back);
        var art = Center(new(800, box.Position.Y + 270), new(380, 380));
        DrawCardArt(card.Illustration, art);
        Plate(art, default, Tone(card));
        _hits.Add(new(art, null, card, Unit: unit == null ? 0 : _detailUnit));
        float y = art.End.Y + 35;
        string type = card.Type + (card.Cost > 0 ? $"    {card.Cost} 魔力" : "");
        RulesText(type, card.Spell ? 800 : 710, y, 18, Tone(card), 230);
        if (!card.Spell) Stats(card, Center(new(895, y), new(166, 38 * 166 / LaneWidth)), unit);
        if (profile != null)
        {
            if (profile.Passive is { } passive)
            {
                Hud(PassiveStatus(passive.Name, unit), 800, y + 49, 18, Cyan);
                RulesText(passive.Text, 800, y + 80, 18, Bright, 465);
                y += 79;
            }
            if (profile.Active is { } active)
            {
                RulesText($"主动 · {active.Name}    {active.Cost} 魔力    {active.Timing}",
                    800, y + 49, 18, Cyan, 465);
                RulesText(active.Text, 800, y + 80, 18, Bright, 465);
                y += 79;
            }
            if ((int?)unit?["skillCooldown"] is > 0 and int remaining)
                RulesText(CooldownStatus(remaining), 800, y + 48, 17, Gold, 465);
            else RulesText(card.Text, 800, y + 48, 17, Muted, 465);
        }
        else
        {
            RulesText(card.Text, 800, y + 57, 20, Bright, 468);
            RulesText(CardNote(card), 800, y + 93, 16, Muted, 468);
            if (card.Support is { } support) RulesText(support.Rule, 800, y + 122, 16, support.Tint, 468);
            if (card.HeroId is { } owner)
                RulesText($"{_library.Get(owner).Name}  ·  专属卡", 800, y + 151, 16, Tone(card), 468);
        }
    }

    private void EndDialog()
    {
        _hits.Clear();
        DrawRect(ScreenRect, Alpha(Shadow, .81f));
        Plate(new(421, 251, 758, 396), new("102234"), new("568485"));
        AudioControls(800, 700);
        if (_confirm)
        {
            Hud("暂离战线", 800, 333, 38, Bright);
            DrawLine(new(618, 399), new(982, 399), SlateEdge);
            bool showReturn = _session.CanSubmit && _mode is "ranked" or "join";
            string warning = _mode switch
            {
                "ranked" or "join" => "返回主菜单后可以重连，超时未返回将判负",
                "host" => "联机对战中的倒计时仍会继续",
                _ => "认输将结束当前对局"
            };
            Hud(warning, 800, 446, 20, Muted);
            CommandButton(showReturn ? new(473, 516, 202, 64) : new(520, 516, 258, 64), "继续对局", Back, true);
            if (showReturn) CommandButton(new(699, 516, 202, 64), "返回主菜单", () => Go(Page.Home));
            if (_session.CanSubmit)
                CommandButton(showReturn ? new(925, 516, 202, 64) : new(822, 516, 258, 64), "确认认输", () =>
                {
                    _confirm = false;
                    _session.Submit(new() { ["t"] = "concede" });
                });
            else CommandButton(new(822, 516, 258, 64), "返回主菜单", () => Go(Page.Home));
            return;
        }
        if (HasDeckLists) CommandButton(new(450, 273, 146, 42), "记牌器", OpenDeckTracker, size: 17);
        if (View["draft"] == null) CommandButton(new(1004, 273, 146, 42), "行动记录", OpenHistory, size: 17);
        var winner = View["winner"]!.ToString();
        string result = winner == "draw" ? "平局" : _mode == "hotseat" ? $"玩家 {int.Parse(winner) + 1} 获胜" :
            winner == Seat.ToString() ? "胜 利" : "落 败";
        ResultCrest(result, winner == "draw" ? Cyan : _mode == "hotseat" || winner == Seat.ToString() ? Gold : Coral);
        DrawLine(new(602, 425), new(998, 425), SlateEdge);
        string stage = View["draft"] == null ? $"第 {View["round"]} 回合" :
            View["draft"]!["setup"] != null ? "轮抽备战" : "轮抽选将";
        string reason = ((string?)View["endReason"] ?? _rankedInfo?.Reason) switch
        {
            "clock_timeout" => winner == Seat.ToString() ? "对手时间耗尽" : "我方时间耗尽",
            "concede" => winner == Seat.ToString() ? "对手认输" : "我方认输",
            "disconnect_timeout" => "掉线超时",
            _ => "对局结束"
        };
        if (_rankedInfo != null || _customInfo != null)
        {
            Hud($"{stage}   ·   {reason}", 800, 454, 19, Muted);
            if (_rankedInfo is { } ranked)
            {
                string score = ranked.Reason == "storage_error" ? "积分更新异常，请稍后查看战绩" :
                    $"积分  {ranked.Me.Rating}  ({ranked.Change:+0;-0;0})     ·     {RankText(ranked.Me)}";
                Hud(score, 800, 496, 25, ranked.Change < 0 ? Coral : Aqua);
            }
            else Hud($"自定义房间 #{_customInfo!.Id}   ·   不计入排位战绩", 800, 496, 23, Aqua);
            CommandButton(new(520, 548, 258, 60), _customInfo != null ? "返回房间大厅" : "返回排位大厅", ReturnToLobby, true);
            CommandButton(new(822, 548, 258, 60), "返回主菜单", () => Go(Page.Home));
            return;
        }
        string summary = $"{stage}   ·   {reason}";
        if (_mode == "pve") summary += $"   ·   {DifficultyName(_botDifficulty)}";
        Hud(summary, 800, 476, 22, Muted);
        if (_mode is "hotseat" or "pve")
        {
            CommandButton(new(520, 536, 258, 64), _practice == null ? "再来一局" : "再练一次", () => Start(_mode, _practice), true);
            CommandButton(new(822, 536, 258, 64), "返回主菜单", Back);
        }
        else CommandButton(new(655, 542, 290, 60), "返回主菜单", Back, true);
    }
}
