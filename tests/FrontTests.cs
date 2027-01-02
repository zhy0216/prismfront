using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool _testing;
    private float _testTimeout;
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
        var labels = cards.All.Values.SelectMany(c => new[] { c.Name, c.Text })
            .Concat(VerifyStory(cards))
            .Concat(VerifyPuzzles(cards))
            .Concat(cards.Heroes.Values.SelectMany(h => new[] { h.Theme, h.Active?.Name, h.Active?.Text,
                h.Passive?.Name, h.Passive?.Text }))
            .Concat(DeckNames).Concat(DeckNotes).Concat(Enum.GetValues<BotDifficulty>().Select(DifficultyName));
        var glyphs = string.Concat(labels).Where(c => c is >= '一' and <= '\u9fff').Distinct().ToArray();
        // Check the font files directly so the nickname fallback cannot mask missing glyphs.
        foreach (string name in new[] { "Serif-Bold", "Sans-Regular" })
        {
            var font = GD.Load<FontFile>($"res://assets/fonts/{name}.otf");
            foreach (char c in glyphs)
                Check(font.GetGlyphIndex(22, c, 0) != 0, $"{name} is missing the character {c}");
        }
        var icons = GD.Load<Texture2D>("res://assets/tactics.svg");
        Check(icons.GetWidth() == ((int)Enum.GetValues<Glyph>().Max() + 1) * 96 && icons.GetHeight() == 96,
            "battle glyphs fit their atlas, including the double-width crown");
        Check(Conditions.Select(c => c.Flag).ToHashSet().SetEquals(Enum.GetValues<UnitFlag>()) &&
            MarkCenters.Length >= Conditions.Length + 1, "each unit flag and the diagonal order have room for an icon");
        foreach (string name in new[] { "citadel", "arena" })
        {
            var music = GD.Load<AudioStreamOggVorbis>($"res://assets/audio/{name}.ogg");
            Check(music.Loop && music.GetLength() > 0, $"looping music {name}");
        }
        foreach (string name in Enum.GetNames<Sound>())
        {
            var clip = GD.Load<AudioStreamWav>($"res://assets/audio/sfx/{name.ToLowerInvariant()}.wav");
            Check(clip.GetLength() > 0 && clip.LoopMode == AudioStreamWav.LoopModeEnum.Disabled, $"sound {name}");
        }
        var skills = GD.Load<Texture2D>("res://assets/skills.webp");
        const int side = 160;
        Check(skills.GetSize() == new Vector2(4 * side, (cards.Heroes.Count + 1) / 2 * side),
            "two heroes per row of painted skills");
        var regions = new HashSet<Rect2>();
        foreach (var hero in cards.Heroes.Values)
            foreach (var skill in new[] { hero.Active, hero.Passive }.OfType<HeroSkill>())
            {
                var cell = skill.Icon.Grow(4);
                Check(cell.Size == Vector2.One * side && regions.Add(cell) &&
                    cell.Position.X % (2 * side) == (skill.IsActive ? side : 0) && cell.Position.Y % side == 0 &&
                    new Rect2(Vector2.Zero, skills.GetSize()).Encloses(cell) &&
                    skill.IsActive == (skill == hero.Active), $"distinct square icon for {hero.Hero.Id} {skill.Name}");
            }
        var envoy = cards.Heroes["PF1_HERO_MIRROR"];
        Check(cards.Heroes["PF1_HERO_LIONESS"].Active?.Name == "暗影步" &&
            CardKeywords.Find(cards.Heroes["PF1_HERO_DRUMMER"].Passive!.Text).First().Word == "以后手进入战斗",
            "the renamed skill and the drummer's second-pass keyword reach the gallery");
        Check(envoy.Passive == null && envoy.Tokens.Length == 2 &&
            envoy.Tokens.All(c => c.IsCopy && c.Hero && c.Illustration != envoy.Hero.Illustration) &&
            envoy.Tokens[0].Illustration != envoy.Tokens[1].Illustration, "two distinct mirror portraits in the gallery");
        Check(cards.Heroes["PF1_HERO_VOID"] is { Passive: null, Active.Name: "裁决" },
            "the arbiter has judgment as its only skill");
        var keywords = CardKeywords.Find("快速施法。绿援出牌时获得+1/+1，再抽2张牌。").ToArray();
        Check(keywords.Select(k => k.Word).SequenceEqual(["快速施法", "绿援", "出牌时", "+1/+1", "抽2张牌"]),
            "adjacent keywords and numeric effects have distinct hit regions");
        var armor = CardKeywords.Find("护甲、2甲、+2甲和透甲").ToArray();
        Check(armor.Length == 4 && armor.Take(3).All(k => k.Rule == armor[0].Rule) &&
            armor[3].Word == "透甲" && armor[3].Rule.Contains("不消耗护甲"),
            "numeric armor shares the armor rule, piercing bypasses it");
        Check(CardKeywords.Find("战斗后发动攻击，战斗阶段前与小兵战斗。").Select(k => k.Word)
            .SequenceEqual(["战斗后", "发动攻击", "战斗阶段", "小兵", "战斗"]),
            "longer combat keywords take precedence over battle");
        Check(CardKeywords.Find(cards.Get("PF1_G14").Text).First() is { Word: "回合前" } window &&
            window.Rule.Contains("部署") && window.Rule.Contains("行动前") &&
            CardKeywords.Find(cards.Get("PF1_G13").Text).First().Word == "回合前" &&
            CardKeywords.Find(cards.Get("PF1_B12").Text).First().Word == "回合前" &&
            CardKeywords.Find("战前").Single().Word == "战前",
            "keywords distinguish after-deployment effects from combat triggers");
        Check(CardKeywords.Find(cards.Get("PF1_B23").Text).First().Word == "召唤后",
            "the warden explains its own arrival instead of summoning a token");
        Check(CardKeywords.Find("出牌时触发出牌效果").Select(k => k.Rule).Distinct().Count() == 1,
            "the short play label explains the same trigger");
        Check(CardKeywords.Find(cards.Get("PF1_R37").Text).Any(k => k.Word == "带伤" &&
            k.Rule == CardKeywords.Find("受伤").Single().Rule), "the fighter explains its wounded condition");
        static void CheckCaptions(string id, string text, string[] rows)
        {
            var expected = CardKeywords.Find(text).Select(k => k.Word);
            Check(rows.SelectMany(CardKeywords.Find).Select(k => k.Word).SequenceEqual(expected),
                $"keywords stay intact in {id} captions: {string.Join(" / ", rows)}");
        }
        Check(cards.All.Values.Count(c => c.Collectible) == 185 &&
            cards.Heroes.Values.All(h => h.Cards.Length is 7 or 8 &&
                h.Cards.Count(c => c.Support != null && c.Spell) == 1 &&
                h.Cards.Where(c => c.Support != null).Select(c => c.Support!.Faction).Order()
                    .SequenceEqual(Factions.Where(f => f != h.Hero.Faction).Order())),
            "each hero has one card supported by each other color");
        Check(cards.Heroes.Count == GameMatch.HeroCount && cards.Heroes.Values.All(h =>
            h.Cards.All(c => c.HeroId == h.Hero.Id) && (h.Active == null || h.Active.Cooldown >= 1)),
            "gallery groups cards by owner and shows a cooldown per active skill");
        foreach (var profile in cards.Heroes.Values)
            Check(profile.Cards.All(c => c.Faction == profile.Hero.Faction && ThemeOf(c) == ThemeOf(profile.Hero)),
                $"exclusive cards share their hero's color and effects for {profile.Hero.Id}");
        foreach (var card in cards.All.Values)
        {
            var (atlas, crop) = card.Thumbnail;
            Check(crop.Size.X == crop.Size.Y && crop.Size.X > 0 && new Rect2(Vector2.Zero, atlas.GetSize()).Encloses(crop),
                $"square thumbnail within atlas for {card.Id}");
            if (card.Hero)
            {
                var profile = cards.Heroes[card.Id];
                if (profile.Passive is { } passive) CheckCaptions(card.Id, passive.Text, passive.Caption);
                if (profile.Active is { } active)
                {
                    CheckCaptions(card.Id, active.Text, active.Caption);
                    Check(active.Text.Contains("快速施法") == GameMatch.Definitions[card.Id].Active!.Quick,
                        $"active skill quickcast matches its script on {card.Id}");
                }
                var (scene, region) = card.Illustration;
                Check(scene.ResourcePath == $"res://assets/heroes/{card.Id}.webp" && scene != atlas &&
                    scene.GetWidth() == scene.GetHeight() && region == new Rect2(Vector2.Zero, scene.GetSize()),
                    $"hero card uses the full scene separately from its thumbnail for {card.Id}");
            }
            else Check(card.Illustration == card.Thumbnail, $"non-hero uses the same art at all sizes for {card.Id}");
            Check(card.Quick == card.Text.Contains("快速施法"), $"printed quickcast matches {card.Id}");
            CheckCaptions(card.Id, card.Text, card.HandCaption);
            CheckCaptions(card.Id, card.Text, card.Caption);
            Check(string.Concat(card.HandCaption) == card.Text && card.HandCaption.Length <= 2 &&
                card.HandCaption.All(s => s[0] is not ('，' or '。')), $"full hand caption for {card.Id}");
            if (card.Support is { } support)
                Check(card.Caption.Length is 2 or 3 && card.Caption[^1].StartsWith(support.Label) &&
                    string.Concat(card.Caption).Replace("。", "") == card.Text.Replace("。", ""),
                    $"the bonus gets a separate line on {card.Id}");
        }
        foreach (var replay in Recording.Load(0).Concat(Recording.Load(1)))
            foreach (var frame in replay.Frames)
                foreach (var (_, entity) in frame.View["entities"]!.AsObject())
                    if ((string?)entity?["cardId"] is { } id && id != "__base") cards.Get(id);
    }

    private void StartUiTest()
    {
        _seed = 7001;
        _session.SaveResults = false;
        // Fixed-fps runs advance the UI clock much faster than the real-time bot timer.
        _session.BotDelayMs = 0;
        // Include the positioning lesson, its retry, two PvE openings, a full
        // match, and all hero previews including the oracle's follow-up turns.
        // Online tests also play through deployment on all seven custom board sizes.
        _testTimeout = _args.Contains("--puzzles-only") ? 450 : Arg("ranked-port") == "" ? 245 : 290;
        _steps = (_args.Contains("--puzzles-only") ? ExercisePuzzles() :
            _args.Contains("--story-only") ? ExerciseStory() :
            _args.Contains("--effects-only") ? ExerciseCasts(fullSpeed: true) :
            _args.Contains("--statuses-only") ? ExerciseUnitStatuses(fullSpeed: true) : ExerciseUi()).GetEnumerator();
        _testing = true;
    }

    private void RunUiTest()
    {
        try
        {
            if (_clock > _testTimeout) throw new TimeoutException($"UI test on {_page} · {_recording?.Name} frame {_index}");
            if (_steps!.MoveNext()) return;
            GD.Print("UI_TESTS_OK");
            _testing = false;
            QuitGame();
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

    private void ClickBox(Rect2 box, Vector2? dragTo = null) =>
        Click(box.GetCenter().X, box.GetCenter().Y, dragTo);

    private void BeginDrag(Vector2 source, Vector2 to)
    {
        _GuiInput(new InputEventMouseButton { Position = source, Pressed = true, ButtonIndex = MouseButton.Left });
        _GuiInput(new InputEventMouseMotion { Position = to });
    }

    private void Release() =>
        _GuiInput(new InputEventMouseButton { Position = _pointer, Pressed = false, ButtonIndex = MouseButton.Left });

    private static void Check(bool valid, string label)
    {
        if (!valid) throw new InvalidOperationException("UI " + label);
    }

    private IEnumerable<int> ExerciseAudio()
    {
        var music = GetNode<AudioStreamPlayer>("Citadel");
        var effects = GetNode<AudioStreamPlayer>("Effects");
        Check(music.Playing && !GetNode<AudioStreamPlayer>("Arena").Playing, "home music");
        Click(447, 725);
        yield return 0;
        Check(_page == Page.Settings, "open settings from home");
        Capture("settings");
        Click(254, 500);
        Click(502, 500);
        Check(_audio.MusicLevel == 4 && _audio.EffectsLevel == 6 && effects.Playing, "volume bars");
        Click(160, 500);
        for (int i = 0; i < 8; i++) yield return 0;
        Check(!music.Playing && effects.Playing, "mute music only");
        _Input(new InputEventKey { Keycode = Key.F8, Pressed = true });
        Check(!effects.Playing, "stop active effects on mute");
        var parent = new Node();
        AddChild(parent);
        var restored = new GameAudio(parent, Path.Combine(_testFolder!.FullName, "audio.cfg"));
        Check(restored.MusicLevel == 0 && restored.EffectsLevel == 0, "persist mute");
        restored.ToggleMusic();
        restored.ToggleEffects();
        Check(restored.MusicLevel == 4 && restored.EffectsLevel == 6, "persist levels");
        parent.QueueFree();
        _Input(new InputEventKey { Keycode = Key.F7, Pressed = true });
        Click(384, 500);
        yield return 0;
        Check(music.Playing && effects.Playing && _audio.MusicLevel == 4 && _audio.EffectsLevel == 6, "unmute");
        Click(278, 500);
        Click(526, 500);
        Click(352, 698);
        yield return 0;
        Check(_page == Page.Home, "return from settings");
    }

    private void AdjustRow(int group, int row, int delta) =>
        Click(1448 + delta * 44, CopyRowBox(group, row).GetCenter().Y);

    private Rect2 StripHero(int column) => _hits
        .Where(h => h.Card is { Hero: true } && HeroRow.HasPoint(h.Box.GetCenter()))
        .ElementAt(column).Box;

    private void WheelHeroes(MouseButton button) => _GuiInput(new InputEventMouseButton
        { Position = HeroRow.GetCenter(), ButtonIndex = button, Pressed = true });

    private IEnumerable<int> ExerciseDeckPreview()
    {
        IEnumerable<string> VisibleCards() => _hits
            .Where(h => h.Card is { Collectible: true } && DeckRows.HasPoint(h.Box.GetCenter()))
            .Select(h => h.Card!.Id);
        void Wheel(MouseButton button) => _GuiInput(new InputEventMouseButton
            { Position = DeckRows.GetCenter(), ButtonIndex = button, Pressed = true });

        var seen = VisibleCards().ToHashSet();
        Check(seen.Count == 14 && CopyRowBox(2, 0) == default, "only visible preview rows accept input");
        _GuiInput(new InputEventMouseMotion { Position = new(1278, HeroGroupBox(2).Position.Y + 22) });
        yield return 0;
        Check(DeckHoverCard()?.Id == _roster[2], "hero portrait previews its card even with rows hidden");
        _GuiInput(new InputEventMouseMotion { Position = new(1278, CopyRowBox(0, 2).GetCenter().Y) });
        yield return 0;
        Check(DeckHoverCard() == _library.Heroes[_roster[0]].Cards[2], "row portrait previews the matching card");
        Capture("deck-hover");

        for (int i = 0; i < LastDeckRow; i++) { Wheel(MouseButton.WheelDown); yield return 0; }
        seen.UnionWith(VisibleCards());
        Check(!DeckChanged && CopyRowBox(0, 6) == default && seen.SetEquals(_roster.SelectMany(GameMatch.ExclusiveCards)),
            "scrolling reaches every exclusive card without changing the deck");
        var last = _library.Heroes[_roster[2]].Cards[^1];
        int lastIndex = _library.Heroes[_roster[2]].Cards.Length - 1;
        _GuiInput(new InputEventMouseMotion { Position = new(1278, CopyRowBox(2, lastIndex).GetCenter().Y) });
        yield return 0;
        Check(DeckHoverCard() == last, "hover follows the last visible row");
        Capture("deck-scrolled");
        int end = LastDeckRow;
        AdjustRow(2, lastIndex, -1);
        yield return 0;
        Check(_composition.Copies(last.Id) == 0 && CopyRowBox(2, lastIndex) == default &&
            !VisibleCards().Contains(last.Id) && FirstDeckRow == end - 1 && FirstDeckRow == LastDeckRow,
            "removing the last copy scrolls up and removes its row");
        Click(EditorCardBox(lastIndex).GetCenter().X + 42, 816);
        yield return 0;
        for (int i = 0; i < LastDeckRow; i++) { Wheel(MouseButton.WheelUp); yield return 0; }
        Check(!DeckChanged && CopyRowBox(0, 0) != default, "restore the draft and scroll back to the first card");

        var gap = CopyRowBox(0, 1);
        float nextHeader = HeroGroupBox(1).Position.Y;
        AdjustRow(0, 1, -1);
        Check(At(gap.GetCenter()) == null, "do not reuse a stale row between clicks");
        yield return 0;
        Check(CopyRowBox(0, 1) == default && CopyRowBox(0, 2) == gap && HeroGroupBox(1).Position.Y == nextHeader - RowHeight &&
            !VisibleCards().Contains(_profile.Cards[1].Id) && At(new(1278, gap.GetCenter().Y))?.Card == _profile.Cards[2],
            "zero copies take up no space and the next row remains interactive");
        Capture("deck-zero");
        ClickBox(EditorCardBox(1), gap.GetCenter());
        yield return 0;
        Check(CopyRowBox(0, 1) == gap && CopyRowBox(0, 2) == default, "drop on a compacted row exchanges the displayed card");
        Click(EditorCardBox(2).GetCenter().X + 42, 816);
        yield return 0;
        Check(!DeckChanged && HeroGroupBox(1).Position.Y == nextHeader, "add a hidden card back from the main editor");
    }

    private IEnumerable<int> OpenEditorDecks()
    {
        if (_page == Page.Home)
        {
            Click(352, 504);
            yield return 0;
        }
        Click(1460, 74);
        yield return 0;
        Check(_page == Page.DeckEditor && _deckDialog == DeckDialog.List, "load decks in the editor");
    }

    private IEnumerable<int> ExerciseLegacyDeckName(string[] cards)
    {
        var red = _decks[Array.IndexOf(Presets, "red")];
        _deckStore.Save(new(red.Name, cards));
        EditDeck(red);
        OpenDeckList();
        ChooseDeck(Presets.Length);
        OpenDeckName();
        Check(!IsPreset && _deckName.Text == red.Name, "keep a saved name that predates the pure red preset");
        SaveDeck();
        yield return 0;
        Check(!IsPreset && _deckStore.Load(out _).Single().Cards.SequenceEqual(cards) &&
            _decks.Count == Presets.Length + 1 && _decks.Take(Presets.Length).Contains(red),
            "saving a legacy deck leaves the identically named preset intact");

        EditDeck(red);
        OpenDeckName();
        Check(_deckName.Text == "", "a preset does not inherit the custom name");
        _deckName.Text = red.Name;
        SaveDeck();
        Check(_deckDialog == DeckDialog.Name && _deckError != "", "a new deck cannot claim a reserved name");
        CancelDeckDialog();
        OpenDeckList();
        HideDeck(Presets.Length);
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(_sourceDeck == red && _deckStore.Load(out _).Count == 0, "hiding the save keeps the preset open");
        CancelDeckDialog();
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseCardCounts()
    {
        Click(470, 160);
        yield return 0;
        Click(EditorCardBox(0).GetCenter().X - 42, 816);
        yield return 0;
        Check(DeckChanged && !_composition.Ready && _composition.Copies("PF1_R01") == 1 &&
            _composition.Total("PF1_HERO_RED") == 9, "remove one copy under the card");
        Click(1390, 833);
        yield return 0;
        Check(_deckDialog == DeckDialog.Name && _deckName.Visible && SaveDeckLabel == "仅保存",
            "a short group can be named and saved without selecting it for battle");
        Capture("deck-short");
        Back();
        yield return 0;
        AdjustRow(0, 6, 1);
        yield return 0;
        Check(_composition.Ready && _composition.Copies("PF1_R03") == 2 && DeckChanged && _deckError == "",
            "add a second copy from the seventh row and clear the save warning");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm, "changing only copies needs discard confirmation");
        Back();
        yield return 0;
        ClickBox(EditorCardBox(0), CopyRowBox(0, 6).GetCenter());
        yield return 0;
        Check(!DeckChanged && _composition.Build().SequenceEqual(CurrentDeck.Cards), "undo a count change by dragging");
        Click(EditorCardBox(6).GetCenter().X + 42, 816);
        yield return 0;
        Check(SaveDeckLabel == "检查张数" && _composition.Total("PF1_HERO_RED") == 11 && _composition.Copies("PF1_R03") == 2 &&
            _composition.Copies("PF1_R01") == 2 && DeckChanged && _deckDialog == DeckDialog.None && _deckError == "",
            "plus at capacity adds one immediately without forcing a swap");
        Capture("deck-over");
        AdjustRow(0, 6, 1);
        yield return 0;
        Check(_composition.Total("PF1_HERO_RED") == 12 && _deckError == "", "keep adding from the summary");
        Click(1070, 160);
        ScrollDeck(LastDeckRow);
        yield return 0;
        Click(1390, 833);
        yield return 0;
        Check(_deckDialog == DeckDialog.None && !_deckName.Visible && _profile.Hero.Id == "PF1_HERO_RED" &&
            FirstDeckRow == 0 && _deckError.Contains(_profile.Hero.Name) && _deckError.Contains("超出 2 张") &&
            _composition.Total(_profile.Hero.Id) == 12 && _deckStore.Load(out _).Count == 0,
            "save locates the overfull hero and keeps all edits without writing");
        Capture("deck-over-save");
        AdjustRow(0, 6, -1);
        yield return 0;
        Check(_deckError == "" && !_composition.Ready, "editing clears the warning even if still over quota");
        AdjustRow(1, 2, -1);
        yield return 0;
        Click(1390, 833);
        yield return 0;
        Check(ShowDeckErrors && _deckError.Contains("超出 1 张") && _roster.Sum(_composition.Total) == 30,
            "a 30-card draft still needs ten cards per hero");
        Capture("deck-unbalanced-save");
        AdjustRow(1, 2, 1);
        yield return 0;
        AdjustRow(0, 6, -1);
        yield return 0;
        Check(!DeckChanged && _composition.Build().SequenceEqual(CurrentDeck.Cards), "undo restores the original order");
        AdjustRow(0, 4, 1);
        yield return 0;
        Click(EditorCardBox(0).GetCenter().X - 42, 816);
        yield return 0;
        Check(_composition.Copies("PF1_R17") == 4 && _composition.Total("PF1_HERO_RED") == 10 &&
            !_composition.Ready && _deckError == "", "the draft can temporarily exceed the same-card limit");
        Click(1390, 833);
        yield return 0;
        Check(_deckDialog == DeckDialog.None && _deckError.Contains(_library.Get("PF1_R17").Name) &&
            _deckError.Contains("限 3 张"), "save identifies an overused card even in a thirty-card deck");
        Capture("deck-copies-save");
        AdjustRow(0, 4, -1);
        yield return 0;
        Click(EditorCardBox(0).GetCenter().X + 42, 816);
        yield return 0;
        Check(!DeckChanged && _deckError == "", "undo the fourth copy using both sets of controls");
    }

    private IEnumerable<int> ExerciseDeckEditor()
    {
        Click(352, 504);
        while (Age < .6f) yield return 0;
        Check(_page == Page.DeckEditor && !DeckChanged && _roster.SequenceEqual(GameMatch.DeckHeroes(CurrentDeck.Cards)),
            "edit selected heroes");
        Check(!_hits.Any(h => h.Card != null && h.Box.Position.Y < 110), "editor header has no hero shortcuts");
        _GuiInput(new InputEventMouseMotion { Position = EditorCardBox(5).GetCenter() });
        yield return 0;
        Capture("deck-editor");
        ClickBox(EditorTowerButton);
        yield return 0;
        Check(_deckDialog == DeckDialog.Tower && _composition.TowerSkill == "shift", "default tower skill");
        Capture("deck-tower");
        ClickBox(DeckTowerRow(5));
        yield return 0;
        Check(_deckDialog == DeckDialog.None && DeckChanged && _composition.TowerSkill == "draw" &&
            _composition.Build().SequenceEqual(CurrentDeck.Cards), "select a tower skill without touching card order");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm, "changing only the tower skill requires discard confirmation");
        Back();
        yield return 0;
        ClickBox(EditorTowerButton);
        yield return 0;
        ClickBox(DeckTowerRow(0));
        yield return 0;
        Check(!DeckChanged, "reselecting shift undoes the edit");
        Click(1470, HeroGroupBox(0).Position.Y + 22);
        Click(1470, HeroGroupBox(0).Position.Y + 22);
        yield return 0;
        Check(_roster.Count == 2, "a rapid click cannot remove the next row");
        ClickBox(EditorAction);
        yield return 0;
        Check(DeckChanged && _roster[2] == "PF1_HERO_RED", "rejoining at the end changes the deployment order");
        Click(1278, HeroGroupBox(2).Position.Y + 22, HeroGroupBox(0).GetCenter());
        yield return 0;
        Check(_roster.SequenceEqual(["PF1_HERO_RED", "PF1_HERO_BLUE", "PF1_HERO_GREEN"]) &&
            GameMatch.DeckHeroes(_composition.Build()).SequenceEqual(_roster), "drag header to put blue in the opening pair");
        Capture("deck-order");
        Click(1278, HeroGroupBox(2).Position.Y + 22, HeroGroupBox(1).GetCenter());
        yield return 0;
        Check(!DeckChanged, "dragging back restores the original deck and copies");
        Click(1470, HeroGroupBox(2).Position.Y + 22);
        yield return 0;
        Click(1390, 833);
        Check(_roster.Count == 2 && _deckDialog == DeckDialog.Name && SaveDeckLabel == "仅保存",
            "an incomplete roster can be saved");
        Back();
        yield return 0;
        Click(1070, 160);
        yield return 0;
        ClickBox(EditorAction);
        yield return 0;
        Check(!DeckChanged, "adding back the same hero restores the draft");
        foreach (int step in ExerciseDeckPreview()) yield return step;
        foreach (int step in ExerciseCardCounts()) yield return step;
        ClickBox(StripHero(1));
        yield return 0;
        Check(!DeckChanged && _profile.Hero.Id == "PF1_HERO_BREACH", "inspect before replacing");
        Capture("deck-replace");
        BeginDrag(StripHero(1).GetCenter(), HeroGroupBox(1).GetCenter());
        yield return 0;
        Capture("deck-drag-hero");
        Release();
        yield return 0;
        Check(_roster.SequenceEqual(["PF1_HERO_RED", "PF1_HERO_BREACH", "PF1_HERO_BLUE"]) &&
            !CurrentDeck.Cards.Contains("PF1_R12"), "two red heroes, draft isolated");
        Check(_profile.Cards.Select(c => _composition.Copies(c.Id)).SequenceEqual([2, 2, 2, 1, 1, 1, 1]),
            "new heroes start with all seven cards, doubling the first three");
        Check(HasSupport(_library.Get("PF1_R33").Support!) && !HasSupport(_library.Get("PF1_R14").Support!),
            "deck support follows the replacement hero's color");
        _GuiInput(new InputEventMouseMotion { Position = EditorCardBox(1).GetCenter() });
        yield return 0;
        Capture("deck-missing-green");
        var beforeInvalid = _composition.Build();
        ClickBox(EditorCardBox(6), CopyRowBox(0, 0).GetCenter());
        yield return 0;
        Check(beforeInvalid.SequenceEqual(_composition.Build()), "a drop cannot take a card from another hero");
        BeginDrag(EditorCardBox(6).GetCenter(), CopyRowBox(1, 0).GetCenter());
        yield return 0;
        Capture("deck-exchange");
        Release();
        yield return 0;
        Check(_profile.Cards.Select(c => _composition.Copies(c.Id)).SequenceEqual([1, 2, 2, 1, 1, 1, 2]) &&
            _composition.Copies("PF1_R01") == 2, "direct swap within a full group preserves other heroes");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm, "discard confirmation");
        Back();
        yield return 0;
        Click(770, 160);
        yield return 0;
        Check(_profile.Hero.Faction == "green", "change faction");
        Capture("deck-green");
        Click(1278, HeroGroupBox(0).Position.Y + 22, HeroGroupBox(2).GetCenter());
        yield return 0;
        Check(_roster.SequenceEqual(["PF1_HERO_BLUE", "PF1_HERO_BREACH", "PF1_HERO_RED"]),
            "move the third hero into the opening pair before saving");
        ClickBox(EditorTowerButton);
        yield return 0;
        ClickBox(DeckTowerRow(5));
        yield return 0;
        Click(1390, 833);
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
        Check(saved.SequenceEqual(_composition.Build()) && saved.Count(id => id == "PF1_R12") == 2 &&
            saved.Count(id => id == "PF1_R32") == 2 && saved.Count(id => id == "PF1_R33") == 1,
            "save uses the custom quantities for all thirty cards");
        foreach (int step in OpenEditorDecks()) yield return step;
        while (Age < .5f) yield return 0;
        Capture("deck-load");
        Click(812, 392);
        yield return 0;
        Check(!IsPreset && CurrentDeck.Cards != saved && CurrentDeck.Cards.SequenceEqual(saved) &&
            CurrentDeck.TowerSkill == "draw", "reload deck and tower skill from disk");
        Back();
        yield return 0;
        Click(352, 584);
        yield return 0;
        Check(_page == Page.Gallery && _profile.Hero.Id == "PF1_HERO_BLUE", "gallery opens on the saved deck's first hero");
        Back();
        yield return 0;
        foreach (int step in OpenAiLineup()) yield return step;
        while (Age < .5f) yield return 0;
        Check(_page == Page.Lineup && _lineup!.Player == _deckIndex && _lineup.Opponent == null,
            "open with the selected save and a random AI");
        Capture("match-setup-saved");
        Click(410, 647);
        yield return 0;
        Click(516, 178);
        yield return 0;
        Click(800, 788);
        yield return 0;
        Check(CurrentDeck.Name == "纯红" && JsonNode.DeepEquals(View,
            new GameMatch("red", _seed, opponentDeck: saved, opponentTowerSkill: "draw").View(0)), "random AI uses the only save, not a preset");
        Go(Page.Home);
        yield return 0;
        foreach (int step in OpenAiLineup()) yield return step;
        Click(410, 647);
        yield return 0;
        Click(812, 392);
        yield return 0;
        Click(1106, 647);
        while (Age < .5f) yield return 0;
        Check(_deckDialog == DeckDialog.PickOpponent, "pick for the AI");
        Capture("match-pick-ai");
        Click(812, 392);
        yield return 0;
        Check(_lineup!.Opponent == Presets.Length, "pick a saved opponent explicitly");
        Click(1106, 647);
        yield return 0;
        Click(708, 761);
        yield return 0;
        Check(_lineup.Opponent == null && _deckDialog == DeckDialog.None, "random option in the AI list");
        Click(1106, 647);
        yield return 0;
        Click(1084, 178);
        yield return 0;
        Capture("match-setup-fixed");
        Click(800, 788);
        yield return 0;
        var expected = new GameMatch(seedValue: _seed, deck: saved, opponentPreset: "blue", towerSkill: "draw");
        Check(_page == Page.Match && JsonNode.DeepEquals(View, expected.View(0)), "custom deck against a chosen AI preset");
        Check(DeploymentOrder.Select(id => Face(id).Id).SequenceEqual(["PF1_HERO_BLUE", "PF1_HERO_BREACH"]),
            "saved deployment order survives loading and shuffling");
        foreach (int step in ExerciseDeckTracker()) yield return step;
        Send(new() { ["t"] = "concede" });
        while (Busy || View["winner"] == null) yield return 0;
        yield return 0;
        Click(655, 560);
        yield return 0;
        Check(JsonNode.DeepEquals(View, expected.View(0)), "rematch keeps the chosen AI preset and custom deck");
        Go(Page.Home);
        yield return 0;
        Click(352, 504);
        yield return 0;
        Check(!DeckChanged && _composition.TowerSkill == "draw" && _composition.Build().SequenceEqual(saved),
            "load the exact saved allocation and tower skill");
        int add = Array.FindIndex(_profile.Cards, card => _composition.Copies(card.Id) < GameMatch.MaxCopies);
        int remove = Array.FindIndex(_profile.Cards, card => card != _profile.Cards[add] && _composition.Copies(card.Id) > 0);
        AdjustRow(0, add, 1);
        yield return 0;
        Click(1390, 833);
        yield return 0;
        Check(ShowDeckErrors && !_deckName.Visible && _deckStore.Load(out _).Single().Cards.SequenceEqual(saved),
            "an oversized edit cannot overwrite the selected save");
        AdjustRow(0, remove, -1);
        yield return 0;
        Check(!ShowDeckErrors && _composition.Ready && DeckChanged, "choose what to remove later");
        Click(1390, 833);
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && _decks.Count == Presets.Length + 1 &&
            _deckStore.Load(out _).Single().Cards.SequenceEqual(_composition.Build()),
            "only the newest version appears in the picker");
        foreach (int step in OpenEditorDecks()) yield return step;
        Click(1067, 403);
        yield return 0;
        Check(_deckDialog == DeckDialog.History && _versions.Length == 2 &&
            _versions[1].Revision.Deck.Cards.SequenceEqual(saved) && _versions[0].Revision.Deck.Cards.SequenceEqual(_composition.Build()),
            "both versions remain in history");
        while (Age < .5f) yield return 0;
        Capture("deck-history");
        Click(754, 468);
        yield return 0;
        Check(_deckDialog == DeckDialog.None && _composition.Build().SequenceEqual(saved) && _composition.TowerSkill == "draw",
            "load an older version into the editor");
        Click(1390, 833);
        yield return 0;
        Check(_deckName.Text == "烈焰前线", "restoring retains the original name");
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && CurrentDeck.Cards.SequenceEqual(saved) &&
            _deckStore.Load(out _).Count == 1 && _deckStore.History.Length == 3,
            "restoring an older version appends without losing intermediate edits");
        foreach (int step in OpenEditorDecks()) yield return step;
        Click(1134, 392);
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(IsPreset && _deckStore.Load(out _).Count == 0, "hide returns to preset");
        Click(1128, 104);
        yield return 0;
        Check(_deckDialog == DeckDialog.History && _versions.Length == 3, "hidden versions remain accessible");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.List, "return to list from history");
        Back();
        yield return 0;
        foreach (int step in ExerciseLegacyDeckName(saved)) yield return step;
        foreach (int step in ExerciseUnfinishedDeck()) yield return step;
        Click(352, 504);
        yield return 0;
        Click(1287, 74);
        while (Age < .5f) yield return 0;
        yield return 0;
        Check(_roster.Count == 0, "new empty deck");
        Capture("deck-empty");
        foreach (int step in ExerciseHeroStrip()) yield return step;
        Back();
        yield return 0;
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && _deckIndex == 0, "discard returns to menu");
    }

    private IEnumerable<int> ExerciseUnfinishedDeck()
    {
        const string name = "烈焰计划";
        var preset = CurrentDeck;
        Click(352, 504);
        yield return 0;
        AdjustRow(0, 1, -1);
        yield return 0;
        Click(1470, HeroGroupBox(2).Position.Y + 22);
        yield return 0;
        Click(1390, 833);
        yield return 0;
        _deckName.Text = name;
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && CurrentDeck == preset && _decks[Presets.Length] is { Playable: false, Cards.Length: 19 },
            "saving a draft keeps the selected preset");
        CycleDeck(-1);
        Check(_deckIndex == Presets.Length - 1, "the online arrows skip drafts");
        CycleDeck(1);
        foreach (int step in OpenAiLineup()) yield return step;
        Check(_lineup!.RandomDecks.Length == 0 && _decks.Take(Presets.Length).Contains(OpponentDeck()),
            "random opponents use presets when all saves are drafts");
        Click(163, 563);
        yield return 0;
        Click(943, 563);
        yield return 0;
        Check(_lineup.Player == Presets.Length - 1 && _lineup.Opponent == Presets.Length - 1,
            "both lineup arrows skip drafts");
        foreach (bool opponent in new[] { false, true })
        {
            Click(opponent ? 1106 : 410, 647);
            yield return 0;
            Click(812, 406);
            yield return 0;
            Check(_deckDialog == (opponent ? DeckDialog.PickOpponent : DeckDialog.Pick) && At(new(812, 406)) == null,
                "an unfinished deck has no selectable hit area on either side");
            Back();
            yield return 0;
        }
        Go(Page.Home);
        yield return 0;
        foreach (int step in OpenEditorDecks()) yield return step;
        while (Age < .5f) yield return 0;
        Capture("deck-load-unfinished");
        Click(812, 406);
        yield return 0;
        Check(_sourceDeck?.Name == name && CurrentDeck == preset && !DeckChanged && _roster.Count == 2 &&
            _composition.Total(_roster[0]) == 9 && CopyRowBox(0, 1) == default, "reload and edit without equipping the draft");
        Click(EditorCardBox(1).GetCenter().X + 42, 816);
        yield return 0;
        Click(1070, 160);
        yield return 0;
        ClickBox(EditorAction);
        yield return 0;
        Click(1390, 833);
        yield return 0;
        Check(_deckName.Text == name && _composition.Ready && SaveDeckLabel == "保存并使用", "finish a draft under its name");
        Click(940, 570);
        yield return 0;
        Check(!IsPreset && CurrentDeck.Playable && CurrentDeck.Name == name, "the completed deck can be used");

        Click(352, 504);
        yield return 0;
        AdjustRow(0, 0, -1);
        yield return 0;
        OpenDeckName();
        _deckName.Text = "第二套";
        SaveDeck();
        yield return 0;
        Check(CurrentDeck.Name == name && _deckIndex == Presets.Length + 1, "a new draft keeps the existing custom selection");
        foreach (int step in OpenAiLineup()) yield return step;
        Check(OpponentDeck() == CurrentDeck, "only the completed save is eligible as a random opponent");
        Click(410, 647);
        while (Age < .5f) yield return 0;
        Capture("deck-unavailable");
        CancelDeckDialog();
        Go(Page.Home);
        yield return 0;
        Click(352, 504);
        yield return 0;
        AdjustRow(0, 0, -1);
        yield return 0;
        OpenDeckName();
        SaveDeck();
        yield return 0;
        Check(IsPreset && _notice.Contains(CurrentDeck.Name) && _decks[Presets.Length].Name == name && !_decks[Presets.Length].Playable,
            "replacing an active deck with a draft falls back to a preset");
        foreach (int step in OpenEditorDecks()) yield return step;
        OpenVersions(name);
        yield return 0;
        Check(_versions.Length == 3 && !_versions[0].Revision.Deck.Playable && _versions[1].Revision.Deck.Playable &&
            !_versions[2].Revision.Deck.Playable && _versions.All(v => v.Changes != null),
            "history renders changes between complete and incomplete versions");
        Back();
        yield return 0;
        for (int i = 0; i < 2; i++)
        {
            Click(1134, 392);
            yield return 0;
            Click(940, 570);
            yield return 0;
        }
        Back();
        yield return 0;
        Back();
        yield return 0;
        Check(_page == Page.Home && IsPreset && _decks.Count == Presets.Length, "hide both drafts");
    }

    private IEnumerable<int> ExerciseHeroStrip()
    {
        var first = StripHero(0).GetCenter();
        var last = StripHero(VisibleHeroes - 1).GetCenter();
        BeginDrag(last, last - new Vector2(HeroStep * .8f, 0));
        yield return 0;
        Capture("deck-hero-scroll");
        _GuiInput(new InputEventMouseMotion { Position = last - new Vector2(HeroStep, 0) });
        Release();
        for (int i = 0; i < 10; i++) yield return 0;
        Check(StripHero(0).GetCenter() == first && At(first)?.Card?.Id == "PF1_HERO_BREACH" &&
            _profile.Hero.Id == "PF1_HERO_RED" && !DeckChanged,
            "swiping over heroes scrolls without selecting or adding one");
        WheelHeroes(MouseButton.WheelLeft);
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_RED", "horizontal wheel scrolls back one hero");
        _GuiInput(new InputEventPanGesture { Position = first, Delta = new(-12, 0) });
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_RED", "trackpad stops at the first hero");
        Click(1190, 490);
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_BREACH", "right arrow advances one hero");
        _GuiInput(new InputEventMouseButton { Position = first, ButtonIndex = MouseButton.Right, Pressed = true });
        WheelHeroes(MouseButton.WheelDown);
        yield return 0;
        Check(_detail?.Id == "PF1_HERO_BREACH", "inspect a hero after scrolling");
        Back();
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_BREACH", "details block scrolling the row underneath");
        ClickBox(HeroThumb, HeroTrack.End);
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_RIDER" && At(last)?.Card?.Id == "PF1_HERO_DRUMMER",
            "dragging the scrollbar reaches the last hero");
        BeginDrag(first, first + new Vector2(180, 0));
        yield return 0;
        _GuiInput(new InputEventMouseMotion { Position = HeroGroupBox(0).GetCenter() });
        Release();
        yield return 0;
        Check(_roster.SequenceEqual(["PF1_HERO_RIDER"]) && _composition.Total(_roster[0]) == 10,
            "dragging across the row into the deck adds the original hero");
        foreach (int i in new[] { 3, 4 })
        {
            ClickBox(StripHero(i));
            yield return 0;
            ClickBox(EditorAction);
            yield return 0;
        }
        Check(_roster.SequenceEqual(["PF1_HERO_RIDER", "PF1_HERO_CHARIOT", "PF1_HERO_DRUMMER"]) &&
            _composition.Build().Length == 30, "three different same-color heroes after scrolling");
        Capture("deck-mono");
        Click(770, 160);
        yield return 0;
        Check(At(first)?.Card?.Id == "PF1_HERO_GREEN", "changing colors starts a fresh row");
        Click(1278, HeroGroupBox(2).Position.Y + 22);
        yield return 0;
        Check(_profile.Hero.Id == _roster[2] && At(last)?.Card == _profile.Hero,
            "the deck link brings an offscreen hero into view");
    }

    private Vector2 Held(string key) => _hits.Single(h => h.Source > 0 && h.Card?.Id == key).Box.GetCenter();

    private IEnumerable<int> ExerciseDeployment()
    {
        int[] heroes = Zone(Seat, "fountain");
        var initial = View.DeepClone();
        void Cancel() => _GuiInput(new InputEventMouseButton { Position = _pointer, ButtonIndex = MouseButton.Right, Pressed = true });
        Rect2 Offer(int index) => FloatingHeroHits.Single(h => h.Source == heroes[index]).Box;
        Check(DeploymentStage && _draft.Count == 0 && _projected.Count == 0 && heroes.Length == 2 &&
            Zone(1 - Seat, "fountain").Length == 2, "opening stays empty under the menu cursor with two heroes per side");
        var hand = _hits.Where(h => h.Hand).ToArray();
        Check(hand.Length == Zone(Seat, "hand").Length && FloatingHeroHits.All(h => h.Box.End.Y < AxisY),
            "opening heroes float over the empty upper row");
        Check(Enumerable.Range(0, LaneCount).All(i => At(Lane(true, i).GetCenter())?.Slot == i &&
            FloatingHeroHits.All(h => !h.Box.Intersects(DeploymentHit(i))) &&
            !TowerButton.Intersects(DeploymentHit(i)) && !PassButton.Intersects(DeploymentHit(i))),
            "every deployment target stays clear of the heroes and commands");
        Check(Enumerable.Range(0, 2).Select(i => At(PortraitBox(false, i, 2).GetCenter())?.Unit ?? 0)
            .SequenceEqual(Zone(1 - Seat, "fountain")),
            "both public starters can be inspected beside the opponent's row");
        Check(_popover == null && _hoveredCard == 0, "the menu cursor does not open a tooltip over deployment slots");
        Check(NextHero == heroes[0] && Offer(0).End.X <= Offer(1).Position.X &&
            heroes.All(hero => CanStage(hero, 4)) && DeploymentColors().SetEquals(["red", "green"]),
            "both heroes can be dragged while direct placement starts with the first");
        var locked = _hits.Where(h => h.ColorLocked).ToArray();
        Check(locked.Length == 3 && locked.All(h => h.Card?.Faction == "blue" && h.Source == 0),
            "unavailable color is marked on the hand");
        _GuiInput(new InputEventMouseMotion { Position = locked[0].Box.GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && FloatingHeroHits.All(h => !_popover.Box.Intersects(h.Box) &&
            At(h.Box.GetCenter()) == h), "inspecting a hand card leaves both floating heroes accessible");
        Capture("deploy-locked");
        _GuiInput(new InputEventMouseMotion { Position = Offer(1).GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && FloatingHeroHits.All(h => !_popover.Box.Intersects(h.Box)) &&
            _popover.Box.End.Y < DeploymentHit(4).Position.Y, "hero help keeps heroes and landing slots clear");
        Capture("deploy-stats");
        Cancel();
        yield return 0;
        Check(_detail == Face(heroes[1]) && _draft.Count == 0, "inspect a floating hero without placing it");
        Back();
        yield return 0;
        ClickBox(Offer(1));
        yield return 0;
        ClickBox(Lane(true, 4));
        yield return 0;
        Check(_draft[4] == heroes[1] && NextHero == heroes[0], "click selection overrides the default order");
        ClickBox(Lane(true, 4));
        yield return 0;
        Check(_draft.Count == 0 && FloatingHeroHits.Count() == 2, "withdrawal restores the floating hero");
        _GuiInput(new InputEventMouseMotion { Position = Lane(true, 5).GetCenter() });
        yield return 0;
        Check(_projected[5] == heroes[0] && _draft.Count == 0 && NextHero == heroes[0], "hover previews the next hero");
        Capture("deploy-pick");
        ClickBox(Lane(true, 5));
        yield return 0;
        Check(_draft[5] == heroes[0] && NextHero == heroes[1] && FloatingHeroHits.Single().Source == heroes[1] &&
            Offer(1).GetCenter().X == ScreenRect.GetCenter().X, "only the unplaced hero remains in the center");
        ClickBox(PassButton);
        PrimaryAction();
        yield return 0;
        Check(Deploying && Required == 2 && _draft.Count == 1, "cannot confirm too early");
        ClickBox(DeploymentFill);
        yield return 0;
        Check(_draft.Count == 2 && _draft[5] == heroes[0] && _draft.ContainsValue(heroes[1]) && NextHero == 0,
            "auto-complete respects manual placement");
        Capture("deploy-filled");
        ClickBox(DeploymentReset);
        yield return 0;
        Check(_draft.Count == 0 && NextHero == heroes[0], "clear placements and restart at the first hero");
        BeginDrag(Offer(0).GetCenter(), Lane(true, 1).GetCenter() + Vector2.Right * (LaneStep / 2 - 1));
        yield return 0;
        Check(_projected[1] == heroes[0] && _draft.Count == 0, "drag snaps in the gap");
        Capture("deploy-preview");
        Release();
        yield return 0;
        Check(_draft.Count == 1 && _draft[1] == heroes[0], "drop first hero");
        ClickBox(Offer(1));
        yield return 0;
        ClickBox(Lane(true, 4));
        yield return 0;
        Check(_draft.Count == 2 && _draft[4] == heroes[1], "click remaining hero before lane");
        BeginDrag(Lane(true, 1).GetCenter(), Lane(true, 4).GetCenter());
        yield return 0;
        Check(_draft[1] == heroes[0] && _projected[1] == heroes[1] && _projected[4] == heroes[0],
            "preview both ends of a swap");
        Capture("deploy-swap");
        Cancel();
        Release();
        yield return 0;
        Check(_draft[1] == heroes[0] && _draft[4] == heroes[1] && !_drag, "right-click cancels drag");
        ClickBox(Lane(true, 1), Lane(true, 4).GetCenter());
        yield return 0;
        Check(_draft[1] == heroes[1] && _draft[4] == heroes[0], "swap at capacity");
        ClickBox(Lane(true, 1), Lane(true, 6).GetCenter());
        yield return 0;
        Check(!_draft.ContainsKey(1) && _draft[6] == heroes[1], "move a drafted hero");
        ClickBox(Lane(true, 6), HandBox(2, 5).GetCenter());
        yield return 0;
        Check(_draft[6] == heroes[1], "dragging into the hand never loses a placement");
        BeginDrag(Lane(true, 4).GetCenter(), PortraitBox(true, 0, 2).GetCenter());
        yield return 0;
        Check(_draft.Count == 2 && _projected.Count == 1 && DeploymentColors().SetEquals(["red", "green"]),
            "preview withdrawal without changing the scheduled colors");
        Release();
        yield return 0;
        Check(_draft.Count == 1 && NextHero == heroes[0] && _draft[6] == heroes[1], "withdraw first without disturbing second");
        ClickBox(Lane(true, 6));
        yield return 0;
        Check(_draft.Count == 0 && _projected.Count == 0 && JsonNode.DeepEquals(View, initial),
            "withdraw by click without a lingering preview or changing match state");
        ClickBox(Offer(1), Lane(true, 4).GetCenter());
        yield return 0;
        Check(_draft[4] == heroes[1] && !DraftReady && FloatingHeroHits.Single().Source == heroes[0],
            "dragging the second hero first keeps the first hero available");
        _GuiInput(new InputEventMouseMotion { Position = Lane(true, 4).GetCenter() + Vector2.Left * 12 });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && !_popover.Box.Intersects(Offer(0)) && !_popover.Box.Intersects(PassButton),
            "a staged hero's tooltip leaves the remaining hero and confirmation reachable");
        ClickBox(Offer(0), Lane(true, 1).GetCenter());
        yield return 0;
        Check(DraftReady && !FloatingHeroHits.Any(), "no floating heroes remain when both are placed");
        _GuiInput(new InputEventMouseMotion { Position = PassButton.GetCenter() });
        for (int i = 0; i < 12; i++) yield return 0;
        Capture("deploy-ready");
    }

    private IEnumerable<int> ExerciseDeferredDeployment()
    {
        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            game.DeployHero(game.Entities[63], 4);
            game.Move(game.Create(1, "PF1_G13", "hand").Id, "board", 4);
            for (int i = 0; i < game.Slots[0].Length; i++)
                if (i != 4) game.Move(game.Create(0, "PF1_G13", "hand").Id, "board", i);
        });
        yield return 0;
        Check(Required == 0 && CanConfirmDeployment && FloatingHeroHits.Single().Source == NextHero,
            "a full board offers both deferral and replacement");
        var offer = FloatingHeroHits.Single().Box;
        Check(At(Lane(false, 4).GetCenter()) is { Unit: > 0 } && offer.Position.Y >= Lane(true, 4).End.Y &&
            _hits.Where(h => h.Hand).All(h => h.Box.Position.Y >= offer.End.Y),
            "a central opponent stays visible while the hero floats above the hand");
        BeginDrag(offer.GetCenter(), PassButton.GetCenter());
        yield return 0;
        Check(!CanConfirmDeployment && At(PassButton.GetCenter()) == null, "cannot confirm while dragging");
        Release();
        yield return 0;
        Check(CanConfirmDeployment && _draft.Count == 0 && !_handover, "dropping over confirm cancels the drag");
        ClickBox(PassButton);
        yield return 0;
        Check(_handover && Seat == 1, "confirm button submits an empty deployment on a full board");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseReturningHeroes()
    {
        Start("hotseat", ("gale", 1));
        _session.ArrangeUiTest(game =>
        {
            for (int seat = 0; seat < 2; seat++)
                Check(game.Submit(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat))).Ok, "deploy riders");
            game.Entities[63].Damage = 3;
            for (int seat = 0; seat < 2; seat++)
                Check(game.Submit(seat, new() { ["t"] = "pass" }).Ok, "trade riders");
        });
        while (Age < .8f) yield return 0;
        var rider = FloatingHeroHits.Single(h => h.Source == 63);
        Check((int)Entity(63)["damage"]! > Face(63).Health && UnitHealth(Face(63), Entity(63)) == 0 &&
            rider.Card is { Attack: 6, Health: 4 }, "overkill stops at zero and the return offer includes the queued attack");
        ClickBox(rider.Box, Lane(true, 4).GetCenter());
        yield return 0;
        Check(_draft[4] == 63 && _hits.Single(h => h.Source == 63 && h.Slot == 4).Card is { Attack: 6, Health: 4 },
            "staging the returning rider keeps the same bonus");
        Go(Page.Home);
        yield return 0;

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            game.Entities[65].RespawnAt = game.Entities[68].RespawnAt = game.Round;
            game.Entities[65].Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_DRUM_ENCH"], 63));
            game.Effects.RefreshStats();
            game.Entities[65].Damage = game.Entities[65].MaxHealth;
            // An enemy at the edge of the three-hero offer must stay visible.
            game.Move(game.Create(1, "PF1_R01", "hand").Id, "board", 1);
        });
        while (Age < .8f) yield return 0;
        var offers = FloatingHeroHits.ToArray();
        Check(offers[2].Card!.Attack == Face(65).Attack + 2 && offers[2].Card!.Health == Face(65).Health + 1,
            "deployment offers show permanent growth at full health");
        Check(offers.Length == 3 && offers.All(h => !h.Box.Intersects(Lane(false, 1)) &&
            At(h.Box.GetCenter()) == h), "all three returning heroes are clear of the opponent");
        var socket = AstrolabeBox(-1);
        Check(Zone(1 - Seat, "fountain").Length == 3 && _hits.All(h => !h.Box.Intersects(socket)) &&
            !socket.Intersects(PortraitBox(true, 0, 3).Grow(7)), "three reserve portraits fit on either side of the socket");
        _GuiInput(new InputEventMouseMotion { Position = offers[1].Box.GetCenter() });
        for (int i = 0; i < 9; i++) yield return 0;
        Check(_popover != null && offers.All(h => !_popover.Box.Grow(10).Intersects(h.Box)),
            "the middle hero's tooltip leaves both neighbors available");
        ClickBox(offers[2].Box, Lane(true, 4).GetCenter());
        yield return 0;
        Check(_draft[4] == offers[2].Source && FloatingHeroHits.Count() == 2 &&
            FloatingHeroHits.All(h => h.Box.Position.Y == offers[0].Box.Position.Y),
            "placing a hero keeps the others on the same row");
        Capture("deploy-returning");
        Go(Page.Home);
        yield return 0;

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            game.Entities[65].RespawnAt = game.Round;
            for (int side = 0; side < 2; side++)
                for (int i = 1; i <= 3; i++)
                    game.Create(side, "PF1_HERO_MIRROR", "fountain", new(i, new(3 + i, 4, 1, 0))).RespawnAt = game.Round;
        });
        while (Age < .8f) yield return 0;
        offers = FloatingHeroHits.ToArray();
        Check(offers.Length == 6 && offers.All(h => At(h.Box.GetCenter()) == h &&
            !offers.Any(other => other != h && other.Box.Intersects(h.Box))), "returning copies each have a distinct offer");
        Capture("deploy-copies");
        ClickBox(DeploymentFill);
        yield return 0;
        Check(DraftReady && _draft.Count == 6 && _draft.Values.Count(id => Face(id).IsCopy) == 3,
            "auto-fill deploys every copy as a hero");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseReplacementDeployment()
    {
        // Finish the hotseat opening with no opposing pairs. Keep a minion beside the two heroes.
        ClickBox(Lane(true, 0));
        yield return 0;
        ClickBox(Lane(true, 6));
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        Advance(3);
        yield return 0;
        ClickBox(_hits.First(hit => hit.Hand && hit.Source > 0 && hit.Card is { Spell: false }).Box,
            Lane(true, 5).GetCenter());
        yield return 0;
        for (int i = 0; i < 2; ++i)
        {
            Click(800, 575);
            Advance(3);
            PrimaryAction();
            yield return 0;
        }
        Advance(3);
        yield return 0;
        Check(Seat == 0 && NextHero == 65 && !CanStage(65, 5), "the scout blocks deployment");
        var tray = FloatingHeroHits.Single().Box;
        var lane = Lane(true, 4);
        BeginDrag(tray.GetCenter(), lane.GetCenter());
        yield return 0;
        Check(_projected[4] == 65 && _draft.Count == 0 && DeploymentHint().Contains("弹开") &&
            DeploymentColors().SetEquals(["red", "blue"]), "preview the displaced sage and loss of green");
        Capture("deploy-bounce");
        Release();
        yield return 0;
        Check(_draft[4] == 65 && (int)View["slots"]![0]![4]! == 64, "staging keeps the old hero on the public board");
        ClickBox(lane);
        yield return 0;
        Check(_draft.Count == 0 && DeploymentColors().SetEquals(["red", "green", "blue"]),
            "withdraw the replacement and recover green");
        ClickBox(tray, Lane(true, 5).GetCenter());
        yield return 0;
        Check(_draft.Count == 0 && _selected == 0, "dropping onto a minion cancels the drag");
        ClickBox(lane);
        yield return 0;
        Check(_draft[4] == 65 && DraftReady, "clicking a live hero stages its replacement");
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        yield return 0;
        Check(Seat == 1 && (int)View["slots"]![0]![4]! == 64, "the opponent still sees the old hero");
        ClickBox(Lane(true, 5));
        PrimaryAction();
        yield return 0;
        Check((int)View["slots"]![0]![4]! == 65 && (int)Entity(64)["respawnAt"]! == 3 &&
            _cues.Any(c => c.Kind == "unit_bounced" && c.Id == 64), "reveal bounces the replaced hero");
    }

    private IEnumerable<int> DeployHotseatCorners()
    {
        Start("hotseat");
        while (Age < .8f) yield return 0;
        Check(_mode == "hotseat" && Required == 2, "start three-hero hotseat");
        ClickBox(Lane(true, 0));
        yield return 0;
        ClickBox(Lane(true, 6));
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        yield return 0;
        ClickBox(Lane(true, 0));
        yield return 0;
        ClickBox(Lane(true, 6));
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        while (Busy) yield return 0;
        yield return 0;
    }

    private IEnumerable<int> ExerciseFrostfire()
    {
        yield return 0;
        foreach (int step in OpenEditorDecks()) yield return step;
        ClickBox(MixedPresetBox(Array.IndexOf(Presets, "frostfire")));
        yield return 0;
        Check(CurrentDeck.Name == "霜火" && SelectedHeroes()[1].Id == "PF1_HERO_FROST", "select the fifth preset");
        _seed = 61;
        foreach (int step in DeployHotseatCorners()) yield return step;
        _seed = 7001;
        var enemy = Lane(false, 0).GetCenter();
        foreach (string key in new[] { "PF1_B25", "PF1_R42" })
        {
            var spell = Held(key);
            Click(spell.X, spell.Y);
            while (Busy) yield return 0;
            yield return 0;
            Check(MyPrompt, "choose a frostfire target");
            _GuiInput(new InputEventMouseMotion { Position = enemy });
            yield return 0;
            if (key == "PF1_R42")
            {
                Check(_forecast!.BeforeCombat.Any(e => (string?)e["name"] == "damaged" &&
                    (int?)e["target"] == 66 && (bool?)e["piercing"] == true),
                    "preview includes the piercing damage from blue support");
                Capture("frostfire");
            }
            Click(enemy.X, enemy.Y);
            if (key == "PF1_R42")
            {
                while (Busy && !_handover) yield return 0;
                break;
            }
            while (Busy) yield return 0;
            yield return 0;
            Check(_quick && !_handover && Seat == 0 && CanPass, "quick stun allows the follow-up");
        }
        Check(_handover && Seat == 1 && (int)Entity(66)["damage"]! == 1 && (bool)Entity(66)["flags"]!["feeble"]!,
            "hand over only after both spells");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseColorDecks()
    {
        while (Age < .5f) yield return 0;
        for (int i = 0; i < GameMatch.MixedPresets.Length; i++)
        {
            foreach (int step in OpenEditorDecks()) yield return step;
            ClickBox(MixedPresetBox(i));
            yield return 0;
            Check(IsPreset && _deckIndex == i && Presets[i] == GameMatch.MixedPresets[i],
                $"load mixed lineup {GameMatch.MixedPresets[i]} from the deck list");
        }
        for (int i = 0; i < Factions.Length; i++)
        {
            foreach (int step in OpenEditorDecks()) yield return step;
            if (i == 0) Capture("color-decks");
            Click(516 + i * 284, 178);
            yield return 0;
            Check(IsPreset && Presets[_deckIndex] == Factions[i] && SelectedHeroes().All(h => h.Faction == Factions[i]),
                "each color button loads its own three heroes");
            if (Factions[i] == "green")
            {
                Check(_profile.Cards.Length == 8 && LastDeckRow + VisibleRows == 24,
                    "the green preset includes all eight cards from each hero");
                Click(EditorCardBox(7).GetCenter().X + 36, 816);
                yield return 0;
                Check(_composition.Copies(_profile.Cards[7].Id) == 2, "adjust the eighth card in the editor");
                AdjustRow(0, 7, -1);
                yield return 0;
                Check(!DeckChanged, "the eighth summary row controls the same card");
                ScrollDeck(LastDeckRow);
                yield return 0;
                Check(At(new(1278, CopyRowBox(2, 7).GetCenter().Y))?.Card == _library.Heroes[_roster[2]].Cards[7],
                    "the last card is reachable in a 24-row deck");
            }
        }

        _seed = 510; // Rime Star, Starlit Guidance, Astral Tide and Frostglass Storm.
        foreach (int step in DeployHotseatCorners()) yield return step;
        _seed = 7001;
        var cold = Held("PF1_B25");
        Click(cold.X, cold.Y);
        yield return 0;
        var target = Lane(false, 0).GetCenter();
        Click(target.X, target.Y);
        while (Busy) yield return 0;
        yield return 0;
        CheckSkillIcons();
        Check(_hits.Count(h => h.Unit == 63 && h.Skill != null && h.Click == null) == 2,
            "both of the frost mage's skills show their cooldowns");
        var guide = Held("PF1_B18");
        Click(guide.X, guide.Y);
        yield return 0;
        var frost = Lane(true, 0).GetCenter();
        _GuiInput(new InputEventMouseMotion { Position = frost });
        yield return 0;
        Check(ShowPrediction && _previewLabels[63].Any(l => l.Text == "刷新主动") &&
            _previewLabels[63].Any(l => l.Text == "刷新被动") && _forecast!.Resources[Seat] == new ResourcePreview(1, 2, 5),
            "guidance previews both refreshes and a second refund");
        Capture("refresh-preview");
        Click(frost.X, frost.Y);
        // The card reveal plays before the target's resolution batch.
        while (_pending.Count > 0) yield return 0;
        Check(_cues.Any(c => c.Label == "刷新主动") && _cues.Any(c => c.Label == "刷新被动") &&
            (int)Entity(63)["skillCooldown"]! == 0 && (int)Entity(63)["passiveCooldown"]! == 1 &&
            (int)View["players"]![Seat]!["crystals"]! == 5, "the passive triggers again as guidance resolves");
        Advance(_cues.First(c => c.Kind == "skill_refreshed").Begin + .16f - _elapsed);
        yield return 0;
        Capture("refresh-cast");
        while (Busy) yield return 0;
        yield return 0;
        CheckSkillIcons();
        Check(_hits.Any(h => h.Unit == 63 && h.Skill?.IsActive == true && h.Click != null),
            "refreshing a live skill enables its icon on the same turn");
        var tide = Held("PF1_B10");
        _GuiInput(new InputEventMouseMotion { Position = tide });
        yield return 0;
        Check(ShowPrediction && _forecast!.Resources[Seat] == new ResourcePreview(0, 1, 5) &&
            (int)View["players"]![Seat]!["crystals"]! == 5 && _history[^1].Title.Contains("冰泉"), "preview the capped refill and resulting balance");
        Capture("crystal-preview");
        Click(tide.X, tide.Y);
        while (Busy) yield return 0;
        yield return 0;
        Check(_quick && !_handover && Seat == 0 && CanPass && (int)View["players"]![0]!["crystals"]! == 5 &&
            _history[^1].Title.Contains("回1魔力"), "quick tide restores mana, records the refund and retains priority");
        Check((string?)SkillOption(64)!["reason"] == "skill_cooldown" && SkillReason(SkillOption(64)).Contains("第 3 轮恢复"),
            "the archivist's three-round cooldown includes round one");
        _session.ArrangeUiTest(game => game.Entities[64].SkillCooldown = 0);
        yield return 0;
        var starlight = _hits.Single(hit => hit.Skill?.IsActive == true && hit.Unit == 64).Box.GetCenter();
        _GuiInput(new InputEventMouseMotion { Position = starlight });
        yield return 0;
        Check(ShowPrediction && _forecast!.Resources[Seat] == new ResourcePreview(1, 1, 5),
            "at full crystals the archivist still draws, but the refund only covers his cost");
        Capture("starlight-preview");
        var storm = Held("PF1_B09");
        BeginDrag(storm, Lane(true, 4).GetCenter());
        yield return 0;
        Check(!MyPrompt && ShowPrediction && _forecast!.GroupTargets.ToHashSet().SetEquals(Zone(1, "board")),
            "the newly affordable storm previews enemies even over an empty friendly lane");
        int seq = (int)View["seq"]!;
        Release();
        Check(_handover && !Choosing && View["pendingInput"] == null && (int)View["seq"]! == seq + 1 &&
            (int)View["players"]![0]!["crystals"]! == 0, "release over the battlefield casts the storm once");
        Go(Page.Home);
    }

    private IEnumerable<int> ExerciseSpellEffects()
    {
        var game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_BLUE", "PF1_HERO_GREEN"),
            opponentDeck: GameMatch.BuildDeck("PF1_HERO_GREEN", "PF1_HERO_BLUE", "PF1_HERO_RED"));
        void Step(int side, JsonObject intent)
        {
            var batch = game.Submit(side, intent);
            Check(batch.Ok, $"P{side} {intent.ToJsonString()} · {batch.Reason}");
            Receive(game.View(0), game.Legal(0), 0, game.ProjectEvents(0, batch.Events));
        }
        _mode = "pve";
        var storm = game.Create(0, "PF1_B09", "hand");
        var ward = game.Create(1, "PF1_G07", "hand");
        var stun = game.Create(1, "PF1_B04", "hand");
        var buff = game.Create(0, "PF1_R17", "hand");
        game.Players[0].Crystals = game.Players[0].CrystalCap = storm.Cost + buff.Cost;
        game.Players[1].Crystals = game.Players[1].CrystalCap = ward.Cost + stun.Cost;
        Step(0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        Step(1, new() { ["t"] = "deploy", ["picks"] = new JsonArray(
            new JsonObject { ["hero"] = 66, ["slot"] = 3 }, new JsonObject { ["hero"] = 67, ["slot"] = 6 }) });
        Advance(3);
        Step(0, new() { ["t"] = "pass" });
        JsonObject PlayAt(Entity unit, int slot = 0) => new() { ["t"] = "play_card", ["card"] = unit.Id, ["slot"] = slot };
        Step(1, PlayAt(ward, 5));
        while (Age < .5f) yield return 0; // Let the scene fade in before sampling the effect.
        Advance(3);
        Step(0, PlayAt(storm));
        var shield = _cues.Single(c => c.Kind == "shield_broken");
        Check(_cues.Count(c => c.Kind == "bolt") == 3 && _cues.Count(c => c.Kind == "damaged") == 2 &&
            ward.Damage == 0, "storm hits each enemy once and the ward blocks all damage");
        Advance(shield.Begin - .09f);
        yield return 0;
        Check(_sounds.UnorderedItems.Any(s => s.Element == Sound.Shield && s.Priority == shield.Begin),
            "shield sound waits for impact");
        Check(DisplayUnit(ward.Id)["flags"]!["divine_shield"] != null, "shield stays until impact");
        Capture("storm");
        Advance(.22f);
        yield return 0;
        Check(!_sounds.UnorderedItems.Any(s => s.Element == Sound.Shield), "shield sound consumed at impact");
        Check(DisplayUnit(ward.Id)["flags"]!["divine_shield"] == null, "shield breaks at impact");
        Capture("shield");
        Advance(3);
        Step(1, PlayAt(stun));
        Advance(3);
        Step(1, new() { ["t"] = "respond", ["chosen"] = 64 });
        Check(_cues.Any(c => c.Kind == "stunned") && _cues.Any(c => c.Kind == "unit_moved"), "stun and push");
        Advance(.28f);
        yield return 0;
        Capture("stun");
        Advance(3);
        Step(0, PlayAt(buff));
        Advance(3);
        Step(0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(_cues.Any(c => c.Kind == "buffed"), "friendly buff");
        Advance(.4f);
        yield return 0;
        Capture("blessing");
        Advance(3);
        Go(Page.Home);

        // Lightning hits the new combat target after the pull.
        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_TEMPEST", "PF1_HERO_BLUE", "PF1_HERO_GREEN"),
            opponentDeck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_GREEN", "PF1_HERO_BLUE"));
        _mode = "pve";
        var wind = game.Create(0, "PF1_B08", "hand");
        var target = game.Create(1, "PF1_G02", "hand");
        Step(0, new() { ["t"] = "deploy", ["picks"] = new JsonArray(
            new JsonObject { ["hero"] = 63, ["slot"] = 4 }, new JsonObject { ["hero"] = 64, ["slot"] = 6 }) });
        Step(1, MatchBot.Fallback(game.View(1), game.Legal(1)));
        Advance(3);
        Step(0, new() { ["t"] = "pass" });
        Step(1, PlayAt(target, 5));
        Advance(3);
        Step(0, PlayAt(wind));
        Advance(3);
        Step(0, new() { ["t"] = "respond", ["chosen"] = target.Id });
        var pull = _cues.Single(c => c.Kind == "unit_moved");
        var lightning = _cues.Single(c => c.Kind == "damaged" && c.Source == 63);
        Check(target.Slot == 4 && Movement(pull).End == Lane(false, 4).GetCenter() && lightning.Begin >= pull.End,
            "lightning waits for the target to reach its destination");
        Advance(pull.Begin + .14f);
        yield return 0;
        Check((int)DisplayUnit(target.Id)["damage"]! == 0, "lightning waits during the pull");
        Advance(lightning.Begin - _elapsed - .08f);
        Check((int)DisplayUnit(63)["passiveUses"]! == 1, "the charge stays at one while lightning is in flight");
        Advance(lightning.Begin - _elapsed + .08f);
        yield return 0;
        Check((int)DisplayUnit(target.Id)["damage"]! == 1 && target.Damage == 1 &&
            (int)DisplayUnit(63)["passiveUses"]! == 2, "lightning hits after the move, then charges");
        Advance(3);
        Go(Page.Home);

        game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_TIGER", "PF1_HERO_STAR", "PF1_HERO_DUEL"));
        _mode = "pve";
        var burst = game.Create(0, "PF1_R42", "hand");
        for (int seat = 0; seat < 2; seat++)
            Step(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        Advance(3);
        Step(0, PlayAt(burst));
        Advance(3);
        Step(0, new() { ["t"] = "respond", ["chosen"] = 67 });
        Advance(3);
        Check(_history[^1].Title.Contains("蓝援") && _history[^1].Detail.Contains("星图馆长") &&
            game.Entities[67].Damage == 1 && game.Entities[67].IsFeeble,
            "blue support records the extra piercing hit on the chosen hero");
        Go(Page.Home);

        game = new GameMatch("spread", opponentPreset: "gale");
        _mode = "pve";
        var siege = game.Create(0, "PF1_R47", "hand");
        for (int seat = 0; seat < 2; seat++)
            Step(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        Advance(3);
        Step(0, PlayAt(siege));
        Advance(3);
        Check(PromptHint().Contains("牺牲"), "siege asks for a sacrifice");
        Step(0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(_cues.Any(c => c.Kind == "destroyed" && c.Label == "牺牲"), "sacrifice impact");
        Advance(3);
        string detail = _history.Single(h => h.Card?.Id == siege.CardId).Detail;
        Check(detail.Contains($"牺牲{Face(63).Name} · 第 1 格") && detail.Contains("基地受4伤") &&
            game.Entities[63].RespawnAt == 2, "siege records the fallen hero and actual base damage");
        Go(Page.Home);

        game = new GameMatch("gale", 434);
        _mode = "pve";
        var eagle = game.Entities[game.Zones["p0:hand"].Single(id => game.Entities[id].CardId == "PF1_R44")];
        for (int seat = 0; seat < 2; seat++)
            Step(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        Advance(3);
        Step(0, PlayAt(eagle, 4));
        Advance(3);
        Check(PromptHint().Contains("吞噬") && !Target(eagle.Id), "devour targets another ally");
        _GuiInput(new InputEventMouseMotion { Position = Lane(true, 0).GetCenter() });
        yield return 0;
        Check(ShowPrediction && _forecast!.Fallen.Contains(63) &&
            _forecast.Attacks.Any(a => a is { Seat: 0, Slot: 4, Amount: 6 }), "devour previews the captured attack");
        Step(0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(_cues.Any(c => c.Kind == "buffed" && c.Label == "+4/+4") &&
            _cues.Any(c => c.Kind == "destroyed" && c.Label == "吞噬"), "one combined devour grant");
        Advance(3);
        yield return 0;
        Check(_history.Single(h => h.Card?.Id == eagle.CardId).Detail.Contains($"吞噬{Face(63).Name}"),
            "devour records the sacrificed unit");
        Go(Page.Home);

        foreach (string code in new[] { "B40", "B21", "B59", "B55", "B60", "B24" })
        {
            game = new GameMatch("dawn", opponentPreset: "gale");
            _mode = "pve";
            var spell = game.Create(0, "PF1_" + code, "hand");
            for (int seat = 0; seat < 2; seat++)
                Step(seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            Advance(3);
            game.Players[0].Crystals = 10;
            game.Entities[64].SkillCooldown = 0;
            if (code is "B60" or "B24") game.Entities[67].BaseFlags.Add(UnitFlag.Stunned);
            game.Effects.RefreshStats();
            int targetId = code == "B55" ? 64 : 67;
            Step(0, PlayAt(spell));
            Advance(3);
            Step(0, new() { ["t"] = "respond", ["chosen"] = targetId });
            Advance(3);
            Check(_history.Single(h => h.Card?.Id == spell.CardId).Detail == $"{Face(targetId).Name} · 第 2 格",
                $"{code} records the chosen unit at its original position even when only a neighbor is affected");
            Go(Page.Home);
        }

        Start("hotseat", ("dawn", 2));
        _session.ArrangeUiTest(match =>
        {
            for (int seat = 0; seat < 2; seat++)
                Check(match.Submit(seat, MatchBot.Fallback(match.View(seat), match.Legal(seat))).Ok, "deploy dawn");
        });
        while (Age < .8f) yield return 0;
        var dawn = Held("PF1_R70");
        Click(dawn.X, dawn.Y);
        foreach (int lane in new[] { 1, 0 })
        {
            _GuiInput(new InputEventMouseMotion { Position = Lane(true, lane).GetCenter() });
            yield return 0;
            Check(ShowPrediction && _forecast!.Resources[0].Crystals == (lane == 1 ? 3 : 5) &&
                HandSupport(_selected, "blue", ["red", "blue"]) == (lane == 0),
                "the badge and mana preview both check support after the bounce");
        }
        Go(Page.Home);
    }

    private IEnumerable<int> OpenAiLineup()
    {
        Click(352, 400);
        yield return 0;
        Check(_page == Page.Modes && _lineup == null && !_draftMode && _hits.Count == 6,
            "start offers both formats, AI, network and custom play, and back");
        Click(352, 449);
        yield return 0;
        Check(_page == Page.Lineup && _lineup!.Opponent == null && !_session.CanSubmit, "choose decks before playing");
    }

    private IEnumerable<int> ExerciseMatchSetup()
    {
        foreach (int step in OpenAiLineup()) yield return step;
        while (Age < .5f) yield return 0;
        Check(_botDifficulty == BotDifficulty.Medium, "local matches default to medium difficulty");
        Capture("match-setup");
        Click(600, 105);
        yield return 0;
        Check(_botDifficulty == BotDifficulty.Easy && !_session.CanSubmit, "choose easy before starting");
        Click(800, 788);
        yield return 0;
        Check(_page == Page.Match && PlayerLabel(false) == "AI   ·   简单难度" && Presets.Any(id => JsonNode.DeepEquals(View,
            new GameMatch(Presets[0], _seed, id).View(0))), "without saves a random preset is playable");
        Go(Page.Home);
        yield return 0;

        foreach (int step in OpenAiLineup()) yield return step;
        Click(163, 563);
        yield return 0;
        Click(1437, 563);
        yield return 0;
        Check(_lineup!.Player == Presets.Length - 1 && _lineup.Opponent == 0, "cycle each side independently");
        Click(800, 105);
        yield return 0;
        Check(_botDifficulty == BotDifficulty.Medium && _lineup.Player == Presets.Length - 1 && _lineup.Opponent == 0,
            "changing difficulty preserves both decks");
        Click(1320, 647);
        yield return 0;
        Check(_lineup.Opponent == null, "return to random");
        Click(1190, 394);
        yield return 0;
        Check(_deckDialog == DeckDialog.PickOpponent, "pick from a card back");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.None && _page == Page.Lineup, "escape closes the picker first");
        Back();
        while (Age < .9f) yield return 0;
        Check(_page == Page.Modes && _lineup == null && _deckIndex == 0, "cancel discards both lineup choices");
        Capture("modes");
        Click(352, 748);
        yield return 0;
        Check(_page == Page.Home, "return from mode selection");
    }

    private IEnumerable<int> ExerciseOpening()
    {
        foreach (int step in OpenAiLineup()) yield return step;
        Check(!_autoPass && !ReadAutoPass(), "auto-pass is opt-in");
        Click(1355, 82);
        yield return 0;
        Check(_autoPass && ReadAutoPass(), "save the local PvE preference");
        Click(375, 787);
        while (Age < .5f) yield return 0;
        Check(PickingPosition && Watching && !_session.CanSubmit && Face(_selected).Id == "PF1_R26" &&
            !AutoPassing && _lessonSlot < 0, "the rider starts selected in an isolated exercise");
        int horse = _selected;
        ClickBox(Lane(true, 2));
        yield return 0;
        Check(_lessonSlot == 2 && _forecast!.SurvivorHealth[horse] == 1 && SurvivorHint()!.Contains("受伤"),
            "third lane blocks a wolf but misses the heal");
        ClickBox(Lane(true, 1));
        _GuiInput(new InputEventMouseMotion { Position = PassButton.GetCenter() });
        yield return 0;
        Check(_lessonSlot == 1 && _forecast!.SurvivorHealth[horse] == 3 && SurvivorHint()!.Contains("同根 +2"),
            "the chosen lane and passive explanation stay visible on the way to confirm");
        Capture("position-lesson");
        ClickBox(PreviewButton);
        yield return 0;
        Check(!ShowPrediction && _lessonSlot == 1, "hide the forecast while keeping the chosen position");
        ClickBox(PreviewButton);
        yield return 0;
        Check(ShowPrediction, "restore the pinned forecast");
        ClickBox(PassButton);
        while (Busy || !LastReplayFrame) yield return 0;
        yield return 0;
        Check(LessonCaption!.Contains("目标达成") && UnitHealth(Face(horse), Entity(horse)) == 3,
            "the practice round resolves the chosen placement");
        Capture("position-result");
        ClickBox(PassButton);
        yield return 0;
        Check(PickingPosition && _lessonSlot < 0 && (int)View["round"]! == 1, "retry the original position");
        ClickBox(TowerButton);
        yield return 0;
        Check(_page == Page.Lineup && _lineup!.Opponent == null && !PositionLesson, "practice preserves match choices");

        // A quick rider followed by the bird spends all five crystals. Wait
        // for a genuine bot reply before allowing the UI to submit a pass.
        _lineup!.Opponent = Array.IndexOf(Presets, "gale");
        _seed = 1643154;
        Click(800, 788);
        _seed = 7001;
        yield return 0;
        Check(!AutoPassing && DebutHint(_library.Get("PF1_B27")) == "第 2 轮部署「镜界行者」后解锁",
            "a first-round lock names the actual reserve");
        ClickBox(DeploymentFill);
        yield return 0;
        ClickBox(PassButton);
        while (!CanPass || !Active) yield return 0;
        Check(!AutoPassing, "an available action prevents auto-pass");
        ClickBox(MenuButton);
        yield return 0;
        Click(800, 375);
        yield return 0;
        Check(!_autoPass && !ReadAutoPass(), "toggle auto-pass from the match menu");
        Back();
        yield return 0;
        Play(Zone(0, "hand").Single(id => Face(id).Id == "PF1_R26"), 1);
        while (!CanPass || !Active) yield return 0;
        Play(Zone(0, "hand").Single(id => Face(id).Id == "PF1_G26"), 2);
        while (!CanPass || !Active) yield return 0;
        int seq = (int)View["seq"]!;
        Check(_current!.OnlyPass && !AutoPassing, "no automation while switched off");
        ClickBox(MenuButton);
        yield return 0;
        Click(800, 375);
        for (int i = 0; i < 14; i++) yield return 0;
        Check(_autoPass && !AutoPassing && _confirm && (int)View["seq"]! == seq, "never pass through a menu");
        Capture("auto-pass");
        Back();
        Check(AutoPassing, "only a non-closing forced pass qualifies");
        while ((int)View["round"]! == 1 || Busy) yield return 0;
        Check((int)View["seq"]! >= seq + 4 && Deploying && !AutoPassing,
            "successive forced passes return control at the next deployment");

        // Probe the other edges of the gate with real public snapshots.
        var game = new GameMatch(firstPlayer: 1);
        for (int side = 0; side < 2; side++) game.Submit(side, MatchBot.Fallback(game.View(side), game.Legal(side)));
        game.Players[0].Crystals = 0;
        game.Submit(1, new() { ["t"] = "pass" });
        Receive(game.View(0), game.Legal(0), 0, []);
        Check(Active && _current!.OnlyPass && !AutoPassing, "the pass that starts combat stays manual");
        game = new GameMatch();
        for (int side = 0; side < 2; side++) game.Submit(side, MatchBot.Fallback(game.View(side), game.Legal(side)));
        foreach (int id in game.Zones["p0:hand"].ToArray()) game.Move(id, "graveyard");
        game.Players[0].Crystals = 1;
        Receive(game.View(0), game.Legal(0), 0, []);
        Check(!AutoPassing && CanShift(63), "a tower action alone is a real choice");
        game.Players[0].Crystals = 0;
        Receive(game.View(0), game.Legal(0), 0, []);
        Check(AutoPassing, "the same board without mana can pass");
        foreach (var mode in new[] { "hotseat", "join", "host", "ranked", "watch" })
        {
            _mode = mode;
            Check(!AutoPassing, "no auto-pass in " + mode);
        }
        _mode = "pve";
        Go(Page.Home);
        yield return 0;
        foreach (int step in OpenAiLineup()) yield return step;
        Click(1355, 82);
        Go(Page.Home);
        yield return 0;
    }

    private IEnumerable<int> ExerciseHeroDraft()
    {
        int selected = _deckIndex;
        Click(352, 400);
        yield return 0;
        Click(466, 362);
        yield return 0;
        while (Age < .9f) yield return 0;
        Check(_draftMode && _lineup == null && _hits.Count == 7, "draft also offers hotseat play");
        Capture("draft-modes");
        Click(352, 659);
        while (Age < .5f) yield return 0;
        Check(_page == Page.Custom && _draftMode && _nickname.Visible && _rankedAddress.Visible,
            "custom draft opens its own sign-in screen");
        Capture("custom-login");
        Back();
        yield return 0;
        Check(_page == Page.Modes && _draftMode && !_nickname.Visible, "back preserves the selected format");
        Click(352, 761);
        while (Age < .5f) yield return 0;
        Check(_mode == "hotseat" && View["draft"] != null && !HasDeckLists, "both players begin in the public draft");
        Check(_valley.Visible && !_observatory.Visible, "draft keeps the valley behind the hero offers");
        Capture("draft-opening");
        Click(800, 390);
        yield return 0;
        Check(_detail?.Id == (string)View["draft"]!["offers"]![1]!, "read the hero without making a pick");
        Back();
        yield return 0;
        Check(_hits.Count(h => h.Card?.Hero == true) == 3 && !_hits.Any(h => h.Card?.HeroId != null),
            "draft shows only the offered heroes, without exclusive card previews");
        int[] order = [0, 1, 1, 0, 1, 0];
        int[] columns = [1, 1, 0, 2, 2, 2];
        List<string>[] teams = [[], []];
        for (int i = 0; i < order.Length; i++)
        {
            Check(Seat == order[i] && !_handover && (int)View["seq"]! == i, "public picks follow AB BA BA");
            if (i % 2 == 1)
            {
                int column = columns[i - 1];
                var taken = teams[1 - Seat][^1];
                var replacement = (string)View["draft"]!["offers"]![column]!;
                Check(replacement != taken && GameMatch.HeroColors[replacement] == GameMatch.HeroColors[taken]
                    && At(new(510 + column * 290, 390))?.Card?.Id == replacement,
                    "show the same-color replacement in the picked column");
            }
            if (i == 1) Capture("draft-refill");
            if (i == 5) Capture("draft-last");
            teams[Seat].Add((string)View["draft"]!["offers"]![columns[i]]!);
            Click(510 + columns[i] * 290, 705);
            yield return 0;
        }
        Check(_handover && _hits.Count == 1 && Seat == 0 && !HasDeckLists && (string?)View["phase"] == "draft_setup",
            "hand over to player one for private setup after public picks");
        Click(800, 575);
        yield return 0;
        Check(CanSetUpDraft && _draftOrder.SequenceEqual(teams[0]) && _draftTower == "shift" && !Deploying,
            "setup starts with the pick order and default tower");
        Capture("draft-setup");
        ClickBox(DraftHeroBox(2));
        yield return 0;
        Check(_detail?.Id == teams[0][2], "inspect a drafted hero before choosing the starters");
        Back();
        yield return 0;
        ClickBox(DraftHeroBox(0), DraftTowerRow(3).GetCenter());
        yield return 0;
        Check(_draftOrder.SequenceEqual(teams[0]) && _draftTower == "shift", "dropping outside the team cancels");
        BeginDrag(DraftHeroBox(2).GetCenter(), DraftHeroBox(0).GetCenter());
        yield return 0;
        Capture("draft-swap");
        Release();
        yield return 0;
        teams[0].Reverse();
        Check(_draftOrder.SequenceEqual(teams[0]), "drag the last pick into the starting pair");
        float hoverUntil = _clock + .3f;
        while (_clock < hoverUntil) yield return 0;
        Check(_popover != null && !_popover.Contains(new(285, 410)), "reading a hero leaves its swap button accessible");
        Capture("draft-setup-hover");
        Click(285, 410);
        yield return 0;
        (teams[0][0], teams[0][1]) = (teams[0][1], teams[0][0]);
        ClickBox(DraftTowerRow(5));
        yield return 0;
        Check(_draftOrder.SequenceEqual(teams[0]) && _draftTower == "draw" && (int)View["seq"]! == 6,
            "a swap button and tower selection edit the local setup");
        Capture("draft-ready");
        Click(800, 780);
        yield return 0;
        Check(_handover && _hits.Count == 1 && Seat == 1 && !HasDeckLists &&
            _draftOrder.SequenceEqual(teams[1]) && _draftTower == "shift", "private setup switches to a clean second seat");
        Click(800, 575);
        yield return 0;
        Click(555, 410);
        yield return 0;
        (teams[1][1], teams[1][2]) = (teams[1][2], teams[1][1]);
        ClickBox(DraftTowerRow(1));
        yield return 0;
        _Input(new InputEventKey { Keycode = Key.Space, Pressed = true });
        yield return 0;
        Check(_handover && _hits.Count == 1, "hide opening hands until player one returns");
        Click(800, 575);
        yield return 0;
        Check(Deploying && HasDeckLists && Seat == 0 && Required == 2 && (int)View["initiative"]! == 0,
            "both confirmations open first player's deployment");
        Check((string?)TowerOption["skill"] == "draw" && (string?)View["players"]![1]!["towerSkill"] == "purify",
            "both tower selections are revealed after setup");
        for (int seat = 0; seat < 2; seat++)
            Check(View["deckLists"]![seat]!["heroes"]!.AsArray().Select(id => (string)id!).SequenceEqual(teams[seat]) &&
                Zone(seat, "fountain").Select(id => Face(id).Id).SequenceEqual(teams[seat].Take(2)),
                "deck tracker and actual opening heroes follow the chosen order");
        Capture("draft-deploy");
        Back();
        yield return 0;
        Click(950, 548);
        yield return 0;
        Click(649, 568);
        yield return 0;
        Check(View["draft"] != null && (int)View["seq"]! == 0, "rematch returns to draft");
        Go(Page.Home);
        yield return 0;
        Click(352, 400);
        yield return 0;
        Click(352, 465);
        yield return 0;
        Check(_page == Page.Lineup && _lineup == null && !_session.CanSubmit && _hits.Count == 6 &&
            At(new(1355, 82))?.Click != null, "AI draft offers auto-pass and difficulty without a deck picker");
        Click(1000, 105);
        while (Age < .5f) yield return 0;
        Check(_botDifficulty == BotDifficulty.Insane && !_session.CanSubmit, "select insane for the draft");
        Capture("draft-difficulty");
        Click(800, 788);
        yield return 0;
        Check(_mode == "pve" && View["draft"] != null && PlayerLabel(false) == "AI   ·   疯狂的电脑",
            "AI draft shows the selected difficulty");
        Click(510, 705);
        while ((int)View["seq"]! < 3) yield return 0;
        Check(Seat == 0 && Legal["draft"]!.AsArray().Count == 3 && (int)View["draft"]!["round"]! == 2,
            "the player has three choices after the bot opens the second round");
        while (Age < .5f) yield return 0;
        Capture("draft-ai");
        foreach (int seq in new[] { 3, 5 })
        {
            while ((int)View["seq"]! < seq) yield return 0;
            Check(JsonNode.DeepEquals(View["draft"]!["offers"], Legal["draft"]), "all offers are legal after the bot picks");
            Click(510, 705);
            yield return 0;
        }
        Check(CanSetUpDraft && !_handover, "AI match opens setup directly for the player");
        ClickBox(DraftTowerRow(4));
        yield return 0;
        Click(800, 780);
        while (!Deploying) yield return 0;
        Check(Seat == 0 && (int)View["seq"]! == 8 && (string?)TowerOption["skill"] == "initiative",
            "bot confirms its own setup and retains the human choice");
        Back();
        yield return 0;
        Click(950, 548);
        yield return 0;
        Click(649, 568);
        yield return 0;
        Check(_botDifficulty == BotDifficulty.Insane && (int)View["seq"]! == 0,
            "draft rematch keeps the bot difficulty");
        Back();
        yield return 0;
        Click(950, 548);
        yield return 0;
        Check(View["winner"] != null && !HasDeckLists, "can concede before dealing any cards on rematch");
        Back();
        yield return 0;
        Click(352, 400);
        yield return 0;
        Click(238, 362);
        yield return 0;
        Check(_page == Page.Modes && !_draftMode && _deckIndex == selected, "draft preserves the constructed selection");
        Click(352, 455);
        yield return 0;
        Check(_botDifficulty == BotDifficulty.Insane && _lineup != null, "both formats share the last difficulty");
        Click(800, 105);
        yield return 0;
        Back();
        yield return 0;
        Back();
        yield return 0;
    }

    // Step on rendered frames so input is tested against the actual visible hit regions.
    private IEnumerable<int> ExerciseUi()
    {
        foreach (int step in ExerciseMenuLogin()) yield return step;
        while (Age < 1.1f || _loginZoom > .001f) yield return 0;
        Check(_page == Page.Home && _hits.Count == 8 && _hits.All(h => h.Card == null) && At(new(352, 657))?.Click == OpenPuzzles,
            "home offers start, story, deck editor, gallery, puzzles, guide, settings and account");
        Capture("home");
        foreach (int direction in new[] { -1, 1 })
        {
            var aim = new Vector2(.8f, .8f * direction);
            _Input(new InputEventMouseMotion { Position = (aim + Vector2.One) * ScreenRect.Size / 2 });
            float until = _clock + .38f;
            while (_clock < until) yield return 0;
            Check(_prismSky.IsVisibleInTree() && _prismGlass.GetShaderParameter("pointer").AsVector2().DistanceTo(aim) < .09f,
                "menu light follows the pointer in viewport coordinates");
            Capture(direction < 0 ? "prism-high" : "prism-low");
        }
        _Input(new InputEventMouseMotion { Position = ScreenRect.GetCenter() });
        foreach (int step in ExerciseAudio()) yield return step;
        foreach (int step in ExerciseMatchSetup()) yield return step;
        foreach (int step in ExerciseOpening()) yield return step;
        foreach (int step in ExerciseHeroDraft()) yield return step;
        foreach (int step in ExerciseRanked()) yield return step;
        foreach (int step in ExerciseRoomResume()) yield return step;
        Click(257, 725);
        while (Age < .5f) yield return 0;
        Check(_page == Page.Guide && _hits.Count == 3, "guide offers only the rules, keywords and back buttons");
        Check(!_prismSky.IsVisibleInTree(), "the animated sky only renders in the menu");
        Capture("guide");
        Back();
        yield return 0;
        foreach (int step in ExerciseDeckEditor()) yield return step;
        Click(352, 584);
        while (Age < .88f) yield return 0;
        Check(_page == Page.Gallery, "gallery");
        Capture("gallery");
        Click(1321, 421);
        yield return 0;
        Check(_detail == _profile.Hero && _hits.All(h => h.Card == null || h.Card == _detail),
            "hero details focus on the selected hero");
        Capture("hero-detail");
        Back();
        yield return 0;
        Click(360, 665);
        yield return 0;
        Check(_detail?.HeroId == _profile.Hero.Id, "inspect exclusive card");
        Capture("detail");
        Back();
        yield return 0;
        Click(563, 160);
        yield return 0;
        Capture("gallery-green");
        Click(972, 316);
        yield return 0;
        ClickBox(_hits.Single(h => h.Card?.Id == "PF1_BUD").Box);
        yield return 0;
        Check(_detail?.Id == "PF1_BUD", "inspect budling");
        Back();
        yield return 0;
        Click(915, 160);
        yield return 0;
        Check(_profile.Hero.Faction == "blue", "blue gallery");
        Capture("gallery-blue");
        var viewed = new HashSet<string>();
        var lastPreview = PreviewHeroes()[^1];
        for (int color = 0; color < Factions.Length; color++)
        {
            Click(220 + color * 344, 160);
            yield return 0;
            for (int i = 0; i < _factionHeroes.Length; i++)
            {
                if (i >= VisibleHeroes)
                {
                    WheelHeroes(MouseButton.WheelDown);
                    yield return 0;
                }
                ClickBox(StripHero(Math.Min(i, VisibleHeroes - 1)));
                yield return 0;
                Check((At(new(1265, 74)) != null) == (_profile.Active != null),
                    "only heroes with an active skill offer a preview");
                Check(_hits.Count(h => h.Card?.HeroId == _profile.Hero.Id) == _profile.Cards.Length,
                    "all exclusive cards visible");
                Check(_hits.Where(h => h.Box.Position.X > HeroRow.End.X && h.Card != null)
                    .Select(h => h.Card).SequenceEqual([_profile.Hero, .. _profile.Tokens]),
                    "gallery sidebar shows the selected hero and its own tokens");
                viewed.Add(_profile.Hero.Id);
                foreach (var hit in _hits.Where(h => h.Card is { Hero: false })) viewed.Add(hit.Card!.Id);
                Capture("hero-" + _profile.Hero.Id);
                if (_profile == lastPreview)
                    foreach (int step in ExerciseSkillPreview()) yield return step;
            }
        }
        Check(viewed.SetEquals(_library.All.Keys), "every hero, card and token reachable");
        Back();
        yield return 0;
        if (_args.Contains("--menu-only")) yield break;
        foreach (int step in ExerciseStory()) yield return step;
        // Include the casts, draws and combat animations on every puzzle board.
        _testTimeout += 15 * RankedProtocol.PuzzleCount;
        foreach (int step in ExercisePuzzles()) yield return step;
        foreach (int step in ExerciseMinionReplacement()) yield return step;
        foreach (int step in ExerciseFerry()) yield return step;
        foreach (int step in ExerciseTwilight()) yield return step;
        foreach (int step in ExerciseSpellWarnings()) yield return step;
        foreach (int step in ExerciseSynergyChoices()) yield return step;
        foreach (int step in ExerciseTowerSkills()) yield return step;
        foreach (int step in OpenAiLineup()) yield return step;
        Click(1106, 647);
        yield return 0;
        Click(460, 250);
        yield return 0;
        Check(_lineup!.Opponent == 0, "choose a fixed AI preset");
        Click(800, 788);
        while (Age < 1) yield return 0;
        Check(_page == Page.Match && Required == 2, "initial deployment");
        Check(_observatory.Visible && !_valley.Visible && _observatory.MouseFilter == MouseFilterEnum.Ignore &&
            _astrolabe != null, "the observatory sits behind the interactive board");
        var compact = AstrolabeBox(-1);
        Check(!compact.Intersects(ReserveArea) && _hits.All(h => !h.Box.Intersects(compact)),
            "the compact left socket clears the opening portraits and withdrawal area");
        Check(GetNode<AudioStreamPlayer>("Arena").Playing && !GetNode<AudioStreamPlayer>("Citadel").Playing,
            "match music after crossfade");
        var lanes = Enumerable.Range(0, LaneCount).Select(i => (Lane(false, i), Lane(true, i))).ToArray();
        var fan = _hits.Where(h => h.Hand).Select(h => (h.Box, h.Rotation)).ToArray();
        Capture("deploy");
        foreach (int step in ExerciseDeployment()) yield return step;
        ClickBox(PassButton);
        Check(!Deploying && _draft.Count == 2 && DeploymentStage, "keep own committed plan until reveal");
        while (DeploymentStage) yield return 0;
        Check(_cues.Count(RevealingOwnHero) == 2, "both staged heroes reveal in place");
        yield return 0;
        Capture("deploy-reveal");
        while (Busy || !CanPass) yield return 0;
        yield return 0;
        Check(_draft.Count == 0 && !DeploymentStage && Zone(Seat, "fountain").Length == 0 &&
            _hits.All(h => h.Card?.Hero != true || h.Box.End.Y < 600), "no third hero or hero cards after reveal");
        Check(lanes.SequenceEqual(Enumerable.Range(0, LaneCount).Select(i => (Lane(false, i), Lane(true, i)))) &&
            fan.SequenceEqual(_hits.Where(h => h.Hand).Select(h => (h.Box, h.Rotation))),
            "revealing positions preserves both battle lines and the hand fan");
        var left = AstrolabeBox(-1);
        var right = AstrolabeBox(1);
        Check(left.Size == right.Size && left.Size.X > compact.Size.X &&
            _hits.All(h => !h.Box.Intersects(left) && !h.Box.Intersects(right)),
            "both full-size astrolabes clear the board after deployment");
        Capture("match");
        Check(_forecast != null && _forecast.Attacks.Count == 4, "preview deployed heroes");
        var firstPlay = _hits.FirstOrDefault(h => h.Hand && h.Source > 0 && h.Card is { Spell: false });
        Check(firstPlay != null, "seeded playable unit");
        var from = firstPlay!.Box.GetCenter();
        Click(from.X, from.Y, Lane(true, 6).GetCenter());
        Check(View["slots"]![Seat]![6] != null, "play from hand");
        int playedAt = (int)View["seq"]!;
        _Input(new InputEventKey { Keycode = Key.D, Pressed = true });
        while (Busy || !CanPass) yield return 0;
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks && (int)View["seq"]! > playedAt,
            "the bot can act and update the tracker while it is open");
        Back();
        yield return 0;
        var move = Legal["shift"]!.AsArray().First(m => View["slots"]![Seat]![(int)m!["slot"]!] == null)!;
        int mover = (int)move["unit"]!, dest = (int)move["slot"]!;
        var source = Lane(true, (int)Entity(mover)["slot"]!).GetCenter();
        var landing = Lane(true, dest).GetCenter();
        Click(TowerButton.GetCenter().X, TowerButton.GetCenter().Y);
        yield return 0;
        Check(PickingMover, "select shift");
        Click(source.X, source.Y);
        _GuiInput(new InputEventMouseMotion { Position = landing });
        yield return 0;
        Check(Moving && _previewSlot == dest && _forecast?.Landing == dest, "shift hover");
        Capture("shift");
        _GuiInput(new InputEventMouseButton { Position = landing, ButtonIndex = MouseButton.Right, Pressed = true });
        yield return 0;
        Check(!Moving && _selected == 0 && View["slots"]![Seat]![dest] == null, "cancel move");
        Click(source.X, source.Y, landing);
        Check((int?)View["slots"]![Seat]![dest] == mover && Busy && (int?)View["players"]![Seat]!["towerUses"] == 1, "drag to shift");
        Advance(.15f);
        yield return 0;
        Capture("moving");
        while ((int)View["round"]! < 2 || Busy)
        {
            if (Active && MyPrompt) Respond(View["pendingInput"]!["options"]![0]!.DeepClone());
            else if (Active && CanPass) PrimaryAction();
            yield return 0;
        }
        yield return 0;
        Capture("round2");
        Check(Required == 1, "third hero joins on the next round");
        Click(1196, 59);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks && View["deckLists"]![Seat]!["cards"]!.AsObject().Any(pair =>
            (int)pair.Value!["total"]! > (int)pair.Value["remaining"]!), "tracker reflects cards played in round one");
        Capture("tracker-round2");
        Back();
        yield return 0;
        var readyHero = (int)Legal["deploy"]!["heroes"]![0]!;
        var bench = Zone(Seat, "fountain");
        foreach (int id in Zone(Seat, "board"))
            Check(CanStage(readyHero, (int)Entity(id)["slot"]!) == Face(id).Hero,
                "only on-board heroes can be replaced");
        foreach (var id in bench.Where(id => id != readyHero))
            Check(!Eligible(id) && _hits.All(h => h.Source != id), "resting heroes are not interactive deployment sources");
        // Run through the result dialog with both bot turns and queued animation batches.
        var bot = new MatchBot();
        for (int i = 0; i < 512 && (View["winner"] == null || Busy); i++)
        {
            if (Busy) Advance(3);
            else if (Deploying || CanPass || MyPrompt)
            {
                var action = bot.Choose(View, Legal).DeepClone().AsObject();
                if (MyPrompt && (string?)View["pendingInput"]!["kind"] == "select_target" &&
                    (int?)action["chosen"] is int target && Entity(target)["slot"] is { } slot)
                {
                    var p = Lane((int)Entity(target)["owner"]! == Seat, (int)slot).GetCenter();
                    _GuiInput(new InputEventMouseMotion { Position = p });
                    yield return 0;
                    Capture("target");
                    Click(p.X, p.Y);
                }
                else Send(action);
            }
            else _session.Tick(long.MaxValue);
            yield return 0;
        }
        Check(View["winner"] != null, "full match");
        yield return 0;
        Capture("end");
        Click(523, 294);
        yield return 0;
        Check(_battlePanel == BattlePanel.Decks, "review deck lists after the match");
        Capture("tracker-end");
        Back();
        yield return 0;
        foreach (int step in ExerciseHistory()) yield return step;
        Click(655, 560);
        yield return 0;
        Check(_page == Page.Match && Required == 2 && View["winner"] == null &&
            JsonNode.DeepEquals(View, new GameMatch(seedValue: _seed).View(0)), "rematch keeps the selected opponent");
        Go(Page.Home);
        Start("hotseat");
        yield return 0;
        ClickBox(Lane(true, 1));
        yield return 0;
        ClickBox(Lane(true, 4));
        yield return 0;
        PrimaryAction();
        yield return 0;
        Check(_handover && _hits.Count == 1 && Seat == 1 && _draft.Count == 0 && _projected.Count == 0, "hotseat privacy");
        Check(_valley.Visible && !_observatory.Visible, "handover hides the battlefield");
        _Input(new InputEventKey { Keycode = Key.D, Pressed = true });
        Check(_battlePanel == BattlePanel.None, "the handover screen keeps the new seat's deck counts private");
        Click(800, 575);
        yield return 0;
        Check(!_handover && _hits.Count > 1, "next seat");
        Check(_observatory.Visible && !_valley.Visible, "the next seat returns to the observatory");
        foreach (int step in ExerciseReplacementDeployment()) yield return step;
        Go(Page.Home);
        foreach (int step in ExerciseDeferredDeployment()) yield return step;
        foreach (int step in ExerciseReturningHeroes()) yield return step;
        foreach (int step in ExerciseSpellEffects()) yield return step;
        foreach (int step in ExerciseBreakthrough()) yield return step;
        foreach (int step in ExerciseFrostfire()) yield return step;
        foreach (int step in ExerciseHeroSkills()) yield return step;
        foreach (int step in ExerciseColorDecks()) yield return step;
        foreach (int step in ExerciseAlliance()) yield return step;
        foreach (int step in ExerciseNewSkills()) yield return step;
        foreach (int step in ExerciseCasts()) yield return step;
        foreach (int step in ExerciseUnitStatuses()) yield return step;
        foreach (int step in ExerciseCombatCues()) yield return step;
        LoadReplays();
        foreach (var replay in _replays[0])
        {
            Watch(replay.Name, 0);
            _paused = true;
            yield return 0;
            if (replay.Name == "alliance")
            {
                _paused = false;
                _nextFrame = _clock;
                _Input(new InputEventKey { Keycode = Key.D, Pressed = true });
                yield return 0;
                Check(_battlePanel == BattlePanel.Decks && _index == 0, "reading the tracker holds replay playback");
                _paused = true;
                Back();
                yield return 0;
            }
            if (replay.Name == "deploy-r1-r2")
            {
                _Input(new InputEventKey { Keycode = Key.D, Pressed = true });
                Check(!HasDeckLists && !BattleModal, "archived games without deck lists keep the count-only HUD");
            }
            while (_index < replay.Frames.Count - 1)
            {
                Advance(3);
                if (replay.Name == "alliance" && _index is 3 or 10 or 12)
                {
                    yield return 0;
                    Check(_forecast != null && Hint() == LessonCaption, "support and cooldown lesson");
                    Capture($"alliance-{_index}");
                }
                if (replay.Name == "breakthrough" && _index is 6 or 19 or 29)
                {
                    yield return 0;
                    Check(_forecast != null && Hint() == LessonCaption, "forecast and caption in lesson");
                    Capture(_index switch { 6 => "lesson-roar", 19 => "lesson-taunt", _ => "lesson-skills" });
                }
                NextStep();
                yield return 0;
                Advance(_combat ? .33f : .16f);
                yield return 0;
                if (_combat && replay.Name == "deploy-r1-r2" && _index == 3) Capture("combat");
            }
            if (replay.Name == "breakthrough")
            {
                var wolf = _cues.Single(c => c.Kind == "unit_summoned" && c.Summon is { Card: "PF1_WOLF", Armor: 1 });
                var hit = _cues.Single(c => c.Kind == "damaged" && c.Id == wolf.Id && c.Label == "透甲");
                Check(wolf.Begin >= _preRoundAt && hit.Begin >= wolf.End, "the lesson shows the armored wolf before piercing");
                Advance(hit.Begin - _elapsed + .06f);
                yield return 0;
                Capture("lesson-piercing");
                Advance(4);
                yield return 0;
                Check(LessonEnded && _forecast == null, "lesson finishes without predicting an unplayed round");
                Capture("lesson-end");
            }
            if (replay.Name == "alliance")
            {
                Advance(4);
                yield return 0;
                Capture(replay.Name + "-end");
                int original = _deckIndex;
                var play = TowerButton.GetCenter();
                Click(play.X, play.Y);
                yield return 0;
                string[] hand = ["PF1_G29", "PF1_B28", "PF1_G11", "PF1_G28", "PF1_G11"];
                Check(_mode == "pve" && !Watching && Deploying && _practice == replay.Opening &&
                    Zone(Seat, "hand").Select(id => Face(id).Id).SequenceEqual(hand),
                    "play the lesson's exact opening against a live bot");
                Go(Page.Home);
                yield return 0;
                Check(_practice == null && _deckIndex == original && _seed == 7001,
                    "practice preserves the selected deck and the default seed");
            }
        }
    }
}
