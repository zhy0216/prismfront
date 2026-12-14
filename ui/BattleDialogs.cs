using Godot;

namespace Prismfront;

public partial class Front
{
    private int _detailUnit;

    private void BattleToast(string message)
    {
        float width = Math.Clamp(_sans.GetStringSize(message, fontSize: 20).X + 36, 350, 1160);
        var box = Center(new(800, AxisY), new(width, 46));
        var deep = new Color("061623f5");
        DrawRect(box, deep);
        GradientBar(new(box.Position.X - 86, box.Position.Y, 86, 46), Alpha(deep, 0), deep);
        GradientBar(new(box.End.X, box.Position.Y, 86, 46), deep, Alpha(deep, 0));
        Hud(message, 800, AxisY, 20, new("b9fff9"), width - 28);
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

    private void InspectCard(Card card)
    {
        var unit = _detailUnit > 0 && (string?)Entity(_detailUnit)?["cardId"] == card.Id ? Entity(_detailUnit) : null;
        bool skills = card.Hero && Legal["useSkill"] != null;
        var box = Center(new(800, 450), new(544, skills ? 738 : 672));
        BattleDialog(box, card.Name, Back);
        var art = Center(new(800, box.Position.Y + 270), new(380, 380));
        DrawTextureRectRegion(card.Art, art, card.Region);
        Plate(art, default, Tone(card));
        float y = art.End.Y + 35;
        string type = card.Type + (card.Cost > 0 ? $"    {card.Cost} 光晶" : "");
        Hud(type, card.Spell ? 800 : 710, y, 18, Tone(card));
        if (!card.Spell) Stats(card, Center(new(895, y), new(166, 38 * 166 / LaneWidth)), unit);
        if (skills)
        {
            var profile = _library.Heroes[card.Id];
            Hud($"被动 · {profile.Passive.Name}", 800, y + 49, 18, Cyan);
            Hud(profile.Passive.Text, 800, y + 80, 18, Bright, 465);
            Hud($"主动 · {profile.Active.Name}    {profile.Active.Cost} 光晶    {profile.Active.Timing}", 800, y + 128, 18, Cyan);
            Hud(profile.Active.Text, 800, y + 159, 18, Bright, 465);
            string status = (int?)unit?["skillCooldown"] is > 0 and int remaining
                ? CooldownStatus(remaining) : card.Text;
            var link = Center(new(800, y + 206), new(486, 44));
            bool hover = link.HasPoint(_pointer);
            Plate(link, new("2c2820"), hover ? Gold : new("736345"));
            Hud($"招牌 · {profile.Signature.Name}    {status}    ›", 800, link.GetCenter().Y, 16, hover ? Ivory : Gold, 465);
            _hits.Add(new(link, () => _detail = profile.Signature, profile.Signature));
        }
        else
        {
            Hud(card.Text, 800, y + 57, 20, Bright, 468);
            Hud(CardNote(card), 800, y + 93, 16, Muted, 468);
            if (card.Support is { } support) Hud(support.Rule, 800, y + 122, 16, support.Tint, 468);
            if (card.HeroId is { } owner)
                Hud($"{_library.Get(owner).Name}  ·  {(card.Signature ? "招牌卡" : "专属卡")}", 800, y + 151,
                    16, card.Signature ? Gold : Tone(card));
        }
    }

    private void Tooltip(Hit hit)
    {
        var card = hit.Card!;
        var unit = hit.Unit == 0 ? null : Entity(hit.Unit);
        var flags = unit?["flags"];
        var lines = new List<(string Value, Color Color)>();
        if (card.Hero && Legal["useSkill"] != null)
        {
            var profile = _library.Heroes[card.Id];
            lines.Add(($"被动 · {profile.Passive.Name}", Cyan));
            lines.Add((profile.Passive.Text, Bright));
            lines.Add(($"主动 · {profile.Active.Name}   {profile.Active.Cost} 光晶   {profile.Active.Timing}", Cyan));
            lines.Add((profile.Active.Text, Bright));
            lines.Add(($"招牌 · {profile.Signature.Name}", Gold));
            if ((int?)unit?["skillCooldown"] is > 0 and int remaining)
                lines.Add((CooldownStatus(remaining), Gold));
            if (unit == null) lines.Add(($"攻击 {card.Attack}   护甲 {card.Armor}   生命 {card.Health}", Muted));
            else if (hit.Skill && SkillReason(SkillOption(hit.Unit)) is { Length: > 0 } reason &&
                (int?)unit["skillCooldown"] == 0)
                lines.Add((reason, Coral));
        }
        else lines.Add((card.Text, Bright));
        if ((bool?)flags?["silenced"] == true) lines.Add(("已沉默，原有能力失效。", Coral));
        if ((bool?)flags?["taunt"] == true) lines.Add(("嘲讽会吸引正面和相邻两格的敌军。", Steel));
        if ((bool?)flags?["feeble"] == true) lines.Add(("羸弱使基地承受攻击溢伤。", Coral));
        if ((int?)unit?["tags"]?["armor"] > 0)
            lines.Add(($"剩余护甲  {unit["armorLeft"]} / {unit["tags"]!["armor"]}", Steel));
        const float width = 349;
        float height = 67 + 29 * lines.Count;
        float x = hit.Box.Position.X > width + 20 ? hit.Box.Position.X - width - 14 : hit.Box.End.X + 14;
        float y = Math.Min(hit.Box.Position.Y, 886 - height);
        var box = new Rect2(x, y, width, height);
        DrawStyleBox(_cardShadow, box);
        Plate(box, new("102234"), new("568485"));
        Hud($"{card.Name}  ·  {card.Type}", x + 19, y + 29, 18, Cyan, width - 38, alignment: HorizontalAlignment.Left);
        foreach (var line in lines)
        {
            y += 29;
            Hud(line.Value, x + 19, y + 34, 16, line.Color, width - 38, alignment: HorizontalAlignment.Left);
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
            string warning = _mode switch
            {
                "ranked" when !_session.CanSubmit => "对局暂停中，掉线超时会被判负",
                "ranked" => "认输将计为一场负局，倒计时仍会继续",
                "join" or "host" => "联机对战中的倒计时仍会继续",
                _ => "认输将结束当前对局"
            };
            Hud(warning, 800, 446, 20, Muted);
            CommandButton(new(520, 516, 258, 64), "继续对局", Back, true);
            CommandButton(new(822, 516, 258, 64), _session.CanSubmit ? "确认认输" : "退出对局", () =>
            {
                _confirm = false;
                _handover = false;
                if (_session.CanSubmit) _session.Submit(new() { ["t"] = "concede" });
                else Go(Page.Home);
            });
            return;
        }
        CommandButton(new(1004, 273, 146, 42), "行动记录", OpenHistory, size: 17);
        var winner = View["winner"]!.ToString();
        string result = winner == "draw" ? "平局" : _mode == "hotseat" ? $"玩家 {int.Parse(winner) + 1} 获胜" :
            winner == Seat.ToString() ? "胜 利" : "落 败";
        Glow(new(800, 360), 535, 274, Alpha(Cyan, .24f + .06f * Mathf.Sin(_clock * 2)));
        float t = Ease((_elapsed - _duration) / 1.2f);
        foreach (var sign in new[] { -1, 1 })
            Spark(new(800 + sign * (125 + 127 * t), 353), 12 + 9 * (1 - t), Cyan);
        Hud(result, 800, 360, 56, Bright);
        DrawLine(new(602, 425), new(998, 425), SlateEdge);
        if (_rankedInfo is { } ranked)
        {
            string reason = ranked.Reason switch
            {
                "concede" => winner == Seat.ToString() ? "对手认输" : "我方认输",
                "disconnect_timeout" => "掉线超时",
                _ => "对局结束"
            };
            Hud($"第 {View["round"]} 回合   ·   {reason}", 800, 454, 19, Muted);
            string score = ranked.Reason == "storage_error" ? "积分更新异常，请稍后查看战绩" :
                $"积分  {ranked.Me.Rating}  ({ranked.Change:+0;-0;0})     ·     {RankText(ranked.Me)}";
            Hud(score, 800, 496, 25, ranked.Change < 0 ? Coral : Aqua);
            CommandButton(new(520, 548, 258, 60), "返回排位大厅", ReturnToLobby, true);
            CommandButton(new(822, 548, 258, 60), "返回主菜单", () => Go(Page.Home));
            return;
        }
        Hud($"第 {View["round"]} 回合   ·   对局结束", 800, 476, 22, Muted);
        if (_mode is "hotseat" or "pve")
        {
            CommandButton(new(520, 536, 258, 64), _practice == null ? "再来一局" : "再练一次", () => Start(_mode, _practice), true);
            CommandButton(new(822, 536, 258, 64), "返回主菜单", Back);
        }
        else CommandButton(new(655, 542, 290, 60), "返回主菜单", Back, true);
    }
}
