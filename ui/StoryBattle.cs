using Godot;

namespace Prismfront;

public partial class Front
{
    private readonly Stack<int> _storyHistory = [];
    private int _storyHint;

    private void StartPuzzle()
    {
        if (Level is HeroPuzzle challenge)
        {
            if (_page != Page.PuzzleLineup) { OpenPuzzleLineup(); return; }
            if (!LineupReady || _lineupHint != 0) return;
            _assembledPuzzle = challenge.Assemble(_puzzlePicks);
        }
        ClearBoard();
        _mode = PuzzleMode ? "puzzle" : "story";
        _confirm = false;
        _storyHistory.Clear();
        _previewOn = true;
        SetStoryScene(Level.Scene);
        _session.StartStory(Level.Puzzle);
    }

    private void ContinueLevel()
    {
        if (!PuzzleMode) ReadChapter(true);
        else if (AllSolved) ReturnToLevels();
        else
        {
            SelectPuzzle(NextUnsolved(_puzzleIndex));
            StartPuzzle();
        }
    }

    private void UndoStory()
    {
        if (_session.Story is not { CanUndo: true } || Busy || _pending.Count > 0) return;
        int keep = _storyHistory.Pop();
        _history.RemoveRange(keep, _history.Count - keep);
        _historyTop = LastHistoryPage;
        _confirm = false;
        _battlePanel = BattlePanel.None;
        _session.UndoStory();
    }

    private void StoryBattleHeader()
    {
        Hud(LevelNumber, 180, 32, 19, Gold);
        var goal = Level.Puzzle.Targets;
        Hud(goal.Main, 480, 42, 21, Ivory, 326, true);
        Hud(goal.Condition, 480, 73, 19, Bright, 326);
        bool ready = !Busy && _pending.Count == 0 && !BattleModal && View["winner"] == null;
        CommandButton(new(954, 36, 92, 46), "撤销", UndoStory, enabled: ready && !Choosing && _session.Story!.CanUndo);
        CommandButton(new(1056, 36, 92, 46), "重试", StartPuzzle, enabled: ready);
        CommandButton(new(1158, 36, 90, 46), "提示", OpenStoryHint, enabled: ready);

        if (Busy || MyPrompt || Choosing || View["winner"] != null) return;
        string tip = Level.Tip ?? (HasPuzzleDeck ? "按 D 查看固定抽牌顺序" : "右键查看卡牌详情");
        if (Level.Heroes.Contains("PF1_HERO_DRUMMER"))
            tip = (int?)View["consecutivePasses"] == 0 ? "立即结算将由我方先让过" : "对手已让过，鼓姬可击鼓";
        Hud(tip, 180, 635, 18, Cyan, 275);
        Hud(_assembledPuzzle != null ? "Z 撤销    H 提示    Esc 暂停换将" : "Z  撤销一步      H  查看提示", 180, 668, 16, Muted, 275);
    }

    private void OpenStoryHint()
    {
        _storyHint = 0;
        OpenBattlePanel(BattlePanel.StoryHint);
    }

    private void DrawStoryHint()
    {
        int left = Level.Hints.Length - _storyHint - 1;
        bool more = left > 0;
        string stage = !more ? "一种解法" : _storyHint == 0 ? "思路" : "关键一步";
        bool lineup = _assembledPuzzle != null && _storyHint > 0;
        BattleDialog(new(355, 245, 890, 410), $"{Level.Title}   ·   {stage}", Back);
        if (lineup) Hud(ReferenceHeroes, 800, 351, 21, Gold, 825);
        else Hud(Level.Puzzle.Objective, 800, 351, 22, Ivory, 795);
        DrawMultilineString(_sans, new(426, 416), Level.Hints[_storyHint], HorizontalAlignment.Left, 748, 24, 4, Bright, StoryBreaks);
        if (more) CommandButton(new(530, 560, 254, 58), left == 1 ? "查看一种解法" : "再看一条提示", () =>
        {
            _storyHint++;
            _hits.Clear();
        });
        if (lineup && !more) CommandButton(new(530, 560, 254, 58), "重新选将", ReselectPuzzleHeroes);
        CommandButton(new(more || lineup ? 816 : 673, 560, 254, 58), "返回战场", Back, true, size: 22);
    }

    private void StoryResult()
    {
        bool pause = View["winner"] == null;
        bool won = (int?)View["winner"] == 0;
        bool complete = PuzzleMode && won && AllSolved;
        string title = pause ? "暂停" : !won ? "再试一次" : complete ? "全部解开" : PuzzleMode ? "解开了" : "过关";
        string caption = pause ? Level.Puzzle.Objective : !won ? _session.Story!.Failure! :
            PuzzleMode ? PuzzleWinCaption() : LastChapter ? $"桥灯亮了。谜题模式已解锁，共 {RankedProtocol.PuzzleCount} 题。"
            : $"下一关已解锁   ·   {_chapters[_chapterIndex + 1].Title}";
        _hits.Clear();
        DrawRect(ScreenRect, new("04080ec4"));
        var box = new Rect2(356, 249, 888, 402);
        DrawStyleBox(_cardShadow, box);
        Plate(box, new("102234"), won ? Gold : SlateEdge);
        Hud($"{LevelNumber}    /    {Level.Title}", 800, 307, 21, Muted);
        Text(title, 800, 376, 48, won ? Ivory : Cyan);
        Rule(800, 427, 400);
        Hud(caption, 800, 473, 24, Bright, 812);
        if (won && _storySaveFailed) Hud("本机进度保存失败，本次游戏仍可继续", 800, 512, 17, Coral);
        else if (won) Hud(StorySyncStatus, 800, 512, 17, _storySyncError == "" ? Aqua : Coral, 780);
        bool lineup = _assembledPuzzle != null && PuzzleMode;
        Rect2 ActionBox(int index) => lineup ? new(382 + index * 213, 550, 197, 60) : new(424 + index * 260, 550, 232, 60);
        if (complete) CommandButton(ActionBox(0), "主菜单", () => Go(Page.Home));
        else CommandButton(ActionBox(0), PuzzleMode ? "返回选题" : "返回选关", ReturnToLevels);
        if (lineup) CommandButton(ActionBox(1), "重新选将", ReselectPuzzleHeroes);
        CommandButton(ActionBox(lineup ? 2 : 1), lineup ? "原阵重试" : "重新开始", StartPuzzle);
        var proceed = ActionBox(lineup ? 3 : 2);
        if (pause)
        {
            CommandButton(proceed, "继续解谜", Back, true, size: 22);
            AudioControls(800, 712);
        }
        else if (won) CommandButton(proceed, complete ? "返回选题" : PuzzleMode ? "下一题  ›" : "继续故事  ›",
            ContinueLevel, true, size: 22);
        else CommandButton(proceed, "撤销最后一步", UndoStory, true, size: 22);
    }

    private string PuzzleWinCaption()
    {
        if (AllSolved) return $"已解开全部 {_puzzles.Length} 道谜题，随时可以回来试试别的解法。";
        int next = NextUnsolved(_puzzleIndex);
        return $"已解 {_storyProgress.SolvedCount} / {_puzzles.Length}     ·     下一题   {next + 1:00}   {_puzzles[next].Title}";
    }
}
