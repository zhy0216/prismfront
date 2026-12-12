using Godot;

namespace Prismfront;

public partial class Front
{
    private bool _testing;
    private IEnumerator<int>? _steps;
    private DirectoryInfo? _testFolder;

    private string TestDeckDirectory()
    {
        _testFolder = Directory.CreateTempSubdirectory("prismfront-ui-");
        return _testFolder.FullName;
    }

    private static void VerifyAssets()
    {
        var cards = new CardLibrary();
        foreach (var card in cards.All.Values)
            if (card.Region.Size.X != card.Region.Size.Y || card.Region.Size.X <= 0)
                throw new InvalidDataException($"Expected square artwork for {card.Id}");
        foreach (var replay in Recording.Load(0).Concat(Recording.Load(1)))
            foreach (var frame in replay.Frames)
                foreach (var (_, entity) in frame.View["entities"]!.AsObject())
                    if ((string?)entity?["cardId"] is { } id && id != "__base") cards.Get(id);
    }

    private void StartUiTest()
    {
        _seed = 7001;
        _session.SaveResults = false;
        _session.BotDelayMs = 200;
        _steps = ExerciseUi().GetEnumerator();
        _testing = true;
    }

    private void RunUiTest()
    {
        try
        {
            if (_clock > 75) throw new TimeoutException("UI test");
            if (_steps!.MoveNext()) return;
            GD.Print("UI_TESTS_OK");
            _testing = false;
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            _testing = false;
            GetTree().Quit(1);
        }
        finally
        {
            if (!_testing) _testFolder?.Delete(true);
        }
    }

