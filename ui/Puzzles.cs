using Godot;

namespace Prismfront;

public partial class Front
{
    private const int PuzzleColumns = 5;
    private static readonly string[] PuzzleTiers = ["进阶", "困难", "专家", "大师"];
    private static readonly Color[] TierColors = [new("82e5d2"), new("97caff"), new("edbb78"), new("fe967d")];
    private PuzzleLevel[] _puzzles = [];
    private int _puzzleIndex;
    private bool PuzzleMode => _page is Page.Puzzles or Page.PuzzleLineup || _page == Page.Match && _mode == "puzzle";
    private bool HeroCatalogue => _puzzleIndex >= RankedProtocol.ClassicPuzzleCount;
    private bool AllSolved => _storyProgress.Puzzles == RankedProtocol.PuzzleMask;

    private void OpenPuzzles()
    {
        RefreshStoryProgress();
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
        _assembledPuzzle = null;
        _puzzleIndex = index;
        _hits.Clear();
        SetStoryScene(Level.Scene);
    }

    private void MovePuzzle(int delta)
    {
        int next = _puzzleIndex + delta;
        if (HeroCatalogue == (next >= RankedProtocol.ClassicPuzzleCount)) SelectPuzzle(next);
    }

    private void SwitchPuzzles(bool heroes)
    {
        if (heroes == HeroCatalogue) return;
        int first = heroes ? RankedProtocol.ClassicPuzzleCount : 0;
        int count = heroes ? RankedProtocol.HeroPuzzleCount : RankedProtocol.ClassicPuzzleCount;
        SelectPuzzle(Enumerable.Range(first, count).FirstOrDefault(i => !_storyProgress.Solved(i), first));
    }

    private static Rect2 PuzzleTile(int index)
    {
        int hero = index - RankedProtocol.ClassicPuzzleCount;
        return hero < 0
            ? Center(new(229 + index % PuzzleColumns * 151, 270 + index / PuzzleColumns * 155), new(135, 135))
            : new Rect2(55 + hero % 2 * 421, 202 + hero / 2 * 120, 402, 105);
    }

    private void DrawPuzzles()
    {
        var ink = Alpha(Ink, .95f);
        GradientBar(new(0, 0, 900, 900), ink, Alpha(Ink, .82f));
        GradientBar(new(900, 0, 296, 900), Alpha(Ink, .82f), Alpha(Ink, 0));
        GradientBar(new(0, 130, 1600, 240), Alpha(Ink, 0), Alpha(Ink, .48f), true);
        GradientBar(new(0, 370, 1600, 530), Alpha(Ink, .48f), ink, true);
        Button(new(54, 42, 148, 48), "‹  主菜单", Back, size: 20);
        Button(new(219, 42, 156, 48), "故事模式", OpenStory, size: 20);
        int classic = System.Numerics.BitOperations.PopCount((uint)_storyProgress.ClassicPuzzles);
        Button(new(427, 40, 214, 52), $"固定阵容   {classic} / {RankedProtocol.ClassicPuzzleCount}",
            () => SwitchPuzzles(false), !HeroCatalogue, size: 20);
        Button(new(655, 40, 222, 52), $"选将谜题   {_storyProgress.SolvedCount - classic} / {RankedProtocol.HeroPuzzleCount}",
            () => SwitchPuzzles(true), HeroCatalogue, size: 20);
        DrawStorySync();
        Text("谜题模式", 166, 147, 47, Ivory);
        if (_storyProgress.StoryComplete) Rule(477, 150, 332);
        else Hud("建议先通关故事模式，也可以直接挑战", 477, 150, 20, Gold);
        Text(AllSolved ? "全部解开" : $"已解   {_storyProgress.SolvedCount} / {_puzzles.Length}", 796, 147, 26, Aqua);
        if (HeroCatalogue) DrawHeroCatalogue();
        else DrawClassicCatalogue();
        Hud("方向键选题     ·     Tab 切换题组     ·     回车进入", 481, 852, 19, Mist);

        const int x = 1248;
        Glow(new(x, 499), 784, 461, Alpha(Shadow, .91f));
        string rank = HeroCatalogue ? "极难   ·   选将" : PuzzleTiers[_puzzleIndex / PuzzleColumns];
        bool solved = _storyProgress.Solved(_puzzleIndex);
        Text($"{LevelNumber}    /    {rank}" + (solved ? "    ·    已解" : ""), x, 322, 23, Ivory);
        Text(Level.Title, x, 394, 57, Ivory);
        Rule(x, 449, 353);
        var goal = Level.Puzzle.Targets;
        Text(goal.Main, x, 494, 27, Bright);
        Text(goal.Condition, x, 535, 23, Bright, false);
        var tower = TowerInfo(Level.Puzzle.Tower);
        Hud($"魔力 {Level.Puzzle.Mana}     ·     塔技能 {tower.Name}     ·     仅此一轮", x, 586, 20, Aqua);
        if (Level is HeroPuzzle hero)
        {
            for (int i = 0; i < hero.Positions.Length; ++i)
            {
                float cx = x + (i - 1) * 148;
                Diamond(new(cx, 663), 34, Ink, Gold, 1.1f, .1f);
                Figure(hero.Positions[i].Lane, cx, 662, 28, Ivory);
            }
            Hud("三个位置，每格四选一   ·   先看牌再选将", x, 735, 20, Bright);
        }
        else DrawParty(Level, x, 670, 172);
        Button(new(x - 145, 789, 290, 65), HeroCatalogue ? "查看敌阵与选将   ›" : solved ? "再次挑战" : "开始挑战   ›",
            StartPuzzle, true, size: 24);
        if (_storySaveFailed) Hud("本机进度保存失败，本次游戏仍可继续", x, 880, 17, Coral);
    }

