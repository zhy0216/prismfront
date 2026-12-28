using Godot;

namespace Prismfront;

public partial class Front
{
    private const int PuzzleColumns = 5;
    private static readonly string[] PuzzleTiers = ["进阶", "困难", "专家", "大师"];
    private static readonly Color[] TierColors = [new("82e5d2"), new("97caff"), new("edbb78"), new("fe967d")];
    private PuzzleLevel[] _puzzles = [];
    private int _puzzleIndex;
    private bool PuzzleMode => _page == Page.Puzzles || _page == Page.Match && _mode == "puzzle";
    private bool AllSolved => _storyProgress.Puzzles == RankedProtocol.PuzzleMask;

    private void OpenPuzzles()
    {
        RefreshStoryProgress();
        if (!_storyProgress.Unlocked) { OpenStory(); return; }
        if (_puzzles.Length == 0) _puzzles = PuzzleLevel.LoadPuzzles();
        ShowPuzzles(NextUnsolved(-1));
    }

    private int NextUnsolved(int after)
    {
        for (int i = 1; i <= _puzzles.Length; ++i)
        {
            int index = (after + i) % _puzzles.Length;
            if (!_storyProgress.Solved(index)) return index;
        }
        return 0;
    }

    private void ShowPuzzles(int index)
    {
        Go(Page.Puzzles);
        RequestStorySync();
        SelectPuzzle(index);
    }

    private void SelectPuzzle(int index)
    {
        if (index < 0 || index >= _puzzles.Length) return;
        _puzzleIndex = index;
        _hits.Clear();
        SetStoryScene(Level.Scene);
    }

    private static Rect2 PuzzleTile(int index) =>
        Center(new(229 + index % PuzzleColumns * 151, 270 + index / PuzzleColumns * 155), new(135, 135));

    private void DrawPuzzles()
    {
        var ink = Alpha(Ink, .95f);
        GradientBar(new(0, 0, 900, 900), ink, Alpha(Ink, .82f));
        GradientBar(new(900, 0, 296, 900), Alpha(Ink, .82f), Alpha(Ink, 0));
        GradientBar(new(0, 130, 1600, 240), Alpha(Ink, 0), Alpha(Ink, .48f), true);
        GradientBar(new(0, 370, 1600, 530), Alpha(Ink, .48f), ink, true);
        Button(new(54, 42, 148, 48), "‹  主菜单", Back, size: 20);
        Button(new(219, 42, 156, 48), "故事模式", OpenStory, size: 20);
        DrawStorySync();
        Text("谜题模式", 166, 147, 47, Ivory);
        Rule(477, 150, 332);
        Text(AllSolved ? "全部解开" : $"已解   {_storyProgress.SolvedCount} / {_puzzles.Length}", 796, 147, 26, Aqua);
        for (int tier = 0; tier < PuzzleTiers.Length; ++tier)
        {
            float y = PuzzleTile(tier * PuzzleColumns).GetCenter().Y;
            var tint = TierColors[tier];
            Text(PuzzleTiers[tier], 93, y - 11, 26, tint);
            for (int j = 0; j <= tier; ++j)
                Diamond(new(93 + (j - tier / 2f) * 18, y + 23), 5, tint, tint, 1.38f);
        }
        for (int i = 0; i < _puzzles.Length; ++i) DrawPuzzleTile(i);
        Hud("方向键选题     ·     回车开始     ·     所有题目均可直接挑战", 481, 852, 19, Mist);

        const int x = 1248;
        Glow(new(x, 499), 784, 461, Alpha(Shadow, .91f));
        int rank = _puzzleIndex / PuzzleColumns;
        bool solved = _storyProgress.Solved(_puzzleIndex);
        Text($"{LevelNumber}    /    {PuzzleTiers[rank]}" + (solved ? "    ·    已解" : ""), x, 322, 23, Ivory);
        Text(Level.Title, x, 394, 57, Ivory);
        Rule(x, 449, 353);
        var goal = Level.Puzzle.Targets;
        Text(goal.Main, x, 494, 27, Bright);
        Text(goal.Condition, x, 535, 23, Bright, false);
        var tower = TowerInfo(Level.Puzzle.Tower);
        Hud($"魔力 {Level.Puzzle.Mana}     ·     塔技能 {tower.Name}     ·     仅此一轮", x, 586, 20, Aqua);
        DrawParty(Level, x, 670, 172);
        Button(new(x - 145, 789, 290, 65), solved ? "再次挑战" : "开始挑战   ›", StartPuzzle, true, size: 24);
        if (_storySaveFailed) Hud("本机进度保存失败，本次游戏仍可继续", x, 880, 17, Coral);
    }

    private void DrawPuzzleTile(int index)
    {
        var level = _puzzles[index];
        var box = PuzzleTile(index);
        bool selected = index == _puzzleIndex, hover = MenuHover(box), solved = _storyProgress.Solved(index);
        var edge = selected ? Gold : hover ? Ivory : solved ? Aqua : SlateEdge;
        if (selected || hover) Glow(box.GetCenter(), 234, 234, Alpha(edge, .28f));
        Panel(box, selected ? new("43331f") : new("0c2132"), edge, 13, selected ? 2.5f : 1.3f);
        var art = _library.Get(level.Puzzle.Hand[0]).Thumbnail;
        var picture = box.Grow(-5);
        Painting(art, picture, 10, selected || hover ? 1 : .78f);
        float x = box.GetCenter().X, y = box.GetCenter().Y;
        GradientBar(new(x - 62, y - 6, 124, 56), Alpha(Ink, 0), Ink, true);
        Panel(new(x - 62, y + 34, 124, 28), Ink, default, 9);
        Text(level.Title, x, y + 42, 22, selected || hover ? Ivory : Bright, width: 119);
        var number = box.Position + new Vector2(20, 20);
        Diamond(number, 20, Ink, edge, 1, .08f);
        Hud($"{index + 1:00}", number.X, number.Y, 16, Ivory, bold: true);
        if (solved)
        {
            var check = new Vector2(x + 46, y - 46);
            Diamond(check, 19, new("07534f"), Aqua, 1, .1f);
            DrawPolyline([check + new Vector2(-8, 0), check + new Vector2(-2, 6), check + new Vector2(9, -6)], Ivory, 3, true);
        }
        if (selected) Spark(new(x, box.End.Y), 7, Gold);
        _hits.Add(new(box, () =>
        {
            if (_puzzleIndex == index) StartPuzzle();
            else SelectPuzzle(index);
        }));
    }
}
