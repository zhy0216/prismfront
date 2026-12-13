using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private void Home()
    {
        AudioControls(1290, 830);
        const int center = 352;
        float rise = 26 * (1 - Ease(Age / .9f));
        Rule(center, 145 + rise, 318);
        Text("棱 镜 前 线", center, 223 + rise, 86, Ivory);
        Text("P R I S M F R O N T", center, 306 + rise, 29, Gold);
        Button(new(139, 381, 426, 78), "人 机 对 战", () => Start("pve"), true, size: 28);
        Button(new(139, 478, 205, 62), "同屏双人", () => Start("hotseat"));
        Button(new(360, 478, 205, 62), "联机对战", () => Go(Page.Online));
        Button(new(139, 573, 49, 43), "‹", () => CycleDeck(-1), size: 30);
        Button(new(516, 573, 49, 43), "›", () => CycleDeck(1), size: 30);
        string label = IsPreset ? $"牌组   {CurrentDeck.Name}   ·   {DeckNotes[_deckIndex]}" : CurrentDeck.Name;
        Text(label, center, 594, 21, IsPreset ? Ivory : Aqua, false, 301);
        Button(new(139, 637, 205, 55), "编辑牌组", () => EditDeck(CurrentDeck));
        Button(new(360, 637, 205, 55), "载入牌组", OpenDeckList);
        Rule(center, 724, 425);
        MenuLink(187, "卡牌图鉴", Page.Gallery);
        MenuLink(center, "战例回放", Page.Replays);
        MenuLink(517, "玩法指引", Page.Guide);
        if (_clock < _noticeUntil) Text(_notice, center, 837, 19, Aqua, false, 495);
    }

    private void CycleDeck(int delta)
    {
        _deckIndex = (_deckIndex + _decks.Count + delta) % _decks.Count;
        _notice = "";
    }

    private void MenuLink(int x, string label, Page page)
    {
        Rect2 b = new(x - 76, 742, 152, 60);
        bool hover = b.HasPoint(_pointer);
        Text(label, x, 772, 23, hover ? Ivory : Gold);
        if (hover) Spark(new(x, 803), 6, Gold);
        _hits.Add(new(b, () => Go(page)));
    }

    private void Header(string title)
    {
        Button(new(57, 48, 140, 51), "‹  返回", Back);
        Text(title, 800, 64, 37, Ivory);
        Rule(800, 108, 390);
    }

    private void Online()
    {
        Panel(new(399, 211, 802, 485), Alpha(Ink, .95f), Gold, 23);
        Text("联机对战", 800, 281, 41, Ivory);
        Rule(800, 343, 340);
        bool waiting = _page == Page.Waiting;
        if (!waiting)
        {
            Text($"双方使用房主的牌组   ·   本机已选「{CurrentDeck.Name}」", 800, 382, 19, Mist, false, 720);
            Text("默认端口 27355   ·   可填写 IP:端口", 800, 491, 18, Mist, false);
            Button(new(531, 529, 253, 58), "创建房间", () => Start("host"));
            Button(new(816, 529, 253, 58), "加入房间", () => Start("join"), true);
        }
        else
        {
            Spark(new(800, 411), 15 + 8 * Mathf.Sin(Age * 4), Aqua);
            Text(_notice, 800, 505, 23, Ivory, false, 735);
        }
        Button(new(713, 610, 174, 51), "返回", Back);
    }

    private void Guide()
    {
        Header("玩法指引");
        string[] headings = ["秘密部署", "调遣友军", "争夺先手", "战斗预览", "攻破基地"];
        string[] lines =
        [
            "首轮部署两名英雄，解锁同色手牌。第二轮补上第三名。阵亡英雄休整一轮后归队。左下为攻击，右下为生命。",
            "每轮一次，花 1 光晶将友军拖到相邻空位，挡住来袭的敌军，或闪开直攻基地。眩晕时无法调遣或出击。",
            "双方轮流出牌、调遣或让过。最先让过的人获得下轮先手。对手继续行动，你仍可出牌。",
            "悬停落点或目标可预览。青色箭头为我方，红色为敌方，数字表示基地伤害，红叉表示预计阵亡。",
            "双方连续让过后同时出击，前方无人就直攻基地。每轮补两张牌并回满光晶。击破敌方基地即获胜。"
        ];
        for (int i = 0; i < headings.Length; i++)
        {
            float y = 194 + i * 116;
            Diamond(new(165, y), 29, Ink, Gold, 1.2f);
            Text((i + 1).ToString(), 165, y, 25, Ivory);
            Text(headings[i], 852, y - 24, 26, Gold);
            Text(lines[i], 852, y + 20, 22, Ivory, false, 1240);
        }
        Rule(800, 743, 820);
        Text("右键查看卡牌或取消选择     ·     空格确认部署或让过     ·     Esc 返回     ·     F11 全屏", 800, 808, 20, Mist, false);
    }

    private void Gallery()
    {
        Header("卡牌图鉴");
        for (int i = 0; i < Factions.Length; i++)
        {
            int index = i;
            Button(new(475 + i * 225, 137, 200, 50), FactionNames[i], () => _faction = index, i == _faction);
        }
        var cards = _library.All.Values.Where(c => c.Faction == Factions[_faction]).ToArray();
        int columns = (cards.Length + 1) / 2;
        for (int i = 0; i < cards.Length; i++)
        {
            int row = i / columns, count = row == 0 ? columns : cards.Length - columns;
            var cell = Center(new(800 + (i % columns - (count - 1) * .5f) * 190, 364 + 300 * row), new(160, 241));
            var card = cards[i];
            bool hover = cell.HasPoint(_pointer) && _detail == null;
            float offset = 52 * (1 - Ease((Age - i * .025f) / .42f));
            PaintCard(card, Offset(ScaleAt(cell, hover ? 1.08f : 1), 0, offset), lit: hover);
            _hits.Add(new(cell, () => _detail = card, card));
        }
        var focus = At(_pointer)?.Card;
        Text(focus == null ? $"{cards.Length} 张   ·   点击卡牌查看原画与能力" : $"{focus.Name}   ·   {focus.Text}",
            800, 854, 21, focus?.Tint ?? Mist, false);
    }

    private void Detail(Card card)
    {
        _hits.Clear();
        _hits.Add(new(ScreenRect, () => _detail = null));
        DrawRect(ScreenRect, Shadow);
        var image = Center(new(476, 450), new(786, 786));
        Glow(image.GetCenter(), 1180, 1050, Alpha(card.Tint, .25f));
        Panel(image.Grow(7), Ink, Gold, 4, 2);
        DrawTextureRectRegion(card.Art, image, card.Region);
        Text(card.Type + "   ·   " + card.Id, 1139, 238, 21, card.Tint, false);
        Text(card.Name, 1139, 315, 54, Ivory);
        Text(card.English, 1139, 386, 24, Gold);
        Rule(1139, 441, 391);
        string stats = (card.Hero ? "" : $"光晶 {card.Cost}    ") + (card.Spell ? "" : $"攻击 {card.Attack}    生命 {card.Health}");
        Text(stats.Trim(), 1139, 495, 24, Ivory, false);
        Paragraph(card.Text, 1139, 564, 22, 18);
        string note = card.Id switch
        {
            "PF1_B03" => "沉默会移除能力、状态和附魔，斜攻改为正面出击。",
            "PF1_B04" or "PF1_B09" => "眩晕期间无法调遣或出击，战斗结束时解除。",
            "PF1_G04" => "强化会保留，离开相邻位置也不会消失。",
            "PF1_G09" => "只有紧挨长老的友军才享受光环。",
            "PF1_R04" => "目标格为空或超出战线时，直攻敌方基地。",
            "PF1_G06" => "受到致命攻击时也会反击。",
            _ => ""
        };
        if (note.Length > 0) Text(note, 1139, 616, 18, Mist, false, 515);
        Button(new(1039, 704, 200, 56), "关闭", () => _detail = null, true);
    }

    private void Paragraph(string text, float x, float y, int size, int length)
    {
        for (int i = 0; i < text.Length; i += length)
            Text(text.Substring(i, Math.Min(length, text.Length - i)), x, y + (i / length) * size * 1.53f, size, Ivory, false);
    }

    private List<Recording>[] _replays = [];
    private Recording? _recording;
    private string? _lastMatch;
    private int _replaySeat, _index;
    private float _nextFrame;
    private bool _paused;

    private void LoadReplays() => _replays = [Recording.Load(0), Recording.Load(1)];

    private void ReplayList()
    {
        Header("战例回放");
        for (int i = 0; i < _replays[_replaySeat].Count; i++)
        {
            var replay = _replays[_replaySeat][i];
            Button(new(398, 149 + 76 * i, 804, 57), replay.Scenario, () => Watch(replay.Name, _replaySeat));
        }
        Button(new(398, 788, 383, 55), $"切换视角   ·   玩家 {_replaySeat + 1}", () => _replaySeat = 1 - _replaySeat);
        Button(new(820, 788, 382, 55), "最近一局", () =>
        {
            try { WatchFile(_lastMatch!, _replaySeat); }
            catch (Exception) { Notify("战报损坏或与当前版本不兼容"); }
        }, enabled: _lastMatch != null);
        if (_clock < _noticeUntil) Text(_notice, 800, 872, 18, Coral, false);
    }

    private void WatchFile(string path, int seat)
    {
        var json = File.ReadAllText(ProjectSettings.GlobalizePath(path));
        Watch(Recording.FromMatch(JsonNode.Parse(json)!.AsObject(), seat), seat);
    }

    private void Watch(string name, int seat) =>
        Watch(_replays[seat].FirstOrDefault(r => r.Name == name) ?? _replays[seat][0], seat);

    private void Watch(Recording recording, int seat)
    {
        ClearBoard();
        _mode = "watch";
        _recording = recording;
        _index = -1;
        _paused = false;
        _replaySeat = seat;
        NextStep();
    }

    private void NextStep()
    {
        if (_recording == null || Busy) return;
        if (++_index == _recording.Frames.Count)
        {
            _audio.StopEffects();
            _index = 0;
            _current = null;
        }
        var frame = _recording.Frames[_index];
        Receive(frame.View, frame.Legal, _replaySeat, frame.Events);
        _nextFrame = _clock + 1.6f;
        if (_index == _recording.Frames.Count - 1) _paused = true;
    }
}