    private void DrawClassicCatalogue()
    {
        for (int tier = 0; tier < PuzzleTiers.Length; ++tier)
        {
            float y = PuzzleTile(tier * PuzzleColumns).GetCenter().Y;
            var tint = TierColors[tier];
            Text(PuzzleTiers[tier], 93, y - 11, 26, tint);
            for (int j = 0; j <= tier; ++j)
                Diamond(new(93 + (j - tier / 2f) * 18, y + 23), 5, tint, tint, 1.38f);
        }
        for (int i = 0; i < RankedProtocol.ClassicPuzzleCount; ++i) DrawPuzzleTile(i);
    }

    private void DrawHeroCatalogue()
    {
        for (int i = RankedProtocol.ClassicPuzzleCount; i < _puzzles.Length; ++i)
        {
            int index = i;
            var level = (HeroPuzzle)_puzzles[i];
            var box = PuzzleTile(i);
            bool selected = i == _puzzleIndex, solved = _storyProgress.Solved(i), hover = MenuHover(box);
            var edge = selected ? Gold : hover ? Ivory : solved ? Aqua : SlateEdge;
            Panel(box, selected ? new("47331e") : new("0d2132"), edge, 13, selected ? 2.5f : 1);
            float x = box.Position.X, y = box.GetCenter().Y;
            Painting(_library.Get(level.Cover).Thumbnail, new(x + 6, y - 46, 92, 92), 9, selected || hover ? 1 : .8f);
            Diamond(new(x + 23, y - 29), 21, Ink, edge, 1, .08f);
            Figure(i + 1, x + 23, y - 29, 17, Ivory);
            Text(level.Title, x + 187, y - 17, 28, selected || hover ? Ivory : Bright);
            Hud(level.Brief, x + 121, y + 21, 18, Mist, 257, alignment: HorizontalAlignment.Left);
            if (solved) Hud("已解", x + 352, y - 16, 18, Aqua);
            else for (int j = 0; j < 5; ++j) Diamond(new(x + 311 + j * 15, y - 16), 5, edge, edge, 1.35f);
            if (selected) Spark(new(box.End.X, y), 8, Gold);
            _hits.Add(new(box, () => ChoosePuzzle(index)));
        }
    }

    private void ChoosePuzzle(int index)
    {
        if (_puzzleIndex == index) StartPuzzle();
        else SelectPuzzle(index);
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
        _hits.Add(new(box, () => ChoosePuzzle(index)));
    }
}
