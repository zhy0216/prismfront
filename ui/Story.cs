using Godot;

namespace Prismfront;

public partial class Front
{
    private const string StoryTitle = "第四十八个名字";
    // The web text driver may treat a whole Chinese sentence as a single word.
    private const TextServer.LineBreakFlag StoryBreaks = TextServer.LineBreakFlag.Mandatory |
        TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive |
        TextServer.LineBreakFlag.TrimStartEdgeSpaces | TextServer.LineBreakFlag.TrimEndEdgeSpaces;
    private StoryChapter[] _chapters = [];
    private int _chapterIndex, _lineIndex;
    private bool _outro;
    private float _lineStarted;
    private StoryChapter Chapter => _chapters[_chapterIndex];
    private StoryLine[] Lines => _outro ? Chapter.Outro : Chapter.Intro;
    private bool LastChapter => _chapterIndex + 1 == _chapters.Length;
    private bool StoryBattle => _page == Page.Match && _session.Story != null;
    private PuzzleLevel Level => PuzzleMode ? _assembledPuzzle ?? _puzzles[_puzzleIndex] : Chapter;
    private string LevelNumber => PuzzleMode ? $"第 {_puzzleIndex + 1:00} 题" : $"第 {_chapterIndex + 1:00} 关";

    private void OpenStory()
    {
        if (_chapters.Length == 0) _chapters = StoryChapter.Load();
        RefreshStoryProgress();
        _chapterIndex = Math.Min(_storyProgress.Cleared, _chapters.Length - 1);
        ShowChapters();
    }

    private void ShowChapters()
    {
        Go(Page.Story);
        RequestStorySync();
        SelectChapter(_chapterIndex);
    }

    private void ReturnToLevels()
    {
        if (PuzzleMode) ShowPuzzles(_puzzleIndex);
        else ShowChapters();
    }

    private void SelectChapter(int index)
    {
        if (index < 0 || index >= _chapters.Length || index > _storyProgress.Cleared) return;
        _chapterIndex = index;
        _hits.Clear();
        SetStoryScene(Chapter.Scene);
    }

    private void ReadChapter(bool outro = false)
    {
        Go(Page.Dialogue);
        _outro = outro;
        ShowLine(0);
    }

    private void ShowLine(int index)
    {
        _lineIndex = index;
        _lineStarted = _clock;
        _hits.Clear();
        SetStoryScene(Lines[index].Scene ?? Chapter.Scene);
    }

    private void NextLine()
    {
        if (_lineIndex + 1 < Lines.Length) ShowLine(_lineIndex + 1);
        else EndDialogue();
    }

    private void EndDialogue()
    {
        if (!_outro) StartPuzzle();
        else if (LastChapter) ShowChapters();
        else
        {
            _chapterIndex++;
            ReadChapter();
        }
    }

    private bool HandleStoryKey(Key key)
    {
        if (_page == Page.Dialogue)
        {
            if (key is Key.Space or Key.Enter or Key.Right) NextLine();
            else if (key == Key.Left && _lineIndex > 0) ShowLine(_lineIndex - 1);
            else return false;
        }
        else if (_page == Page.Puzzles)
        {
            if (key is Key.Enter or Key.Space) StartPuzzle();
            else if (key == Key.Tab) SwitchPuzzles(!HeroCatalogue);
            else if (key == Key.Left) MovePuzzle(-1);
            else if (key == Key.Right) MovePuzzle(1);
            else if (key == Key.Up) MovePuzzle(HeroCatalogue ? -2 : -PuzzleColumns);
            else if (key == Key.Down) MovePuzzle(HeroCatalogue ? 2 : PuzzleColumns);
            else return false;
        }
        else if (_page == Page.PuzzleLineup)
        {
            if (!HandlePuzzleLineupKey(key)) return false;
        }
        else if (_page == Page.Story)
        {
            if (key is Key.Space or Key.Enter) ReadChapter();
            else if (key is Key.Up or Key.Left) SelectChapter(_chapterIndex - 1);
            else if (key is Key.Down or Key.Right) SelectChapter(_chapterIndex + 1);
            else return false;
        }
        else if (StoryBattle && !BattleModal && !_drag && !Busy && _pending.Count == 0)
        {
            if (View["winner"] != null && key is (Key.Enter or Key.Space))
            {
                if ((int)View["winner"]! == 0) ContinueLevel();
                else UndoStory();
            }
            else if (key == Key.Z && _session.Story!.CanUndo && !Choosing && (int?)View["winner"] != 0) UndoStory();
            else if (key == Key.H && Active) OpenStoryHint();
            else return false;
        }
        else return false;
        _audio.Play(Sound.Click);
        return true;
    }

