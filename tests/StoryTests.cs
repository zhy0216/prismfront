using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private static IEnumerable<string> VerifyStory(CardLibrary cards)
    {
        var chapters = StoryChapter.Load();
        Check(chapters.Length == RankedProtocol.StoryChapters, "cloud saves cover every story chapter");
        var cast = chapters.SelectMany(c => c.Heroes).ToArray();
        Check(chapters.Length == 10 && cast.Length == cards.Heroes.Count &&
            cast.ToHashSet().SetEquals(cards.Heroes.Keys), "every hero has one playable chapter");
        var scenes = new HashSet<string>();
        var labels = new List<string> { StoryTitle };
        foreach (var chapter in chapters)
        {
            var actors = chapter.Intro.Concat(chapter.Outro).ToArray();
            Check(chapter.Heroes.Length is 2 or 3 && chapter.Heroes.All(hero => actors.Any(l => l.Speaker == hero)),
                $"{chapter.Title} gives each of two or three heroes dialogue");
            Check(chapter.Intro.Length > 0 && chapter.Outro.Length > 0 && chapter.Hints.Length == 2 &&
                actors.All(l => !string.IsNullOrWhiteSpace(l.Text)), $"{chapter.Title} has both scenes and staged hints");
            scenes.Add(chapter.Scene);
            if (chapter.Tip != null) labels.Add(chapter.Tip);
            foreach (var line in actors)
            {
                if (line.Scene != null) scenes.Add(line.Scene);
                labels.Add(line.Text);
                labels.Add(line.Speaker);
            }
            labels.AddRange([chapter.Title, chapter.Place, chapter.Lead, chapter.Puzzle.Objective, .. chapter.Hints]);

            var run = new StoryRun(chapter.Puzzle);
            var start = run.Game.View(0);
            Check(!run.Submit(new() { ["t"] = "respond", ["chosen"] = 1 }).Ok &&
                !run.Submit(new() { ["t"] = "concede" }).Ok && !run.CanUndo,
                "an invalid action never creates an undo point");
            Check(run.Submit(new() { ["t"] = "pass" }).Ok && Equals(run.Game.Winner, 1) && run.Failure != null,
                $"{chapter.Title} needs a solution and explains failure");
            if (chapter.Puzzle.Goal == StoryGoal.Defend)
                Check(run.Failure!.Contains("第 6 格"), "the failure identifies the open lane");
            run.Undo();
            Check(!run.CanUndo && run.Failure == null && JsonNode.DeepEquals(run.Game.View(0), start),
                $"{chapter.Title} settlement can be undone");
        }
        Check(scenes.Count == 11 && scenes.Contains("dawn"), "ten locations and an epilogue");
        foreach (string scene in scenes)
        {
            var texture = GD.Load<Texture2D>($"res://assets/story/{scene}.webp");
            Check(texture.GetWidth() >= 1600 && Math.Abs(texture.GetWidth() / (float)texture.GetHeight() - 16f / 9) < .01f,
                $"full-width painting for {scene}");
        }
        return labels;
    }

    // A positive target is our lane, a negative one is the opposite lane.
    // Only the tests know this route. The game checks the resulting board.
    private record StoryMove(string Source, int First = 0, int Second = 0, string? Branch = null);

    private static readonly StoryMove[][] StorySolutions = [
        [new("G28", 6)],
        [new("B17", 7), new("shift", 3, 5)],
        [new("HERO_CHARIOT", 4), new("R71", 6), new("G75", 2)],
        [new("HERO_HERBALIST", 3), new("HERO_LIONESS", -2), new("G36", 6)],
        [new("shift", 6, 3), new("HERO_SPRING", 4), new("HERO_BRIAR", 4)],
        [new("B63"), new("G61"), new("HERO_GREEN", 2, -6), new("HERO_STAG", 3)],
        [new("B25", -6), new("HERO_CLOCK", 4), new("HERO_MIRROR", 7), new("B33")],
        [new("G17"), new("R01", 6), new("HERO_MOON"), new("HERO_BREACH", -4)],
        [new("B40", -4), new("B42"), new("R40", 3), new("R47", 4), new("recall", 4)],
        [new("B74", -3), new("B75", -2), new("B21", -4), new("HERO_VOID", -4),
            new("HERO_ORACLE", -5), new("R82", 3, 4)]
    ];

    private IEnumerable<int> PlayStoryMove(StoryMove move)
    {
        int seq = (int)View["seq"]!;
        if (move.Source == "shift")
            ClickBox(Lane(true, move.First - 1), Lane(true, move.Second - 1).GetCenter());
        else
        {
            if (move.Source is "recall" or "purify" or "bounce" or "draw")
            {
                ClickBox(TowerButton);
                if (move.Source == "recall")
                {
                    yield return 0;
                    ClickBox(_hits.Single(h => h.Unit == Zone(Seat, "fountain").Single()).Box);
                }
            }
            else
            {
                var hit = _hits.SingleOrDefault(h => h.Card?.Id == "PF1_" + move.Source && (h.Hand || h.Skill?.IsActive == true))
                    ?? throw new InvalidOperationException($"{Level.Title} missing action {move}");
                ClickBox(hit.Box);
            }
            if (move.Branch != null)
            {
                yield return 0;
                ClickBox(BranchChoices().Single(b => b.Key == move.Branch).Box);
            }
            foreach (int n in new[] { move.First, move.Second }.Where(i => i != 0))
            {
                while (Busy || _pending.Count > 0) yield return 0;
                yield return 0;
                ClickBox(Lane(n > 0, Math.Abs(n) - 1));
            }
            if (_spellWarning != null)
            {
                yield return 0;
                Click(926, 596);
            }
        }
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check((int)View["seq"]! > seq && !MyPrompt && !Choosing && !BattleModal,
            $"{Level.Title} action {move} completed, {_notice}");
    }

    private IEnumerable<int> ExerciseAccountStory()
    {
        IEnumerable<int> WaitForSync()
        {
            while ((_storySync != null || _nextStorySync != null) && _storySyncError == "") yield return 0;
            Check(_storySyncError == "", "sync story " + _storySyncError);
        }

        File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=3\n");
        Click(352, 464);
        yield return 0;
        foreach (int step in WaitForSync()) yield return step;
        Check(_page == Page.Story && _storyProgress.Cleared == 0 && _guestStory.Cleared == 3,
            "older saves stay local until explicitly imported");
        while (Age < .45f) yield return 0;
        Capture("story-import");
        Click(1160, 825);
        while (Age < .76f) yield return 0;
        foreach (int step in PlayStoryMove(StorySolutions[0][0])) yield return step;
        ClickBox(PassButton);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        foreach (int step in WaitForSync()) yield return step;
        Check((int?)View["winner"] == 0 && ReadStoryProgress().Cleared == 1 && ReadStoryProgress(GuestStorySave).Cleared == 3,
            "winning saves to the account without changing the guest save");
        Capture("story-account-clear");
        Click(550, 582);
        yield return 0;
        // Merge a higher local save while a request for the earlier win is still pending.
        Check(_storySync != null, "refresh story on return");
        Click(1098, 66);
        foreach (int step in WaitForSync()) yield return step;
        Check(_chapterIndex == 3 && _storyProgress.Cleared == 3 && ReadStoryProgress().Cleared == 3 &&
            ReadStoryProgress(GuestStorySave).Cleared == 3, "import advances the account and retains the guest save");
        Back();
        yield return 0;
        File.Delete(GuestStorySave);
        File.Delete(StorySave);
        UseStoryAccount();
        Click(352, 464);
        Check(_storyProgress.Cleared == 0, "new device has no local save");
        foreach (int step in WaitForSync()) yield return step;
        Check(_storyProgress.Cleared == 3 && _chapterIndex == 3 && ReadStoryProgress().Cleared == 3,
            "cloud progress restores the next chapter and offline cache");
        while (Age < .45f) yield return 0;
        Capture("story-account-restored");
        Back();
        yield return 0;
        File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=0\npuzzles=32\n");
        Click(352, 464);
        yield return 0;
        Check(_storyProgress == new StoryProgress(3) && CanImportStory, "a guest's puzzle wins require explicit import");
        Click(1098, 66);
        foreach (int step in WaitForSync()) yield return step;
        Check(_storyProgress == new StoryProgress(3, 32), "import puzzle wins without advancing the story");
        File.WriteAllText(GuestStorySave, "[grey_road]\ncleared=2\npuzzles=4\nheroPuzzles=512\n");
        Click(655, 66);
        yield return 0;
        Check(_page == Page.Puzzles && CanImportStory, "merge both puzzle sets before finishing the story");
        Click(1098, 66);
        foreach (int step in WaitForSync()) yield return step;
        Check(ReadStoryProgress().Puzzles == (1 << 29 | 36) && ReadStoryProgress(GuestStorySave).Puzzles == (1 << 29 | 4),
            "different puzzle wins are combined without rewriting the guest file");
        ClickBox(PuzzleTile(1));
        yield return 0;
        Click(1248, 819);
        while (Age < .76f) yield return 0;
        // Solve the second puzzle with healing in place of the hinted armor spell.
        StoryMove[] alternate = [new("B39", 4), new("G40", 4), new("HERO_HERBALIST", 4), new("HERO_BULL")];
        foreach (var move in alternate)
            foreach (int step in PlayStoryMove(move)) yield return step;
        ClickBox(PassButton);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        foreach (int step in WaitForSync()) yield return step;
        Check((int?)View["winner"] == 0 && ReadStoryProgress() == new StoryProgress(3, 1 << 29 | 38) &&
            ReadStoryProgress(GuestStorySave).Puzzles == (1 << 29 | 4),
            "an alternate solution saves to the account and leaves the guest file unchanged");
        Back();
        yield return 0;
        Back();
        yield return 0;
        File.Delete(GuestStorySave);
        File.Delete(StorySave);
        UseStoryAccount();
        foreach (int step in WaitForSync()) yield return step;
        Check(ReadStoryProgress() == new StoryProgress(3, 1 << 29 | 38) && _storyProgress == ReadStoryProgress(),
            "cloud recovery restores both puzzle sets and the unfinished story");
    }

    private IEnumerable<int> ExerciseStory()
    {
        void Press(Key key) => _Input(new InputEventKey { Keycode = key, Pressed = true });
        while (Age < 1.1f) yield return 0;
        Capture("story-home");
        Click(352, 464);
        while (Age < .45f) yield return 0;
        Check(_page == Page.Story && _chapterIndex == 0 && _storyProgress.Cleared == 0, "start a fresh story");
        Click(655, 66);
        while (Age < .45f) yield return 0;
        Check(_page == Page.Puzzles && _puzzleIndex == 0, "open puzzles from the first story chapter");
        Capture("puzzle-story-tip");
        Click(297, 66);
        while (Age < .45f) yield return 0;
        Check(_page == Page.Story && _storyProgress == default, "return to the story without starting a puzzle");
        Click(215, 325);
        yield return 0;
        Check(_chapterIndex == 0 && _page == Page.Story, "cannot skip a locked chapter");
        Capture("story-map");
        Click(926, 674);
        yield return 0;
        Check(_detail?.Id == "PF1_HERO_BULL", "inspect a hero from the chapter list");
        Press(Key.Escape);
        yield return 0;
        Click(902, 824);
        yield return 0;
        for (int i = 0; i < StorySolutions.Length; ++i)
        {
            Check(_page == Page.Dialogue && !_outro && _chapterIndex == i && _lineIndex == 0, $"chapter {i + 1} intro");
            if (i == 0)
            {
                Click(1325, 830);
                yield return 0;
                Click(1110, 835);
                yield return 0;
                Check(_lineIndex == 0, "go back one line");
            }
            while (_page == Page.Dialogue)
            {
                if (_lineIndex == 2)
                {
                    while (_clock - _lineStarted < .28f) yield return 0;
                    Capture($"story-{i + 1:00}-intro");
                }
                Click(1325, 830);
                yield return 0;
            }
            Check(StoryBattle && Active && _previewOn && _storyScene != null, $"chapter {i + 1} actionable");
            while (Age < .76f) yield return 0;
            Check(ShowPrediction, "battle forecast is visible at puzzle start");
            var initial = View.DeepClone();
            Capture($"story-{i + 1:00}-board");
            if (i == 0)
            {
                ClickBox(PassButton);
                while (Busy) yield return 0;
                yield return 0;
                Check((int?)View["winner"] == 1 && ReadStoryProgress().Cleared == 0, "failure does not unlock next");
                Capture("story-failed");
                Click(1050, 584);
                yield return 0;
                Check(JsonNode.DeepEquals(View, initial) && _history.Count == 0, "recover from failed settlement");
                Click(1204, 59);
                yield return 0;
                Click(660, 586);
                yield return 0;
                Check(_storyHint == 1 && _battlePanel == BattlePanel.StoryHint, "second hint is opt-in");
                Capture("story-hint");
                Click(800, 586);
                yield return 0;
                ClickBox(MenuButton);
                yield return 0;
                Check(_confirm, "puzzle menu");
                Click(805, 580);
                yield return 0;
                Check(!BattleModal && JsonNode.DeepEquals(View, initial), "clean restart");
            }
            foreach (var move in StorySolutions[i])
            {
                var before = View.DeepClone();
                int history = _history.Count;
                foreach (var frame in PlayStoryMove(move)) yield return frame;
                if (move.Source is "G28" or "HERO_CLOCK" or "R82")
                {
                    if (move.Source == "R82") Press(Key.Z);
                    else Click(1000, 56);
                    yield return 0;
                    Check(JsonNode.DeepEquals(before, View) && _history.Count == history,
                        $"undo {move.Source} including draws, choices and cooldowns");
                    foreach (var frame in PlayStoryMove(move)) yield return frame;
                }
            }
            if (View["winner"] == null)
            {
                var forecast = GameMatch.Predict(View)!;
                Check(forecast.BaseDamage[0] < Chapter.Puzzle.Health &&
                    (Chapter.Puzzle.Goal != StoryGoal.Siege || forecast.BaseDamage[1] >=
                    DisplayHealth((int)View["players"]![1]!["baseId"]!)), "forecast agrees with the siege");
                ClickBox(PassButton);
            }
            while (Busy || _pending.Count > 0) yield return 0;
            yield return 0;
            Check((int?)View["winner"] == 0 && ReadStoryProgress().Cleared == i + 1,
                $"solve {i + 1} and save locally, {_session.Story?.Failure}");
            if (i == 0) Capture("story-clear");
            Click(1050, 584);
            yield return 0;
            Check(_page == Page.Dialogue && _outro && _session.Story == null, "outro leaves the board");
            while (_page == Page.Dialogue && _outro)
            {
                if (LastChapter && _lineIndex == 4)
                {
                    while (_clock - _lineStarted < .28f) yield return 0;
                    Capture("story-dawn");
                }
                if (LastChapter && _lineIndex == Lines.Length - 1)
                {
                    while (_clock - _lineStarted < .28f) yield return 0;
                    Check(At(new(901, 831))?.Click == OpenPuzzles, "the epilogue offers puzzle mode");
                    Capture("story-ending");
                }
                Click(1325, 830);
                yield return 0;
            }
        }
        Check(_page == Page.Story && LastChapter, "the epilogue returns to chapters");
        while (Age < .45f) yield return 0;
        Capture("story-complete");
        Back();
        yield return 0;
        _chapters = [];
        _storyProgress = default;
        Click(352, 464);
        yield return 0;
        Check(_page == Page.Story && _storyProgress.Cleared == _chapters.Length && LastChapter, "read progress on reopen");
        Click(210, 263);
        yield return 0;
        Click(1054, 826);
        yield return 0;
        Check(_chapterIndex == 0 && StoryBattle, "replay a puzzle without the prologue");
        Back();
        yield return 0;
        Click(550, 582);
        yield return 0;
        Click(1278, 818);
        yield return 0;
        Check(_page == Page.Dialogue && _outro, "replay a completed chapter's ending");
        Click(1452, 66);
        yield return 0;
        Check(_page == Page.Dialogue && !_outro && _chapterIndex == 1, "skip to the next prologue");
        Press(Key.Escape);
        yield return 0;
        Press(Key.Enter);
        yield return 0;
        Click(1452, 66);
        yield return 0;
        Check(StoryBattle && _chapterIndex == 1, "skip the prologue from a replay");
        Press(Key.H);
        yield return 0;
        Check(_battlePanel == BattlePanel.StoryHint && _storyHint == 0, "hint shortcut only shows a nudge");
        Press(Key.Escape);
        yield return 0;
        // Both lanes and the order of actions differ from the written hint.
        foreach (var frame in PlayStoryMove(new("shift", 3, 7))) yield return frame;
        foreach (var frame in PlayStoryMove(new("B17", 5))) yield return frame;
        Press(Key.Space);
        while (Busy || _pending.Count > 0) yield return 0;
        yield return 0;
        Check((int?)View["winner"] == 0 && ReadStoryProgress().Cleared == _chapters.Length,
            "another solution works and replay never reduces progress");
        Press(Key.Enter);
        yield return 0;
        Check(_page == Page.Dialogue && _outro, "continue from victory using the keyboard");
        Press(Key.Escape);
        yield return 0;
        Back();
        yield return 0;
        Check(_page == Page.Home && _session.Story == null && _storyScene == null, "return to the main menu");
    }
}
