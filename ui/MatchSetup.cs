using Godot;

namespace Prismfront;

public partial class Front
{
    // A null opponent means a fresh draw at the start of each game, including rematches.
    private sealed class MatchSelection(int player, SavedDeck[] randomDecks)
    {
        public int Player = player;
        public int? Opponent;
        public SavedDeck[] RandomDecks { get; } = randomDecks;
    }

    private MatchSelection? _lineup;
    private BotDifficulty _botDifficulty = BotDifficulty.Medium;
    private bool _autoPass;
    private string BattleSettings => _testFolder == null ? "user://battle.cfg" : Path.Combine(_testFolder.FullName, "battle.cfg");

    private bool ReadAutoPass()
    {
        using var config = new ConfigFile();
        return Godot.FileAccess.FileExists(BattleSettings) && config.Load(BattleSettings) == Error.Ok &&
            (bool)config.GetValue("pve", "auto_pass", false);
    }

    private void AutoPassSwitch(Vector2 center)
    {
        var box = Center(center, new(266, 48));
        bool hover = box.HasPoint(_pointer);
        Color text = _autoPass || hover ? Cyan : Bright;
        Panel(box, Alpha(Ink, .9f), hover ? Cyan : SlateEdge, 10);
        Hud("无行动时自动让过", center.X - 29, center.Y, 20, text);
        SwitchTrack(center + new Vector2(94, 0), _autoPass, text);
        _hits.Add(new(box, () =>
        {
            _autoPass = !_autoPass;
            using var config = new ConfigFile();
            config.SetValue("pve", "auto_pass", _autoPass);
            if (config.Save(BattleSettings) != Error.Ok) GD.PushWarning("Unable to save battle settings.");
        }));
    }

    private static string DifficultyName(BotDifficulty difficulty) => difficulty switch
    {
        BotDifficulty.Easy => "简单难度",
        BotDifficulty.Medium => "中等难度",
        BotDifficulty.Insane => "疯狂的电脑",
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
    };

    private void PrepareMatch()
    {
        Go(Page.Lineup);
        if (_draftMode) return;
        _deckError = "";
        ReadDecks();
        if (_deckError != "") Notify(_deckError);
        _lineup = new(_deckIndex, _decks.Skip(Presets.Length).Where(d => d.Playable).ToArray());
    }

    private SavedDeck? OpponentDeck()
    {
        // Direct launches and LAN rooms retain the original shared deck.
        if (_lineup == null) return null;
        if (_lineup.Opponent is int index) return _decks[index];
        var saved = _lineup.RandomDecks;
        return saved.Length > 0 ? saved[Random.Shared.Next(saved.Length)] : _decks[Random.Shared.Next(Presets.Length)];
    }

    private static string LineupTitle(bool opponent) => opponent ? "AI 牌组" : "我的牌组";

    private void RandomizeOpponent()
    {
        _lineup!.Opponent = null;
        ShowDeckDialog(DeckDialog.None);
    }

    private void DrawLineup()
    {
        Button(new(57, 48, 140, 51), "‹  返回", Back);
        Text("人机对战", 800, 41, 35, Ivory);
        void Difficulty(int x, BotDifficulty level) =>
            Button(Center(new(x, 105), new(184, 54)), DifficultyName(level), () => _botDifficulty = level,
                primary: _botDifficulty == level);
        Difficulty(600, BotDifficulty.Easy);
        Difficulty(800, BotDifficulty.Medium);
        Difficulty(1000, BotDifficulty.Insane);
        AutoPassSwitch(new(1355, 82));
        Hud("「让过并战斗」仍需确认", 1355, 126, 16, Muted);

        if (_draftMode)
        {
            var box = new Rect2(424, 160, 752, 534);
            Panel(box, Alpha(Ink, .93f), Gold, 28, 1.5f);
            Panel(box.Grow(-6), default, Alpha(Gold, .38f), 24);
            Text("英雄轮抽", 800, 211, 30, Gold);
            Rule(800, 245, 320);
            DraftIntro(800, 381, 1.08f);
            Text("你先选英雄，战斗时你先手", 800, 634, 21, Aqua, false);
            BattleButton(new(576, 747, 448, 82), "开 始 轮 抽", () => Start("pve"));
            return;
        }
        LineupSide(410, false);
        LineupSide(1190, true);

        var middle = new Vector2(800, 394);
        Glow(middle, 213, 207, Alpha(Gold, .23f));
        Diamond(middle, 54, Ink, Gold, 1.25f, .06f);
        Text("VS", middle.X, middle.Y, 31, Ivory);

        BattleButton(new(576, 747, 448, 82), "开 始 对 战", () =>
        {
            _deckIndex = _lineup!.Player;
            Start("pve");
        });
        string? preset = Presets.ElementAtOrDefault(_lineup!.Player);
        if (preset == "concentrated")
            Button(new(254, 758, 277, 60), "疾袭站位练习", () => StartPositionLesson(), size: 21);
        if (preset is "mixed" or "breakthrough")
            Button(new(254, 758, 277, 60), $"观看{DeckNames[_lineup.Player]}战例", () =>
            {
                try { Watch(preset == "mixed" ? Recording.Alliance(0) : Recording.Breakthrough(0), 0); }
                catch (InvalidDataException) { Notify("当前卡表无法播放这段战例"); }
            }, size: 21);
        if (_clock < _noticeUntil) Text(_notice, 800, 860, 19, Coral, false);
    }