    private void DrawChapters()
    {
        var ink = Alpha(Ink, .97f);
        GradientBar(new(0, 0, 465, 900), ink, Alpha(Ink, .89f));
        GradientBar(new(465, 0, 278, 900), Alpha(Ink, .89f), Alpha(Ink, 0));
        GradientBar(new(0, 325, 1600, 560), Alpha(Ink, 0), ink, true);
        DrawRect(new(0, 885, 1600, 15), ink);

        Button(new(54, 42, 148, 48), "‹  主菜单", Back, size: 20);
        Text($"已完成   {_storyProgress.Cleared} / {_chapters.Length}", 372, 66, 20, Aqua, false);
        if (_storyProgress.Unlocked)
            Button(new(511, 38, 282, 56), $"谜题模式   {_storyProgress.SolvedCount} / {RankedProtocol.PuzzleCount}   ›",
                OpenPuzzles, true, size: 21);
        else
        {
            Panel(new(511, 42, 282, 48), Alpha(Ink, .84f), SlateEdge, 10);
            ChapterLock(new(538, 65));
            Hud($"通关解锁谜题模式 · {RankedProtocol.PuzzleCount} 题", 666, 66, 18, Bright);
        }
        DrawStorySync();
        Text(StoryTitle, 262, 154, 46, Ivory);
        Rule(262, 206, 368);
        for (int i = 0; i < _chapters.Length; ++i)
        {
            int index = i;
            int y = 263 + i * 62;
            var row = new Rect2(51, y - 27, 410, 54);
            bool selected = i == _chapterIndex, done = i < _storyProgress.Cleared, locked = i > _storyProgress.Cleared;
            bool hover = !locked && MenuHover(row);
            var color = selected || hover ? Ivory : locked ? new Color("8295a3") : Gold;
            if (selected || hover)
            {
                Panel(row, selected ? new("103945") : Alpha(Mist, .09f), selected ? Gold : SlateEdge, 11);
                if (selected) DrawMenuIcon(MenuIcon.Book, new(424, y), 26, Gold);
            }
            if (i > 0) DrawLine(new(89, y - 44), new(89, y - 18), Alpha(done || !locked ? Gold : Slate, .55f));
            Diamond(new(89, y), 18, done ? new("0e726e") : Ink, done ? Aqua : color, 1.06f, .08f);
            Figure(i + 1, 89, y, 17, done ? Ivory : color);
            Hud(_chapters[i].Title, 139, y, 23, color, 216, selected, HorizontalAlignment.Left);
            if (locked) ChapterLock(new(424, y));
            else
            {
                if (!selected && done) DrawPolyline([new(416, y), new(422, y + 6), new(432, y - 6)], Aqua, 2.5f, true);
                if (!selected && !done) Hud("继续", 412, y, 17, Aqua);
                _hits.Add(new(row, () =>
                {
                    if (index == _chapterIndex) ReadChapter();
                    else SelectChapter(index);
                }));
            }
        }

        const int x = 1030;
        string place = $"第 {_chapterIndex + 1:00} 关     /     {Chapter.Place}";
        Glow(new(x, 519), 1060, 328, Alpha(Shadow, .72f));
        Text(place, x, 455, 23, Ivory);
        Text(Chapter.Title, x, 522, 62, Ivory);
        Text(Chapter.Lead, x, 593, 24, Bright, false, 905);
        DrawParty(Chapter, x, 674, 207);
        bool replay = _chapterIndex < _storyProgress.Cleared;
        int left = replay ? 688 : 789;
        Button(new(left, 794, 246, 62), replay ? "重温故事" : "进入故事", () => ReadChapter(), true, size: 24);
        Button(new(left + 267, 794, 216, 62), "直接解谜", StartPuzzle);
        if (replay) Button(new(left + 504, 794, 180, 62), "看尾声", () => ReadChapter(true));
        if (_storySaveFailed) Hud("本机进度保存失败，本次游戏仍可继续", x, 881, 17, Coral);
    }

