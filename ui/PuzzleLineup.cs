using Godot;

namespace Prismfront;

public partial class Front
{
    private PuzzleLevel? _assembledPuzzle;
    private int[] _puzzlePicks = [];
    private int _pickColumn, _lineupHint;
    private GameMatch _lineupPreview = null!;
    private Entity? _detailPreview;
    private readonly Dictionary<string, Entity> _candidateUnits = [];
    private HeroPuzzle Challenge => (HeroPuzzle)_puzzles[_puzzleIndex];
    private bool LineupReady => _puzzlePicks.All(i => i >= 0);
    private string ReferenceHeroes => "参考阵容    " + string.Join("   ·   ", Challenge.Positions.Select(p =>
        $"第 {p.Lane} 格 {_library.Get(p.Offers[p.Suggested - 1].Hero).Name}"));

    private void OpenPuzzleLineup(bool keep = false)
    {
        _assembledPuzzle = null;
        Go(Page.PuzzleLineup);
        if (!keep) _puzzlePicks = Enumerable.Repeat(-1, Challenge.Positions.Length).ToArray();
        _pickColumn = _lineupHint = 0;
        PreviewLineup();
    }

    private void ReselectPuzzleHeroes() => OpenPuzzleLineup(keep: true);

    private static string StartingStats(Entity unit) =>
        $"开局    攻击 {unit.Attack}    护甲 {unit.ArmorLeft}    生命 {unit.CurrentHealth}/{unit.MaxHealth}" +
        (unit.IsStunned ? "    晕眩" : "");

    private void PreviewLineup()
    {
        // Use the actual starting stats, including the wounded tiger's extra
        // attack, adjacent armor and any other effects of the current picks.
        GameMatch Board(int[] picks) => new(Challenge.Puzzle with { Allies = Challenge.Formation(picks) });
        _lineupPreview = Board(_puzzlePicks);
        _candidateUnits.Clear();
        for (int column = 0; column < Challenge.Positions.Length; ++column)
        {
            var position = Challenge.Positions[column];
            int[] picks = [.. _puzzlePicks];
            for (int i = 0; i < position.Offers.Length; ++i)
            {
                picks[column] = i;
                var game = Board(picks);
                _candidateUnits[position.Offers[i].Hero] = game.Entities[game.Slots[0][position.Lane - 1]!.Value];
            }
        }
        _hits.Clear();
        _popover = null;
        _hoverTime = 0;
    }

    private void PickPuzzleHero(int column, int option)
    {
        _puzzlePicks[column] = _puzzlePicks[column] == option ? -1 : option;
        _pickColumn = column;
        if (!LineupReady)
            while (_puzzlePicks[_pickColumn] >= 0) _pickColumn = (_pickColumn + 1) % _puzzlePicks.Length;
        PreviewLineup();
    }

    private void SetLineupHint(int stage)
    {
        _lineupHint = stage;
        _hits.Clear();
        _pressed = null;
        _popover = null;
    }

    private void CloseLineupHint() => SetLineupHint(0);

    private bool HandlePuzzleLineupKey(Key key)
    {
        if (_lineupHint > 0)
        {
            if (key == Key.H) CloseLineupHint();
            else return false;
        }
        else if (key == Key.H) SetLineupHint(1);
        else if (key == Key.Left) _pickColumn = Math.Max(0, _pickColumn - 1);
        else if (key == Key.Right) _pickColumn = Math.Min(_puzzlePicks.Length - 1, _pickColumn + 1);
        else if (key is >= Key.Key1 and <= Key.Key4) PickPuzzleHero(_pickColumn, (int)(key - Key.Key1));
        else if (key is Key.Enter or Key.Space && LineupReady) StartPuzzle();
        else return false;
        return true;
    }

    private static Rect2 OfferBox(int column, int row) => new(39 + column * 512, 308 + row * 119, 498, 111);
    private static readonly Rect2 LineupStart = new(1280, 805, 274, 62);

