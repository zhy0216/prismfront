using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static IEnumerable<string> VerifyPuzzles(CardLibrary cards)
    {
        VerifyPuzzleObjectives();
        var levels = PuzzleLevel.LoadPuzzles();
        Check(levels.Length == RankedProtocol.PuzzleCount && levels.Length == PuzzleColumns * PuzzleTiers.Length &&
            levels.Select(p => p.Title).Distinct().Count() == levels.Length, "one puzzle per tile and save bit");
        Check(levels.SelectMany(p => p.Heroes).ToHashSet().SetEquals(cards.Heroes.Keys), "every hero appears in puzzle mode");
        var labels = new List<string>(PuzzleTiers);
        foreach (var level in levels)
        {
            var puzzle = level.Puzzle;
            Check(level.Hints.Length == 3 && level.Hints.All(h => h.Length is > 0 and <= 112) &&
                ResourceLoader.Exists($"res://assets/story/{level.Scene}.webp"), $"complete hints and scene for {level.Title}");
            Check(puzzle.Hand.Length > 0 && (puzzle.Deck?.Length ?? 0) <= 5 &&
                puzzle.Hand.Concat(puzzle.Deck ?? []).All(id => level.Heroes.Contains(cards.Get(id).HeroId)),
                $"{level.Title} supplies only cards belonging to its heroes");
            var run = new StoryRun(puzzle);
            var initial = run.Game.View(0);
            Check(run.Game.Entities.Values.All(u => u.Slot == null || !u.IsDead) &&
                run.Submit(new() { ["t"] = "pass" }).Ok && Equals(run.Game.Winner, 1) && run.Failure != null,
                $"{level.Title} needs a solution and explains failure");
            run.Undo();
            Check(JsonNode.DeepEquals(initial, run.Game.View(0)), $"{level.Title} restores its exact initial state");
            labels.AddRange([level.Title, puzzle.Objective, .. level.Hints]);
        }
        return labels;
    }

    private static void VerifyPuzzleObjectives()
    {
        static bool Wins(StoryPuzzle puzzle)
        {
            var run = new StoryRun(puzzle);
            Check(run.Submit(new() { ["t"] = "pass" }).Ok, "settle test board");
            return Equals(run.Game.Winner, 0);
        }

        var siege = new StoryPuzzle(StoryGoal.Sweep, 5,
            [new("PF1_HERO_RED", 1), new("PF1_R02", 2), new("PF1_R02", 3)],
            [new("PF1_R02", 7)], [], Health: 5, TargetHealth: 1);
        Check(!Wins(siege) && Wins(siege with { Goal = StoryGoal.Breakthrough }),
            "breaking the base with one defender left is insufficient for a sweep");
        var rally = siege with { Goal = StoryGoal.Rally, Enemies = [] };
        Check(!Wins(rally) && Wins(rally with { Allies = [.. rally.Allies, new("PF1_R02", 4)] }),
            "heroes do not count toward the three surviving minions");
        var trade = siege with
        {
            Allies = [new("PF1_HERO_RED", 1, Damage: 4), new("PF1_R02", 2)],
            Enemies = [new("PF1_R02", 1)]
        };
        Check(Wins(trade) && !Wins(trade with { Goal = StoryGoal.Breakthrough }) && !Wins(trade with { Goal = StoryGoal.Rescue }),
            "a lost hero matters even when both the enemy army and base are destroyed");
    }

    // The routes follow the final hints using the same mouse input as a player.
    private static readonly StoryMove[][] PuzzleSolutions = [
        [new("HERO_BLUE", 6), new("B16", 3), new("HERO_CHARIOT", 4), new("R71", 1)],
        [new("B39", 4), new("HERO_HERBALIST", 4), new("HERO_BULL"), new("R53", 4)],
        [new("G61"), new("G62"), new("HERO_STAG", 3), new("G25")],
        [new("purify", 5), new("B35", -2), new("HERO_FROST", -2), new("R40", 5), new("B25", -5)],
        [new("R27", 3), new("HERO_MIRROR", 1), new("B33"), new("B15", 1)],
        [new("G78", 2), new("R78", 5), new("G75", 3), new("G76", 3), new("G75", 7)],
        [new("HERO_DUEL", 3), new("G11", 3, -7), new("G41", 3), new("G10", 3), new("G36", 2)],
        [new("B61", -6), new("B52", 4), new("B56", 4), new("HERO_CLOCK", 4), new("B59", -2), new("R27", 7)],
        [new("HERO_LIONESS", -2), new("R69", 2), new("shift", 2, 5), new("G18", 6), new("HERO_GREEN", 6, -7)],
        [new("B21", -2), new("B03", -5), new("HERO_VOID", -7), new("R84", 3), new("B20"), new("R81", 4)],
        [new("purify", 1), new("HERO_SHELL", 2), new("HERO_HERBALIST", 6), new("HERO_BRIAR", 6), new("G55", 6),
            new("G54", 6)],
        [new("B40", -4), new("B42"), new("R40", 2), new("R44", 1, 2), new("recall", 2), new("R43", 3)],
        [new("HERO_BULL"), new("R50", 2, -1), new("HERO_BREACH", -5), new("R55", -5), new("R54", 2, -3),
            new("G52", 6)],
        [new("R74", 3), new("HERO_CHARIOT", 4), new("R75", 4), new("HERO_CLOCK", 4), new("HERO_CHARIOT", 1),
            new("HERO_ORACLE", -3), new("B74", -4), new("R77", -4)],
        [new("R82", 3, 4), new("R81", 4), new("R13"), new("R07", 3), new("R32"), new("HERO_RED", 3)],
        [new("G17"), new("HERO_MOON"), new("HERO_STAR"), new("B18", 4), new("HERO_MOON"), new("G33"), new("R81", 4)],
        [new("B73", -1, -5), new("B74", -2), new("B35", -5), new("B77"), new("HERO_ORACLE", -2), new("purify", 1),
            new("HERO_LIONESS", -5), new("HERO_FROST", -7)],
        [new("B54"), new("B52", 2), new("B09"), new("B53", Branch: "time"), new("HERO_STAR"), new("HERO_CLOCK", 2),
            new("B25", -5), new("HERO_FROST", -5), new("B23", 4)],
        [new("HERO_BLUE", 3), new("B16", 1), new("HERO_STAR"), new("B18", 3), new("HERO_BLUE", 5), new("HERO_BULL"),
            new("R53", 4), new("R50", 4, -6), new("B17", 2)],
        [new("R74", 3), new("HERO_CHARIOT", 4), new("HERO_STAR"), new("R71", 2), new("HERO_GREEN", 2, -1),
            new("B18", 5), new("G26", 3), new("HERO_GREEN", 3, -6), new("G27", 3)],
    ];

    private IEnumerable<int> ExercisePuzzles()
    {
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        if (_args.Contains("--puzzles-only"))
        {
            File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=9\npuzzles=1\n");
            OpenPuzzles();
            yield return 0;
            Check(_page == Page.Story && _storyProgress == new StoryProgress(9) && At(new(655, 66)) == null,
                "a stale puzzle field cannot unlock the catalogue or its direct command");
            Back();
            File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=10\n");
            UseStoryAccount();
        }
        while (Age < 1.1f) yield return 0;
        Check(_page == Page.Home && _storyProgress.Unlocked && _storyProgress.SolvedCount == 0,
            "story completion unlocks a fresh puzzle catalogue");
        Capture("puzzle-home");
        Click(352, 657);
        while (Age < .45f) yield return 0;
        Check(_page == Page.Puzzles && _puzzleIndex == 0 && _puzzles.Length == PuzzleSolutions.Length,
            "enter the first unsolved puzzle from home");
        Capture("puzzle-map");
        Press(Key.Down);
        Press(Key.Right);
        yield return 0;
        Check(_puzzleIndex == 6, "keyboard movement follows the grid");
        ClickBox(PuzzleTile(19));
        yield return 0;
        Check(_puzzleIndex == 19 && _page == Page.Puzzles, "a player can start at any difficulty");
        Capture("puzzle-master");
        Click(1076, 670);
        yield return 0;
        Check(_detail?.Id == Level.Heroes[0], "inspect a hero before starting");
        Press(Key.Escape);
        yield return 0;
        Click(1248, 819);
        int solved = 0;
        for (int step = 0; step < _puzzles.Length; ++step)
        {
            int index = (step + _puzzles.Length - 1) % _puzzles.Length;
            yield return 0;
            while (Age < .76f || Busy || _pending.Count > 0) yield return 0;
            Check(PuzzleMode && StoryBattle && _puzzleIndex == index && Active && ShowPrediction, $"start puzzle {index + 1}");
            Capture($"puzzle-{index + 1:00}-board");
            if (step == 0)
            {
                var initial = View.DeepClone();
                Press(Key.D);
                yield return 0;
                Check(_battlePanel == BattlePanel.Decks && _hits.Where(h => h.Card != null).Select(h => h.Card!.Id)
                    .SequenceEqual(Level.Puzzle.Deck!), "the player can see the exact draw order");
                Capture("puzzle-deck");
                Press(Key.D);
                yield return 0;
                Press(Key.H);
                yield return 0;
                Click(660, 586);
                yield return 0;
                Check(_storyHint == 1 && _battlePanel == BattlePanel.StoryHint, "the second hint is still a nudge");
                Click(660, 586);
                yield return 0;
                Check(_storyHint == 2, "the full route needs another explicit click");
                Capture("puzzle-hint");
                Press(Key.Escape);
                yield return 0;
                ClickBox(PassButton);
                while (Busy || _pending.Count > 0) yield return 0;
                yield return 0;
                Check((int?)View["winner"] == 1 && ReadStoryProgress() == new StoryProgress(10), "failure saves no win");
                Press(Key.Z);
                yield return 0;
                Check(JsonNode.DeepEquals(View, initial), "undo a failed puzzle");
                foreach (int frame in PlayStoryMove(PuzzleSolutions[index][0])) yield return frame;
                Click(1101, 61);
                yield return 0;
                Check(JsonNode.DeepEquals(View, initial) && !_session.Story!.CanUndo, "retry resets the puzzle and history");
            }
            foreach (var move in PuzzleSolutions[index])
            {
                var previous = View.DeepClone();
                foreach (int frame in PlayStoryMove(move)) yield return frame;
                if (move.Source is "purify" or "B53" or "R44")
                {
                    Press(Key.Z);
                    yield return 0;
                    Check(JsonNode.DeepEquals(View, previous), $"undo {move} with its choices and status changes");
                    foreach (int frame in PlayStoryMove(move)) yield return frame;
                }
            }
            if (View["winner"] == null) ClickBox(PassButton);
            while (Busy || _pending.Count > 0) yield return 0;
            yield return 0;
            solved |= 1 << index;
            Check((int?)View["winner"] == 0 && ReadStoryProgress() == new StoryProgress(10, solved),
                $"solve puzzle {index + 1} · {Level.Title}, {_session.Story?.Failure}");
            if (step == 0) Capture("puzzle-clear");
            if (AllSolved) Capture("puzzle-complete");
            if (step == 1)
            {
                Press(Key.Escape);
                yield return 0;
                Check(_page == Page.Puzzles && _puzzleIndex == index, "return to the selected puzzle");
                Back();
                _storyProgress = default;
                UseStoryAccount();
                yield return 0;
                Click(352, 464);
                yield return 0;
                Click(651, 66);
                yield return 0;
                Check(_storyProgress.Puzzles == solved && _puzzleIndex == 1 && _page == Page.Puzzles,
                    "load nonconsecutive wins from disk and open the next unsolved puzzle from the story");
                Press(Key.Enter);
            }
            else if (step % 2 == 0) Click(1050, 584);
            else Press(Key.Enter);
        }
        yield return 0;
        Check(_page == Page.Puzzles && AllSolved && _session.Story == null, "after all puzzles return to the catalogue");
        while (Age < .45f) yield return 0;
        Capture("puzzle-map-complete");
        ClickBox(PuzzleTile(0));
        yield return 0;
        ClickBox(PuzzleTile(0));
        yield return 0;
        Check(StoryBattle && PuzzleMode && _puzzleIndex == 0, "replay from a completed tile");
        Press(Key.Escape);
        yield return 0;
        Click(550, 582);
        yield return 0;
        Check(_page == Page.Puzzles && ReadStoryProgress().Puzzles == RankedProtocol.PuzzleMask, "pause and leave without loss");
        Back();
        yield return 0;
        Check(_page == Page.Home && _storyScene == null, "leave puzzle mode");
    }
}