    private void DrawParty(PuzzleLevel level, int x, int y, int spacing)
    {
        var party = level.Heroes;
        for (int i = 0; i < party.Length; ++i)
        {
            var hero = _library.Get(party[i]);
            var center = new Vector2(x + (i - (party.Length - 1) / 2f) * spacing, y);
            var box = Center(center, new(92, 92));
            bool hover = MenuHover(box);
            StoryPortrait(hero.Thumbnail, box, hover ? Ivory : hero.Tint);
            Text(hero.Name, center.X, y + 74, 20, hover ? Ivory : Bright);
            _hits.Add(new(box, () => _detail = hero, hero));
        }
    }

    private void ChapterLock(Vector2 p)
    {
        DrawArc(p - new Vector2(0, 1), 6, Mathf.Pi, Mathf.Tau, 16, Slate, 2, true);
        Panel(Center(p + new Vector2(0, 5), new(18, 13)), Slate, default, 2);
        DrawCircle(p + new Vector2(0, 5), 2, Ink);
    }

    private void DrawDialogue()
    {
        var line = Lines[_lineIndex];
        bool last = _lineIndex + 1 == Lines.Length;
        bool ending = _outro && LastChapter && last;
        _hits.Add(new(ScreenRect, NextLine));
        GradientBar(new(0, 0, 1600, 172), Alpha(Shadow, .86f), Alpha(Shadow, 0), true);
        GradientBar(new(0, 405, 1600, 264), Alpha(Shadow, 0), Alpha(Shadow, .9f), true);
        GradientBar(new(0, 669, 1600, 231), Alpha(Shadow, .9f), Ink, true);
        Button(new(54, 42, 148, 48), "‹  选关", ShowChapters, size: 20);
        string place = line.Scene == "dawn" ? _chapters[0].Place : Chapter.Place;
        Text($"第 {_chapterIndex + 1:00} 关   ·   {Chapter.Title}   /   {place}", 800, 63, 24, Ivory);
        if (!last) Button(new(1360, 42, 186, 48), _outro ? "跳过尾声  ›" : "跳过对话  ›", EndDialogue, size: 20);

        float reveal = Ease((_clock - _lineStarted) / .23f);
        float y = 680 + 10 * (1 - reveal);
        string name = line.Speaker;
        bool narrator = name.Length == 0;
        Color tint = Gold;
        if (!narrator)
        {
            var portrait = SpeakerArt(name);
            if (_library.Heroes.TryGetValue(name, out var profile))
            {
                name = profile.Hero.Name;
                tint = profile.Hero.Tint.Lerp(Ivory, .4f);
            }
            StoryPortrait(portrait, Center(new(227, y + 22), new(214, 214)), tint);
        }
        int left = narrator ? 151 : 395;
        string heading = narrator ? ending ? "灰路第九驿   ·   四十八人过桥   ·   灯还亮着" : place : name;
        var position = new Vector2(left, y - 42);
        DrawString(_serif, position, heading, fontSize: 31, modulate: tint);
        GradientBar(new(left, y - 17, 1070, 1.5f), tint, Alpha(tint, 0));
        Diamond(new(left - 18, y - 17), 4, tint, Ivory, 1.5f);
        DrawMultilineString(_sans, new(left, y + 32), line.Text, HorizontalAlignment.Left, 1450 - left, 29, 3, Bright, StoryBreaks);
        string stage = _outro ? "尾声" : "序幕";
        Hud($"{stage}     {_lineIndex + 1} / {Lines.Length}", left, 833, 19, Mist, 205, alignment: HorizontalAlignment.Left);
        if (_lineIndex > 0) Button(new(1040, 805, 153, 56), "‹  上一句", () => ShowLine(_lineIndex - 1), size: 20);
        string next = !last ? "下一句  ›" : !_outro ? "开始解谜" : ending ? "全篇完  ·  选关" : "前往下一关  ›";
        if (ending && _storyProgress.Unlocked)
            Button(new(796, 805, 222, 56), "谜题模式  ›", OpenPuzzles, size: 21);
        Button(new(1217, 805, 236, 56), next, NextLine, true);
    }
}
