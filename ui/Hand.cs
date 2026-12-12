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
                Card card = Face(id);
                bool placed = _draft.ContainsValue(id);
                bool enabled = Active && (hero
                    ? !placed && _draft.Count < Required && Legal["deploy"]!["heroes"]!.AsArray().Any(n => (int)n! == id)
                    : (bool?)Option(id)?["legal"] == true);
                Rect2 rect = RackBox(hero, i, row.Length);
                bool hover = rect.HasPoint(_pointer) && (i == row.Length - 1 || !RackBox(hero, i + 1, row.Length).HasPoint(_pointer));
                bool selected = id == _selected;
                Rect2 b = Offset(rect, 0, selected ? -22 : hover && !_drag ? -10 : 0);
                if (!_drag || !selected)
                {
                    float t = DrawProgress(id);
                    if (t < 1)
                    {
                        b = Center(new Vector2(1455, 614).Lerp(b.GetCenter(), Ease(t)), b.Size * (.2f + .8f * Ease(t)));
                        b = Offset(b, 0, -80 * Mathf.Sin(t * Mathf.Pi));
                    }
                    PaintCard(card, b, Entity(id), selected || enabled && hover, placed || !enabled && !Watching && !Deploying);
                }
                string label = "";
                if (placed) label = "已部署";
                else if (hero && (int?)Entity(id)["respawnAt"] is { } round && round > (int)View["round"]!) label = $"第 {round} 轮归队";
                else if (!hero && CanPass && (string?)Option(id)?["reason"] == "color_locked") label = "未点亮";
                if (label != "")
                {
                    Panel(Center(b.GetCenter(), new(107, 32)), Alpha(Ink, .91f), Gold, 5);
                    Text(label, b.GetCenter().X, b.GetCenter().Y, 16, Ivory);
                }
                _hits.Add(new(rect.Merge(b), () =>
                {
                    if (placed) _draft.Remove(_draft.First(p => p.Value == id).Key);
                    else if (Watching || hero && !enabled) _detail = card;
                    else SelectCard(id, enabled);
                }, card, enabled ? id : 0));
            }
        }
    }

    private void Controls()
    {
        if (Watching)
        {
            bool end = _index == _recording!.Frames.Count - 1;
            Button(new(1321, 688, 248, 66), end ? "重新播放" : _paused ? "继续" : "暂停", PrimaryAction, true, !Busy);
            Button(new(1321, 780, 248, 54), "下一步", () => { _paused = true; NextStep(); }, enabled: !end && !Busy);
            return;
        }
        if (MyPrompt && (string?)View["pendingInput"]!["kind"] == "choose_one")
        {
            Button(new(1321, 696, 248, 60), "向左斜攻", () => Respond("left"), true, Active);
            Button(new(1321, 779, 248, 60), "向右斜攻", () => Respond("right"), true, Active);
            return;
        }
        bool ready = Deploying ? _draft.Count == Required : CanPass;
        string action = Deploying ? "确认部署" : MyPrompt ? "选择目标" :
            CanPass ? (int?)View["consecutivePasses"] > 0 ? "让过并战斗" : "让 过" : "等待对手";
        Button(new(1320, 710, 248, 77), action, PrimaryAction, true, ready && Active, 25);
        Text(Deploying ? "点击或拖动英雄" : "右键查看卡牌", 1444, 824, 18, Mist, false);
    }

    private void Tooltip(Card card, Rect2 box)
    {
        float x = Mathf.Clamp(box.GetCenter().X, 207, 1393);
        float y = box.GetCenter().Y > 380 ? box.Position.Y - 99 : box.End.Y + 99;
        var panel = Center(new(x, y), new(385, 155));
        Panel(panel, Alpha(Shadow, .97f), card.Tint, 12);
        Text(card.Name + "   ·   " + card.Type, x, y - 41, 22, card.Tint);
        Paragraph(card.Text, x, y + 5, 19, 18);
    }

    private void EndDialog()
    {
        _hits.Clear();
        DrawRect(ScreenRect, Alpha(Shadow, .81f));
        Panel(new(421, 251, 758, 396), Ink, Gold, 25, 2);
        if (_confirm)
        {
            Text("暂离战线", 800, 333, 38, Ivory);
            Rule(800, 399, 364);
            Text(_mode is "join" or "host" ? "联机对战中的倒计时仍会继续" : "认输将结束当前对局", 800, 446, 20, Mist, false);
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
        Text($"第 {View["round"]} 回合   ·   对局结束", 800, 476, 22, Mist, false);
        Button(new(655, 542, 290, 60), "返回主菜单", Back, true);
    }
}