    private int _lessonSlot = -1;
    private bool PositionLesson => _recording?.PositionCard != null;
    private bool PickingPosition => PositionLesson && _index == 0;

    private void StartPositionLesson()
    {
        try
        {
            var lesson = Recording.Positioning();
            Watch(lesson, 0);
            _selected = lesson.PositionCard!.Value;
            _lessonSlot = -1;
        }
        catch (InvalidDataException) { Notify("当前卡表无法开始站位练习"); }
    }

    private void CheckPosition()
    {
        if (PickingPosition)
        {
            if (_lessonSlot < 0) return;
            _recording = Recording.Positioning(_lessonSlot);
            _paused = false;
            NextStep();
        }
        else if (LastReplayFrame) StartPositionLesson();
        else NextStep();
    }

    private void PositionLessonControls()
    {
        CommandButton(TowerButton, "返回备战", Back);
        string label = !PickingPosition ? LastReplayFrame ? "再试一次" : "进入战斗" :
            _lessonSlot < 0 ? "请选择空格" : $"验证第 {_lessonSlot + 1} 格";
        CommandButton(PassButton, label, PrimaryAction, true, !Busy && (!PickingPosition || _lessonSlot >= 0), 23);
        if (PickingPosition) Hud("击杀幼狼，烈驹满血存活", 1426, 832, 17, Muted);
    }

    private void LineupSide(int x, bool opponent)
    {
        var picks = _lineup!;
        int? index = opponent ? picks.Opponent : picks.Player;
        Color accent = opponent ? Gold : Aqua;
        var box = new Rect2(x - 324, 160, 648, 534);
        Panel(box, Alpha(Ink, .93f), accent, 28, 1.5f);
        Panel(box.Grow(-6), default, Alpha(accent, .38f), 24);
        Glow(new(x, 330), 688, 530, Alpha(accent, .12f));
        Text(LineupTitle(opponent), x, 211, 30, accent);
        Rule(x, 245, 320);

        if (index is int selected)
        {
            var deck = _decks[selected];
            var heroes = DeckPortraits(deck);
            for (int i = 0; i < heroes.Length; i++)
            {
                var hero = heroes[i];
                var card = Center(new(x + (i - 1) * 194, 394), new(172, 241));
                PaintCard(hero, card, MenuHover(card));
                _hits.Add(new(card, () => _detail = hero, hero));
            }
            Text(deck.Name, x, 552, 29, Ivory, width: 396);
            string note = selected < Presets.Length ? DeckNotes[selected] : "已保存的牌组";
            Text($"{note}   ·   塔技能   {TowerInfo(deck.TowerSkill).Name}", x, 592, 19, Mist, false);
        }
        else
        {
            for (int i = -1; i <= 1; i++)
            {
                var card = Center(new(x + i * 194, 394), new(172, 241));
                CardBack(card);
                _hits.Add(new(card, () => PickDeck(true)));
            }
            Text("随机牌组", x, 552, 29, Ivory);
            int count = picks.RandomDecks.Length;
            Text(count > 0 ? $"从「我的牌组」中随机选择   ·   可用 {count} 套" : "没有可出战的自选牌组，将从预构筑中随机选择",
                x, 592, 19, Mist, false);
        }

        void Cycle(int delta)
        {
            int next = NextPlayableDeck(index ?? _decks.Count, delta, opponent);
            if (opponent) picks.Opponent = next == _decks.Count ? null : next;
            else picks.Player = next;
            _hits.Clear();
        }

        DeckArrow(x - 247, 563, -1, () => Cycle(-1));
        DeckArrow(x + 247, 563, 1, () => Cycle(1));
        MenuButtonFace(new(x - (opponent ? 207 : 123), 621, 246, 52), "选择牌组", MenuIcon.Cards, () => PickDeck(opponent));
        if (opponent)
            MenuButtonFace(new(x + 53, 621, 154, 52), "随机", MenuIcon.Shuffle, RandomizeOpponent, index == null);
    }
}
