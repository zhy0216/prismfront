using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static Rect2 RackBox(bool hero, int n, int total)
    {
        float spread = Math.Min(144, (hero ? 296f : 640f) / Math.Max(1, total - 1));
        float x = (hero ? 245 : 883) + (n - (total - 1) * .5f) * spread;
        return Center(new(x, 777), new(127, 188));
    }

    private void Rack()
    {
        int[] heroes = Zone(Seat, "fountain"), hand = Zone(Seat, "hand");
        Text("复 燃 泉", 245, 648, 20, Gold);
        Text($"手 牌   ·   {hand.Length}", 883, 648, 20, Gold);
        DrawLine(new(473, 651), new(473, 870), Alpha(Gold, .5f));
        DrawLine(new(1291, 651), new(1291, 870), Alpha(Gold, .5f));
        if (heroes.Length == 0) Text("承光者已出战", 245, 777, 20, Mist, false);
        if (hand.Length == 0) Text("暂无手牌", 883, 777, 20, Mist, false);
        foreach (int[] row in new[] { heroes, hand })
        {
            bool hero = row == heroes;
            for (int i = 0; i < row.Length; i++)
            {
                int id = row[i];
                if (hero && Returning(id)) continue;
                Card card = Face(id);
                bool enabled = Active && !hero && (bool?)Option(id)?["legal"] == true;
                Rect2 rect = RackBox(hero, i, row.Length);
                bool hover = rect.HasPoint(_pointer) && (i == row.Length - 1 || !RackBox(hero, i + 1, row.Length).HasPoint(_pointer));
                bool selected = id == _selected;
                Rect2 b = Offset(rect, 0, selected ? -22 : hover && !_drag ? -10 : 0);
                b = RackMotion(id, hero, b);
                if (!_drag || !selected)
                {
                    float t = DrawProgress(id);
                    if (t < 1)
                    {
                        b = Center(new Vector2(1455, 614).Lerp(b.GetCenter(), Ease(t)), b.Size * (.2f + .8f * Ease(t)));
                        b = Offset(b, 0, -80 * Mathf.Sin(t * Mathf.Pi));
                    }
                    if (t <= 0 && _previous != null) continue;
                    // Heroes return at printed stats. Historical scenarios have
                    // their own stats and use PF1 illustrations only as stand-ins.
                    bool fresh = hero && (string?)Entity(id)["cardId"] == card.Id;
                    PaintCard(card, b, fresh ? null : Entity(id), selected || enabled && hover, !enabled && !Watching && !Deploying);
                }
                string label = "";
                if (hero && (int?)Entity(id)["respawnAt"] is { } round && round > (int)View["round"]!) label = $"第 {round} 轮归队";
                else if (!hero && CanPass && (string?)Option(id)?["reason"] == "color_locked")
                    label = card.Faction switch { "red" => "缺红色英雄", "blue" => "缺蓝色英雄", _ => "缺绿色英雄" };
                if (label != "")
                {
                    Panel(Center(b.GetCenter(), new(107, 32)), Alpha(Ink, .91f), Gold, 5);
                    Text(label, b.GetCenter().X, b.GetCenter().Y, 16, Ivory);
                }
                _hits.Add(new(rect.Merge(b), () =>
                {
                    if (Watching || hero) _detail = card;
                    else SelectCard(id, enabled);
                }, card, enabled ? id : 0));
            }
        }
    }

    private void Controls()
    {
        if (Watching)
        {
            bool end = LastReplayFrame;
            Button(new(1321, 688, 248, 66), end ? "重新播放" : _paused ? "继续" : "暂停", PrimaryAction, true, !Busy);
            Button(new(1321, 780, 248, 54), "下一步", () => { _paused = true; NextStep(); }, enabled: !end && !Busy);
            return;
        }
        if (MyPrompt && (string?)View["pendingInput"]!["kind"] == "choose_one")
        {
            foreach (var branch in BranchChoices())
                Button(branch.Box, branch.Label, () => Respond(branch.Key), true, Active);
            return;
        }
        if (DeploymentStage)
        {
            DeploymentControls();
            return;
        }
        string action = MyPrompt ? "选择目标" :
            CanPass ? (int?)View["consecutivePasses"] > 0 ? "让过并战斗" : "让 过" : "等待对手";
        if ((string?)View["phase"] == "actions" && !MyPrompt)
        {
            bool choosing = _selectMover || Moving;
            bool used = (bool)View["players"]![Seat]!["shifted"]!;
            string shift = used ? "本轮已调遣" : choosing ? "取消调遣" : "调遣   ·   1 光晶";
            Button(new(1320, 640, 248, 54), shift, () =>
            {
                _selected = 0;
                _selectMover = !choosing;
            }, choosing, Active && Legal["shift"]!.AsArray().Count > 0, 20);
        }
        Button(new(1320, 710, 248, 77), action, PrimaryAction, true, CanPass && Active, 25);
        if (MyPrompt)
        {
            bool firstTarget = MyPrompt && View["pendingInput"]!["firstTarget"] == null &&
                Face((int)View["pendingInput"]!["source"]!).Id is "PF1_B01" or "PF1_G11";
            Text(firstTarget ? "第一目标  ·  1 / 2" : "悬停预览结算", 1444, 824, 18, Mist, false);
        }
        else
        {
            int? next = (int?)View["firstPasser"];
            string first = next == null ? "先让过，获下轮先手" : next == Seat ? "下轮先手    我方" : "下轮先手    对手";
            Text(first, 1444, 818, 19, next == null ? Gold : next == Seat ? Aqua : Coral);
            Text("右键查看卡牌", 1444, 852, 16, Mist, false);
        }
    }

    // Keep arrows, targets and the two damage forecasts clear while reading a card.
    private void Tooltip(Card card, int id, float y)
    {
        string title = card.Name + "   ·   " + (card.Hero ? _library.Heroes[card.Id].Theme : card.Type);
        if (card.HeroId is string owner) title += $"   ·   {_library.Get(owner).Name}专属";
        string note = CardNote(card);
        if (id > 0)
        {
            var unit = Entity(id);
            var flags = unit["flags"]!;
            if ((int?)unit["tags"]?["armor"] is > 0)
                title += $"   ·   护甲 {unit["armorLeft"]} / {unit["tags"]!["armor"]}";
            if ((bool?)flags["silenced"] == true) note = "已沉默，原有能力失效。";
            if ((bool?)flags["taunt"] == true) note = "嘲讽会吸引正面和相邻两格的敌军。";
            if ((bool?)flags["feeble"] == true)
                note = (bool?)flags["taunt"] == true ? "嘲讽会吸引三格敌军，羸弱会让基地承受攻击溢伤。" :
                    "羸弱使基地承受超过剩余护甲与生命的攻击伤害。";
        }
        Panel(Center(new(910, y - 2), new(710, 88)), Alpha(Shadow, .88f), card.Tint, 12);
        Text(title, 910, y - (note.Length > 0 ? 28 : 20), 20, card.Tint);
        Text(card.Text, 910, y + (note.Length > 0 ? -2 : 14), 20, Ivory, false, 670);
        if (note.Length > 0) Text(note, 910, y + 24, 18, Mist, false, 670);
    }

    private void EndDialog()
    {
        _hits.Clear();
        DrawRect(ScreenRect, Alpha(Shadow, .81f));
        Panel(new(421, 251, 758, 396), Ink, Gold, 25, 2);
        AudioControls(800, 700);
        if (_confirm)
        {
            Text("暂离战线", 800, 333, 38, Ivory);
            Rule(800, 399, 364);
            string warning = _mode switch
            {
                "ranked" when !_session.CanSubmit => "对局暂停中，掉线超时会被判负",
                "ranked" => "认输将计为一场负局，倒计时仍会继续",
                "join" or "host" => "联机对战中的倒计时仍会继续",
                _ => "认输将结束当前对局"
            };
            Text(warning, 800, 446, 20, Mist, false);
            Button(new(520, 516, 258, 64), "继续对局", () => _confirm = false, true);
            Button(new(822, 516, 258, 64), _session.CanSubmit ? "确认认输" : "退出对局", () =>
            {
                _confirm = false;
                _handover = false;
                if (_session.CanSubmit) _session.Submit(new() { ["t"] = "concede" });
                else Go(Page.Home);
            });
            return;
        }
        var winner = View["winner"]!.ToString();
        string result = winner == "draw" ? "平局" : _mode == "hotseat" ? $"玩家 {int.Parse(winner) + 1} 获胜" :
            winner == Seat.ToString() ? "胜 利" : "落 败";
        Glow(new(800, 360), 535, 274, Alpha(Gold, .24f + .06f * Mathf.Sin(_clock * 2)));
        float t = Ease((_elapsed - _duration) / 1.2f);
        foreach (var sign in new[] { -1, 1 })
            Spark(new(800 + sign * (125 + 127 * t), 353), 12 + 9 * (1 - t), Gold);
        Text(result, 800, 360, 56, Ivory);
        Rule(800, 425, 396);
        if (_rankedInfo is { } ranked)
        {
            string reason = ranked.Reason switch
            {
                "concede" => winner == Seat.ToString() ? "对手认输" : "我方认输",
                "disconnect_timeout" => "掉线超时",
                _ => "对局结束"
            };
            Text($"第 {View["round"]} 回合   ·   {reason}", 800, 454, 19, Mist, false);
            string score = ranked.Reason == "storage_error" ? "积分更新异常，请稍后查看战绩" :
                $"积分  {ranked.Me.Rating}  ({ranked.Change:+0;-0;0})     ·     {RankText(ranked.Me)}";
            Text(score, 800, 496, 25, ranked.Change < 0 ? Coral : Aqua);
            Button(new(520, 548, 258, 60), "返回排位大厅", ReturnToLobby, true);
            Button(new(822, 548, 258, 60), "返回主菜单", () => Go(Page.Home));
            return;
        }
        Text($"第 {View["round"]} 回合   ·   对局结束", 800, 476, 22, Mist, false);
        if (_mode is "hotseat" or "pve")
        {
            Button(new(520, 536, 258, 64), "再来一局", () => Start(_mode), true);
            Button(new(822, 536, 258, 64), "返回主菜单", Back);
        }
        else Button(new(655, 542, 290, 60), "返回主菜单", Back, true);
    }
}
