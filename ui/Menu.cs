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
        if (_notice.Length > 0 && _clock < _noticeUntil) Text(_notice, center, 837, 19, Aqua, false, 495);
        else
        {
            int index = Array.IndexOf(Presets, "breakthrough");
            var link = new Rect2(189, 812, 326, 48);
            bool selected = _deckIndex == index;
            Color hue = link.HasPoint(_pointer) ? Ivory : Aqua;
            Text(selected ? "查看破阵新卡   ›" : "选用新牌组   ·   破阵   ›", center, 836, 20, hue);
            _hits.Add(new(link, () =>
            {
                if (selected) Go(Page.Gallery);
                else _deckIndex = index;
            }));
        }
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

    private bool _keywordGuide;

    private void Guide()
    {
        Header("玩法指引");
        Button(new(222, 48, 149, 51), "基本规则", () => _keywordGuide = false, !_keywordGuide, size: 20);
        Button(new(383, 48, 149, 51), "破阵机制", () => _keywordGuide = true, _keywordGuide, size: 20);
        if (_keywordGuide)
            Button(new(1248, 48, 292, 51), "观看破阵战例   ›", () => Watch("breakthrough", 0), true, size: 21);
        string[] headings = _keywordGuide ? ["护甲与穿刺", "嘲讽", "羸弱", "迅捷", "战前与召唤"]
            : ["秘密部署", "调遣友军", "争夺先手", "战斗预览", "攻破基地"];
        string[] lines = _keywordGuide ?
        [
            "蓝盾数字为剩余护甲。每点抵挡1点伤害，用完下轮回满。穿刺绕过护甲，圣盾仍能抵挡。",
            "嘲讽吸引正面和左右各一格的敌军出击，覆盖斜攻。多个目标优先正面，再左后右。决斗不受影响。",
            "攻击羸弱单位时，超过其剩余护甲和生命的伤害打到基地。法术伤害不溢出。金色数字标出预计溢伤。",
            "打出迅捷牌后仍由你行动，可接着出牌、调遣或让过。首次让过的人仍会获得下轮先手。",
            "战前效果先于双方出击。幼狼从最左空格入场，当轮就能攻击。幼狼只有2点生命且羸弱，小心被打穿。"
        ] :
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

    private bool _showExpansion;

    private void CollectionTabs()
    {
        Button(new(222, 48, 149, 51), "基础卡牌", () => _showExpansion = false, !_showExpansion, size: 20);
        Button(new(383, 48, 149, 51), "破阵新卡", () => _showExpansion = true, _showExpansion, size: 20);
    }

    private void Gallery()
    {
        Header("卡牌图鉴");
        CollectionTabs();
        for (int i = 0; i < Factions.Length; i++)
        {
            int index = i;
            Button(new(475 + i * 225, 137, 200, 50), FactionNames[i], () => _faction = index, i == _faction);
        }
        var cards = _library.All.Values.Where(c => c.Faction == Factions[_faction] && c.Breakthrough == _showExpansion)
            .OrderBy(c => !c.Hero && !c.Collectible).ToArray();
        int columns = _showExpansion ? cards.Length : (cards.Length + 1) / 2;
        for (int i = 0; i < cards.Length; i++)
        {
            int row = i / columns, count = row == 0 ? columns : cards.Length - columns;
            float spacing = _showExpansion ? Math.Min(270, 1460f / columns) : 190;
            float x = 800 + (i % columns - (count - 1) * .5f) * spacing;
            var cell = _showExpansion ? Center(new(x, 432), new(205, 305))
                : Center(new(x, 364 + 300 * row), new(160, 241));
            var card = cards[i];
            bool hover = cell.HasPoint(_pointer) && _detail == null;
            float offset = 52 * (1 - Ease((Age - i * .025f) / .42f));
            PaintCard(card, Offset(ScaleAt(cell, hover ? 1.08f : 1), 0, offset), lit: hover);
            if (_showExpansion) CardCaption(card, x, 648 + offset);
            _hits.Add(new(cell, () => _detail = card, card));
        }
        var focus = At(_pointer)?.Card;
        Text(focus == null ? $"{cards.Length} 张   ·   点击卡牌查看原画与能力" : $"{focus.Name}   ·   {focus.Text}",
            800, 854, 21, focus?.Tint ?? Mist, false);
    }

    // Split short rules at punctuation when possible, keeping words and numbers together.
    private void CardCaption(Card card, float x, float y)
    {
        string text = card.Text.TrimEnd('。');
        if (text.Length <= 10)
        {
            Text(text, x, y, 19, Ivory, false, 190);
            return;
        }
        int split = text.IndexOfAny(['。', '，', '或']) + 1;
        if (split <= 0 || split > 10 || text.Length - split > 10) split = (text.Length + 1) / 2;
        Text(text[..split].TrimEnd('。', '，'), x, y - 15, 19, Ivory, false, 190);
        Text(text[split..], x, y + 15, 19, Ivory, false, 190);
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
        string stats = (card.Collectible ? $"光晶 {card.Cost}    " : "") + (card.Spell ? "" : $"攻击 {card.Attack}    生命 {card.Health}")
            + (card.Armor > 0 ? $"    护甲 {card.Armor}" : "");
        Text(stats.Trim(), 1139, 495, 24, Ivory, false);
        Paragraph(card.Text, 1139, 564, 22, 18);
        string note = CardNote(card);
        if (note.Length > 0) Text(note, 1139, 616, 18, Mist, false, 515);
        Button(new(1039, 704, 200, 56), "关闭", () => _detail = null, true);
    }

    private static string CardNote(Card card) => card.Id switch
    {
        "PF1_B03" => "沉默会移除能力、状态和附魔，斜攻改为正面出击。",
        "PF1_B04" or "PF1_B09" => "眩晕期间无法调遣或出击，战斗结束时解除。",
        "PF1_G04" => "强化会保留，离开相邻位置也不会消失。",
        "PF1_G09" => "只有紧挨长老的友军才享受光环。",
        "PF1_R04" => "目标格为空或超出战线时，直攻敌方基地。",
        "PF1_G06" => "受到致命攻击时也会反击。",
        "PF1_R12" => "打出后继续行动。遭到攻击时，溢伤由我方基地承受。",
        "PF1_R13" or "PF1_G16" => "吸引正面及两侧敌军出击。护甲每点抵挡1点伤害。",
        "PF1_R14" or "PF1_B13" => "攻击羸弱单位时，超过护甲与剩余生命的伤害转给其基地。",
        "PF1_R15" or "PF1_B12" or "PF1_B14" => "穿刺绕过护甲，仍会被圣盾抵挡。",
        "PF1_R16" => "只强化施放时在场的友军。可以先召唤幼狼再施放。",
        "PF1_G13" or "PF1_G15" => "护甲消耗后下轮回满。治疗只恢复生命。",
        "PF1_G14" or "PF1_G17" => "幼狼为2攻2血的羸弱随从，入场当轮即可攻击。满场时停止召唤。",
        "PF1_WOLF" => "受到攻击时，超过剩余护甲与生命的伤害转给我方基地。",
        "PF1_B11" => "迅捷牌结算后，行动权仍在你手中。",
        "PF1_B15" => "两种效果只能选一种。悬停按钮可预览本轮战斗。",
        _ => ""
    };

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

    private void LoadReplays()
    {
        _replays = [Recording.Load(0), Recording.Load(1)];
        for (int seat = 0; seat < 2; seat++)
            _replays[seat].Insert(0, Recording.Breakthrough(seat));
    }

    private void ReplayList()
    {
        Header("战例回放");
        for (int i = 0; i < _replays[_replaySeat].Count; i++)
        {
            var replay = _replays[_replaySeat][i];
            Button(new(398, 141 + 70 * i, 804, 55), replay.Scenario, () => Watch(replay.Name, _replaySeat),
                replay.Name == "breakthrough");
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
        _nextFrame = _clock + (frame.Caption != null ? 3f : 1.6f);
        if (LastReplayFrame) _paused = true;
    }
}