    private void DrawPuzzleLineup()
    {
        var puzzle = Challenge.Puzzle;
        DrawRect(ScreenRect, Alpha(Ink, .82f));
        GradientBar(new(0, 0, 1600, 271), Alpha(Ink, .86f), Alpha(Ink, 0), true);
        Button(new(40, 33, 137, 52), "‹  选题", Back, size: 21);
        Hud($"{LevelNumber}   ·   极难", 322, 35, 18, Gold);
        Text(Challenge.Title, 322, 74, 34, Ivory);
        var goal = puzzle.Targets;
        Text(goal.Main, 758, 40, 26, Ivory);
        Hud(goal.Condition, 758, 79, 21, Bright);
        var tower = TowerInfo(puzzle.Tower);
        Hud($"基地 {puzzle.Health} 血     ·     魔力 {puzzle.Mana}     ·     {tower.Name} {GameMatch.TowerCosts[puzzle.Tower]} 魔力",
            1323, 40, 21, Aqua);
        Hud(tower.Description, 1323, 79, 18, Mist, 460);
        DrawLineupBoard();

        for (int i = 0; i < Challenge.Positions.Length; ++i)
        {
            var position = Challenge.Positions[i];
            float x = OfferBox(i, 0).GetCenter().X;
            bool focus = _pickColumn == i;
            Color tint = focus ? Gold : _puzzlePicks[i] >= 0 ? Aqua : Bright;
            GradientBar(new(x - 240, 261, 480, 40), Alpha(tint, .13f), Alpha(tint, .01f));
            string status = position.Health is int hp ? $"   ·   剩 {hp} 血" : "";
            if (position.Stunned) status += "   ·   晕眩";
            Text($"第 {position.Lane} 格{status}", x, 280, 23, status == "" ? tint : Coral);
            if (focus) Spark(new(x - 218, 280), 6, Gold);
            if (_puzzlePicks[i] >= 0) Hud("已选", x + 207, 280, 17, Aqua);
            for (int j = 0; j < position.Offers.Length; ++j) DrawPuzzleOffer(i, j);
        }

        Hud("每列点一位英雄的头像。点卡牌或「技能」可查看详情。", 51, 819, 21, Bright, alignment: HorizontalAlignment.Left);
        Hud("左右键切换站位     ·     数字 1 到 4 选将     ·     回车开始", 51, 856, 18, Mist, alignment: HorizontalAlignment.Left);
        int count = _puzzlePicks.Count(p => p >= 0);
        Hud($"已选   {count} / {_puzzlePicks.Length}", 867, 836, 23, LineupReady ? Aqua : Mist);
        Button(new(1036, 807, 213, 58), "选将提示   H", () => SetLineupHint(1), size: 21);
        Button(LineupStart, "开始挑战   ›", StartPuzzle, true, LineupReady, 24);
        if (_lineupHint > 0) DrawLineupHint();
    }

    private void DrawLineupBoard()
    {
        Hud("敌军", 70, 158, 20, Foe, bold: true);
        Hud("我方", 70, 222, 20, Aqua, bold: true);
        for (int i = 0; i < 7; ++i)
        {
            float x = 111 + i * 208;
            var enemy = new Rect2(x, 118, 201, 76);
            var ally = new Rect2(x, 200, 201, 45);
            int lane = i + 1;
            int column = Array.FindIndex(Challenge.Positions, p => p.Lane == lane);
            bool post = column >= 0;
            Panel(enemy, Alpha(Ink, .85f), Alpha(Foe, .4f), 8);
            Panel(ally, post ? new("103443") : Alpha(Ink, .72f),
                column == _pickColumn ? Gold : post ? Aqua : SlateEdge, 7);
            if (_lineupPreview.Slots[1][i] is int id)
            {
                var unit = _lineupPreview.Entities[id];
                var card = _library.Get(unit.CardId);
                Painting(card.Thumbnail, new(x + 6, 124, 64, 64), 6);
                Hud(card.Name, x + 135, 140, 19, Bright, 119);
                LineupStats(unit, x + 135, 171);
                _hits.Add(new(enemy, () => _detail = card, card, Preview: unit));
            }
            else Hud("空格", x + 100, 156, 18, Slate);
            Diamond(new(x + 24, 222), 15, Ink, post ? Gold : SlateEdge, 1.08f);
            Figure(lane, x + 24, 222, 16, post ? Gold : Slate);
            if (_lineupPreview.Slots[0][i] is int friend)
            {
                var unit = _lineupPreview.Entities[friend];
                var card = _library.Get(unit.CardId);
                Painting(card.Thumbnail, new(x + 47, 205, 35, 35), 5);
                if (post) Hud(card.Name, x + 141, 222, 18, Aqua, 107);
                else
                {
                    Hud(card.Name, x + 141, 211, 17, Bright, 107);
                    LineupStats(unit, x + 141, 233);
                }
                _hits.Add(new(ally, () => _detail = card, card, Preview: unit));
            }
            else if (post)
            {
                Hud("待选英雄", x + 115, 222, 18, Gold);
                _hits.Add(new(ally, () => _pickColumn = column));
            }
            else Hud("空格", x + 115, 222, 17, Slate);
        }
    }

