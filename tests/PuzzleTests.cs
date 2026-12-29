using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static IEnumerable<string> VerifyPuzzles(CardLibrary cards)
    {
        VerifyPuzzleObjectives();
        var levels = PuzzleLevel.LoadPuzzles();
        Check(levels.Length == RankedProtocol.PuzzleCount && RankedProtocol.ClassicPuzzleCount == PuzzleColumns * PuzzleTiers.Length &&
            levels.Take(RankedProtocol.ClassicPuzzleCount).All(p => p is not HeroPuzzle) &&
            levels.Skip(RankedProtocol.ClassicPuzzleCount).All(p => p is HeroPuzzle) &&
            levels.Select(p => p.Title).Distinct().Count() == levels.Length, "one puzzle per tile and save bit");
        Check(levels.SelectMany(p => p.Heroes).ToHashSet().SetEquals(cards.Heroes.Keys), "every hero appears in puzzle mode");
        var labels = new List<string>(PuzzleTiers);
        var challenges = levels.OfType<HeroPuzzle>().ToArray();
        VerifyHeroPuzzles(cards, challenges);
        labels.AddRange(challenges.SelectMany(p => new[] { p.Brief, p.Clue }));
        foreach (var template in levels)
        {
            var level = template is HeroPuzzle hero ? hero.Assemble(hero.SuggestedPicks) : template;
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
        Check(Wins(trade) && !Wins(trade with { Goal = StoryGoal.Breakthrough }) && !Wins(trade with { Goal = StoryGoal.Rescue })
            && !Wins(trade with { Goal = StoryGoal.Triumph }) && !Wins(siege with { Goal = StoryGoal.Triumph }),
            "a lost hero matters even when both the enemy army and base are destroyed");
        var full = new StoryPuzzle(StoryGoal.Occupy, 5,
            Enumerable.Range(1, 7).Select(i => new StoryUnit("PF1_R02", i)).ToArray(), [], [], TargetHealth: 14);
        Check(Wins(full) && !Wins(full with { TargetHealth = 15 }) && Wins(full with { Goal = StoryGoal.Hold, TargetHealth = 15 })
            && !Wins(full with { Goal = StoryGoal.Hold, Allies = full.Allies[..6] })
            && !Wins(full with { Allies = full.Allies[..6], TargetHealth = 12 }), "hold every lane after combat and meet the base objective");

        // Meet the special conditions, then vary just the enemy row or the base.
        foreach (var goal in Enum.GetValues<StoryGoal>())
        {
            var board = full with
            {
                Goal = goal, TargetHealth = 1,
                Allies = [new("PF1_HERO_RED", 1), new("PF1_B17", 2), new("PF1_G77", 3), .. full.Allies[3..]],
                Enemies = goal == StoryGoal.Letter ? [new("PF1_R02", 2)] : []
            };
            var defender = board with { Enemies = [.. board.Enemies, new("PF1_G05", 7, Stunned: true)] };
            Check(Wins(board), $"{goal} control board meets all conditions");
            Check(Wins(defender) == !board.Objective.Contains("敌方七格全空"),
                $"{goal} only requires an empty enemy row when explicitly stated");
            Check(Wins(board with { TargetHealth = 40 }) == !board.Objective.Contains("击破敌方"),
                $"{goal} only requires breaking the base when explicitly stated");
        }

        // A lethal spell ends the match during the action, before the player presses settle.
        var early = new StoryRun(siege with { Hand = ["PF1_R47"] });
        Check(early.Submit(new() { ["t"] = "play_card", ["card"] = early.Game.Zones["p0:hand"].Single() }).Ok &&
            early.Submit(new() { ["t"] = "respond", ["chosen"] = early.Game.Slots[0][1] }).Ok &&
            early.Game.Entities[early.Game.Players[1].BaseId].IsDead && Equals(early.Game.Winner, 1) &&
            early.Failure?.Contains("第 7 格") == true, "early lethal cannot bypass a defender and names its lane");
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
        [new("R27", 4), new("R07", 4), new("HERO_MIRROR", 2), new("HERO_STAR"), new("B18", 4),
            new("HERO_MIRROR", 6), new("B10"), new("B33"), new("B15", 2), new("B11", 2)],
        [new("purify", 4), new("G61"), new("HERO_SPRING", 1), new("G63"), new("G62"), new("HERO_SHELL", 2),
            new("HERO_STAG", 3), new("G55", 3), new("G25")],
        [new("B73", -5, -7), new("B74", -4), new("B21", -5), new("B03", -2), new("HERO_VOID", -1), new("B20"),
            new("HERO_ORACLE", -3), new("purify", 6), new("HERO_LIONESS", -7), new("R69", 7)],
        [new("R43", 4), new("R45", 3), new("R40", 3), new("R13"), new("R32"), new("R47", 3), new("recall", 3),
            new("R39", -7)],
        [new("G11", 3, -3), new("G41", 3), new("G10", 3), new("HERO_DUEL", 3), new("G75", 5), new("G26", 6),
            new("HERO_HERBALIST", 7), new("G38", 2), new("draw"), new("G80", 3)],
        [new("B39", 4), new("G06", 2), new("HERO_BRIAR", 2), new("HERO_BULL"), new("R52", 4), new("R53", 4),
            new("HERO_ECLIPSE", -7), new("R50", 4, -6)],
        [new("G17"), new("G32", 6), new("HERO_MOON"), new("HERO_GREEN", 6, -6), new("G33"), new("G27", 2),
            new("R82", 4, 5), new("draw"), new("R84", 4), new("R81", 4)],
        [new("B09"), new("B40", -2), new("B38", -2), new("HERO_ECLIPSE", -2), new("B74", -5), new("B77"),
            new("B41"), new("HERO_ORACLE", -5), new("B25", -7), new("HERO_FROST", -7)],
        [new("HERO_BLUE", 5), new("B16", 4), new("HERO_CHARIOT", 4), new("B55", 4), new("R75", 5),
            new("HERO_CLOCK", 4), new("HERO_BLUE", 1), new("R74", 5), new("HERO_CHARIOT", 6), new("B52", 6),
            new("HERO_CHARIOT", 3)],
        [new("B61", -7), new("B52", 4), new("B55", 4), new("B18", 4), new("B53", Branch: "time"),
            new("HERO_STAR"), new("HERO_CLOCK", 4), new("B54"), new("B28", 5), new("B59", -2), new("B62")],
    ];

    private IEnumerable<int> ExercisePuzzles()
    {
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        bool puzzlesOnly = _args.Contains("--puzzles-only");
        if (puzzlesOnly)
        {
            File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=9\npuzzles=1\n");
            OpenPuzzles();
            yield return 0;
            Check(_page == Page.Puzzles && _storyProgress == new StoryProgress(9, 1) && _puzzleIndex == 1,
                "the direct command resumes puzzles before the last story chapter");
            Back();
            File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=10\npuzzles=1048575\n");
            UseStoryAccount();
            OpenPuzzles();
            yield return 0;
            Check(_page == Page.Puzzles && HeroCatalogue && _puzzleIndex == 20 &&
                _storyProgress == new StoryProgress(10, RankedProtocol.ClassicPuzzleMask),
                "an old save with 20 wins opens the first new challenge");
            Back();
            File.Delete(GuestStorySave);
            UseStoryAccount();
        }
        int cleared = puzzlesOnly ? 0 : RankedProtocol.StoryChapters;
        while (Age < 1.1f) yield return 0;
        Check(_page == Page.Home && _storyProgress == new StoryProgress(cleared) && At(new(352, 657))?.Click == OpenPuzzles,
            "puzzle mode is available from home regardless of story progress");
        Capture("puzzle-home");
        Click(352, 657);
        while (Age < .45f) yield return 0;
        Check(_page == Page.Puzzles && _puzzleIndex == 0 && _puzzles.Length == PuzzleSolutions.Length,
            "enter the first unsolved puzzle from home");
        Capture("puzzle-map");
        foreach (int frame in ExerciseLineupControls()) yield return frame;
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
            int index = (step + 19) % _puzzles.Length;
            yield return 0;
            if (_puzzles[index] is HeroPuzzle challenge)
            {
                Check(_page == Page.PuzzleLineup && !LineupReady && _puzzlePicks.All(i => i == -1) &&
                    _puzzleIndex == index, $"choose a new lineup for puzzle {index + 1}");
                if (index is 22 or 24)
                {
                    while (Age < .45f) yield return 0;
                    Capture($"hero-lineup-{index + 1}");
                }
                if (index == 22)
                {
                    Click(1223, 395);
                    yield return 0;
                    Check(_detailPreview is { IsStunned: true, CurrentHealth: 1 }, "wounded and stunned candidates show their conditions");
                    Capture("hero-stunned");
                    Press(Key.Escape);
                    yield return 0;
                }
                foreach (int frame in ChooseLineup(challenge.SuggestedPicks)) yield return frame;
            }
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
                Check((int?)View["winner"] == 1 && ReadStoryProgress() == new StoryProgress(cleared), "failure saves no win");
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
                if (index == 19 && move.Source == "G27")
                {
                    // In 易帜破晓, buffing lane 2 instead of 3 still breaks the base but leaves lane 4 occupied.
                    foreach (int frame in PlayStoryMove(move with { First = 2 })) yield return frame;
                    ClickBox(PassButton);
                    while (Busy || _pending.Count > 0) yield return 0;
                    yield return 0;
                    Check((int?)View["winner"] == 1 && DisplayHealth((int)View["players"]![1]!["baseId"]!) == 0 &&
                        View["slots"]![1]![3] != null && _session.Story!.Failure?.Contains("第 4 格") == true &&
                        !ReadStoryProgress().Solved(index), "breaking the base alone does not clear puzzle 20");
                    Capture("puzzle-defender");
                    Press(Key.Z);
                    yield return 0;
                    Press(Key.Z);
                    yield return 0;
                    Check(JsonNode.DeepEquals(View, previous), "undo the settlement and retarget the last spell");
                }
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
            Check((int?)View["winner"] == 0 && ReadStoryProgress() == new StoryProgress(cleared, solved),
                $"solve puzzle {index + 1} · {Level.Title}, {_session.Story?.Failure}");
            if (Level.Puzzle.Objective.Contains("敌方七格全空"))
                Check(View["slots"]![1]!.AsArray().All(slot => slot == null),
                    $"{Level.Title} has no visible defenders after a victory that requires clearing the board");
            if (step == 0) Capture("puzzle-clear");
            if (AllSolved) Capture("puzzle-complete");
            if (index == 24)
            {
                foreach (int frame in AlternateVictory()) yield return frame;
                Check(ReadStoryProgress() == new StoryProgress(cleared, solved), "a different winning lineup counts once");
            }
            if (index == 0)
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
                Check(_storyProgress == new StoryProgress(cleared, solved) && _puzzleIndex == 1 && _page == Page.Puzzles,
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