    private void Capture(string name)
    {
        string path = Arg("captures");
        if (path == "") return;
        Directory.CreateDirectory(path);
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(Path.Combine(path, name + ".png")) != Error.Ok) throw new IOException(name);
    }

    private void Click(float x, float y, Vector2? dragTo = null)
    {
        var pos = new Vector2(x, y);
        _GuiInput(new InputEventMouseButton { Position = pos, Pressed = true, ButtonIndex = MouseButton.Left });
        if (dragTo is { } end) _GuiInput(new InputEventMouseMotion { Position = pos = end });
        _GuiInput(new InputEventMouseButton { Position = pos, Pressed = false, ButtonIndex = MouseButton.Left });
    }

    private static void Check(bool valid, string label)
    {
        if (!valid) throw new InvalidOperationException("UI " + label);
    }

    private IEnumerable<int> ExerciseDeckEditor()
    {
        Click(230, 664);
        while (Age < .6f) yield return 0;
        Check(_page == Page.DeckEditor && _editCards.SequenceEqual(CurrentDeck.Cards), "edit selected deck");
        Capture("deck-editor");
        Click(305, 326);
        Check(_editCards.Count == 30, "faction cap");
        Click(84, 481);
        yield return 0;
        Click(1317, 814);
        Check(_editCards.Count == 29 && _deckDialog == DeckDialog.None, "incomplete deck cannot be saved");
        Click(184, 481);
        yield return 0;
        Check(!DeckChanged && _editCards.SequenceEqual(CurrentDeck.Cards), "undo preserves initial order");
        Click(84, 481);
        yield return 0;
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm, "discard confirmation");
        Back();
        yield return 0;
        Click(355, 481);
        yield return 0;
        Check(_editCards.Contains("PF1_R07") && !CurrentDeck.Cards.Contains("PF1_R07"), "draft isolated");
        Click(561, 176);
        yield return 0;
        Check(_editFaction == 1, "change faction");
        Capture("deck-green");
        Click(1317, 814);
        yield return 0;
        Check(_deckDialog == DeckDialog.Name && _deckName.Visible, "name deck");
        Click(940, 570);
        Check(_deckError != "", "name required");
        foreach (char letter in "烈焰前线")
            GetViewport().PushInput(new InputEventKey { Pressed = true, Unicode = letter });
        yield return 0;
        Check(_deckName.Text == "烈焰前线" && _deckError == "", "editing the name clears warning");
        Capture("deck-save");
        Click(940, 570);
        while (Age < .6f) yield return 0;
        yield return 0;
        Check(_page == Page.Home && !IsPreset && CurrentDeck.Name == "烈焰前线", "saved and selected");
        var saved = CurrentDeck.Cards;
        Click(540, 594);
        yield return 0;
        Check(IsPreset, "cycle back to presets");
        Click(466, 664);
        yield return 0;
        Check(_deckDialog == DeckDialog.List, "load dialog");
        Capture("deck-load");
        Click(812, 392);
        yield return 0;
        Check(!IsPreset && CurrentDeck.Cards != saved && CurrentDeck.Cards.SequenceEqual(saved), "reload from disk");
        Capture("deck-home");
        Click(320, 441);
        yield return 0;
        var expected = new GameMatch(seedValue: _seed, deck: saved);
        Check(_page == Page.Match && System.Text.Json.Nodes.JsonNode.DeepEquals(View, expected.View(0)), "custom match");
        Check(!System.Text.Json.Nodes.JsonNode.DeepEquals(View, new GameMatch(seedValue: _seed).View(0)), "hand differs from preset");
        Go(Page.Home);
        yield return 0;
        Click(230, 664);
        yield return 0;
        Click(1317, 814);
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm && !_deckName.Visible, "overwrite confirmation");
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && _decks.Count == Presets.Length + 1, "overwrite without duplicate");
        Click(466, 664);
        yield return 0;
        Click(1134, 392);
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(IsPreset && _deckStore.Load(out _).Count == 0, "delete returns to preset");
        Back();
        yield return 0;
        Click(230, 664);
        yield return 0;
        Click(1287, 74);
        yield return 0;
        Check(_editCards.Count == 0, "new empty deck");
        for (int i = 0; i < 4; i++)
        {
            Click(135, 330);
            yield return 0;
        }
        Check(_editCards.Count == GameMatch.MaxCopies, "copy limit");
        Back();
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && _deckIndex == 0, "discard returns to menu");
    }

    // Step on rendered frames so input is tested against the actual visible hit regions.
    private IEnumerable<int> ExerciseUi()
    {
        while (Age < 1.1f) yield return 0;
        Capture("home");
        foreach (int step in ExerciseDeckEditor()) yield return step;
        Click(187, 772);
        while (Age < .88f) yield return 0;
        Check(_page == Page.Gallery, "gallery");
        Capture("gallery");
        Click(320, 361);
        yield return 0;
        Check(_detail != null, "inspect card");
        Capture("detail");
        Back();
        yield return 0;
        Click(800, 160);
        yield return 0;
        Check(_faction == 1, "green gallery");
        Capture("gallery-green");
        Click(1025, 160);
        yield return 0;
        Check(_faction == 2, "blue gallery");
        Capture("gallery-blue");
        Back();
        yield return 0;
        Click(320, 441);
        while (Age < 1) yield return 0;
        Check(_page == Page.Match && Required == 2, "initial deployment");
        Capture("deploy");
        Click(101, 766, Lane(true, 1).GetCenter());
        yield return 0;
        Check(_draft.Count == 1, "drag");
        Click(245, 766);
        yield return 0;
        Click(800, 430);
        yield return 0;
        Check(_draft.Count == 2, "click to place");
        Click(1440, 742);
        while (Busy || !CanPass) yield return 0;
        yield return 0;
        Capture("match");
        var firstPlay = _hits.FirstOrDefault(h => h.Source > 0 && h.Card is { Spell: false });
        Check(firstPlay != null, "seeded playable unit");
        var from = firstPlay!.Box.GetCenter();
        Click(from.X, from.Y, Lane(true, 6).GetCenter());
        Check(View["slots"]![Seat]![6] != null, "play from hand");
        yield return 0;
        while ((int)View["round"]! < 2 || Busy)
        {
            if (Active && MyPrompt) Respond(View["pendingInput"]!["options"]![0]!.DeepClone());
            else if (Active && CanPass) PrimaryAction();
            yield return 0;
        }
        yield return 0;
        Capture("round2");
        // Run through the result dialog with both bot turns and queued animation batches.
        var bot = new MatchBot();
        for (int i = 0; i < 512 && (View["winner"] == null || Busy); i++)
        {
            if (Busy) Advance(3);
            else if (Deploying || CanPass || MyPrompt) Send(bot.Choose(View, Legal).DeepClone().AsObject());
            else _session.Tick(long.MaxValue);
            yield return 0;
        }
        Check(View["winner"] != null, "full match");
        Capture("end");
        Go(Page.Home);
        Start("hotseat");
        yield return 0;
        Click(101, 766, Lane(true, 1).GetCenter());
        yield return 0;
        Click(245, 766, Lane(true, 4).GetCenter());
        yield return 0;
        PrimaryAction();
        yield return 0;
        Check(_handover && _hits.Count == 1 && Seat == 1, "hotseat privacy");
        Click(800, 575);
        yield return 0;
        Check(!_handover && _hits.Count > 1, "next seat");
        Go(Page.Home);
        foreach (var replay in _replays[0])
        {
            Watch(replay.Name, 0);
            _paused = true;
            yield return 0;
            while (_index < replay.Frames.Count - 1)
            {
                Advance(3);
                NextStep();
                yield return 0;
                Advance(_combat ? .33f : .16f);
                yield return 0;
                if (_combat && replay.Name == "deploy-r1-r2" && _index == 3) Capture("combat");
            }
        }
    }
}