    private void LineupStats(Entity unit, float x, float y)
    {
        Icon(Glyph.Sword, new(x - 47, y), 16);
        Figure(unit.Attack, x - 29, y, 16, Ivory);
        Icon(Glyph.Shield, new(x - 11, y), 16);
        Figure(unit.ArmorLeft, x + 5, y, 16, Bright);
        Icon(Glyph.Heart, new(x + 24, y), 16);
        Figure(unit.CurrentHealth, x + 45, y, 16, unit.Damage > 0 ? Coral : Bright);
    }

    private void DrawPuzzleOffer(int column, int row)
    {
        var position = Challenge.Positions[column];
        var offer = position.Offers[row];
        var hero = _library.Get(offer.Hero);
        var box = OfferBox(column, row);
        float x = box.Position.X, y = box.GetCenter().Y;
        bool selected = _puzzlePicks[column] == row, hover = _lineupHint == 0 && MenuHover(box);
        var edge = selected ? Aqua : hover ? Ivory : SlateEdge;
        if (selected) Glow(box.GetCenter(), 641, 170, Alpha(Aqua, .22f));
        Panel(box, selected ? new("104245") : hover ? new("1c3548") : new("0e2030"), edge, 10, selected ? 2 : 1);
        var unit = _candidateUnits[hero.Id];
        _hits.Add(new(box, () => PickPuzzleHero(column, row), hero, Preview: unit));
        Painting(hero.Thumbnail, new(x + 10, y - 42, 84, 84), 9, selected || hover ? 1.1f : 1);
        Diamond(new(x + 21, y - 31), 15, Ink, selected ? Aqua : hero.Tint, 1.08f);
        Figure(row + 1, x + 21, y - 31, 15, Bright);
        if (selected)
        {
            var check = new Vector2(x + 80, y + 30);
            Diamond(check, 17, new("06544c"), Aqua);
            DrawPolyline([check + new Vector2(-7, 0), check + new Vector2(-2, 5), check + new Vector2(8, -6)], Ivory, 3, true);
        }
        Text(hero.Name, x + 160, y - 30, 20, hero.Tint, width: 116);
        LineupStats(unit, x + 160, y);
        var skill = Center(new(x + 160, y + 32), new(110, 31));
        Panel(skill, Alpha(hero.Tint, .07f), Alpha(hero.Tint, .48f), 6);
        Hud("技能", x + 160, y + 32, 16, Bright);
        _hits.Add(new(skill, () => _detail = hero, hero, Preview: unit));
        DrawLine(new(x + 226, y - 44), new(x + 226, y + 44), SlateEdge);

        int count = offer.Hand.Length + (offer.Deck?.Length ?? 0);
        float step = Math.Min(86, 264f / count);
        for (int j = 0; j < count; ++j)
        {
            int draw = j - offer.Hand.Length;
            var card = _library.Get(draw < 0 ? offer.Hand[j] : offer.Deck![draw]);
            float cx = x + 362 + (j - (count - 1) / 2f) * step;
            var item = Center(new(cx, y), new(step - 2, 102));
            var tint = draw < 0 ? Mist : Gold;
            if (_lineupHint == 0 && MenuHover(item)) Panel(item, Alpha(tint, .12f), tint, 7);
            Hud(draw < 0 ? "起手" : $"第{position.Draws![draw]}抽", cx, y - 39, 15, tint);
            Painting(card.Thumbnail, Center(new(cx, y - 1), new(50, 50)), 6);
            Diamond(new(cx - 20, y - 17), 12, Ink, Cyan, 1.1f);
            Figure(card.Cost, cx - 20, y - 17, 14, Cyan);
            Hud(card.Name, cx, y + 37, 16, Bright, step - 7);
            _hits.Add(new(item, () => _detail = card, card));
        }
    }

    private void DrawLineupHint()
    {
        bool show = _lineupHint == 2;
        BattleDialog(new(355, 245, 890, 410), show ? "一种可行的阵容" : "选将思路", CloseLineupHint);
        DrawMultilineString(_sans, new(416, 375), Challenge.Clue, HorizontalAlignment.Left, 768, 23, 3, Bright, StoryBreaks);
        if (show) Hud(ReferenceHeroes, 800, 493, 22, Gold, 802);
        else Hud("下一条会展示一种阵容，出牌步骤留在战斗提示里。", 800, 493, 19, Muted);
        CommandButton(new(530, 560, 254, 58), show ? "选用这套阵容" : "查看参考阵容", () =>
        {
            if (!show) SetLineupHint(2);
            else
            {
                _puzzlePicks = Challenge.SuggestedPicks;
                CloseLineupHint();
                PreviewLineup();
            }
        });
        CommandButton(new(816, 560, 254, 58), "继续选将", CloseLineupHint, true, size: 22);
    }
}
