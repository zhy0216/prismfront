using Godot;
using System.Text.Json.Nodes;
#if GODOT_WEB
using System.Runtime.InteropServices.JavaScript;
#endif

namespace Prismfront;

public partial class Front : Control
{
    private enum Page { Home, Modes, Settings, Lineup, Guide, Gallery, DeckEditor, Ranked, Custom, Online, Waiting, Story, Puzzles, PuzzleLineup, Dialogue, Match }
    private Page _page;
    private CardLibrary _library = null!;
    private GameAudio _audio = null!;
    private MatchSession _session = null!;
    private LineEdit _address = null!;
    private string _mode = "", _notice = "";
    private bool _draftMode;
    private int _deckIndex, _seed;
    private (string Preset, int Seed)? _practice;
    private static readonly string[] Factions = GameMatch.ColorPresets;
    private static readonly string[] Presets = GameMatch.PresetNames;
    private static readonly string[] DeckNames = [
        "疾袭", "万象", "均衡", "破阵", "霜火", "赤痕", "逐风", "铜壁", "雷鸣", "破晓", "护送", "暮星",
        "纯红", "纯绿", "纯蓝"
    ];
    private static readonly string[] DeckNotes = [
        "邻位突击", "沉默换位", "攻城决斗", "狼群集火", "冰霜追击",
        "负伤追击", "换位归阵", "重甲反攻", "灵芽雷暴", "暗影步决斗", "清道换防", "落星合击",
        "英雄攻城", "小兵守线", "回魔清场"
    ];
    private const float PageFade = .35f;
    private float _clock, _entered, _noticeUntil;
    private float Age => _clock - _entered;
    private Card? _detail;
    private bool _confirm, _handover;
    private record Hit(Rect2 Box, Action? Click, Card? Card = null, int Source = 0, int Slot = -1, int Unit = 0,
        bool DeckDrag = false, bool ColorLocked = false, HeroSkill? Skill = null, int HandId = 0, float Rotation = 0,
        Rect2? Extension = null, Entity? Preview = null)
    {
        public bool Hand => HandId > 0;
        public int DetailUnit => Hand ? HandId : Unit;
        public bool Contains(Vector2 point) => RotatedHit(Box, Rotation, point) || Extension?.HasPoint(point) == true;
    }
    private readonly List<Hit> _hits = [];
    private Hit? _pressed;
    private Vector2 _pressPoint;
    private float _hoverTime;
    private bool _drag;
    private readonly string[] _args = OS.GetCmdlineUserArgs();

    public override void _Ready()
    {
        try
        {
            string? command = _args.FirstOrDefault();
            if (command is "sim" or "online" or "replay" or "play" or "test-session" or "test-ranked" or "server")
            {
                AddChild(new SessionCli());
                return;
            }
            if (command is "ir-validate" or "ir-print" or "ir-diff")
            {
                CardTools.Run(_args);
                GetTree().Quit();
                return;
            }
            if (command == "test")
            {
                RulesTests.Run();
                EffectsTests.Run();
                CardToolsTests.Run();
                DeckStoreTests.Run();
                CardTools.Run(["ir-validate"]);
                VerifyAssets();
                GD.Print("PRISMFRONT_TESTS_OK");
                GetTree().Quit();
                return;
            }
            _library = new();
            SetupArt();
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            _session = new();
            AddChild(_session);
            _session.Snapshot += Receive;
            _session.Status += message =>
            {
                if (message.Length > 0) _plannedSpell = null;
                if (!_session.CanSubmit) _clockPausedAt ??= System.Environment.TickCount64;
                Notify(message, _session.Ranked is { Room: not null } or { Rooms: not null } ? 6 : 90);
            };
            _address = TextField(new(552, 409, 496, 52), "主机地址", 255);
            _address.Text = "127.0.0.1";
            _deckIndex = Math.Max(0, Array.IndexOf(Presets, Arg("preset")));
            SetupDecks(command == "ui-test" ? TestDeckDirectory() : ProjectSettings.GlobalizePath("user://decks"));
            SetupRanked(_testFolder == null ? ProjectSettings.GlobalizePath("user://ranked") : Path.Combine(_testFolder.FullName, "ranked"));
            _audio = new(this, _testFolder == null ? "user://audio.cfg" : Path.Combine(_testFolder.FullName, "audio.cfg"));
            _autoPass = ReadAutoPass();
            GetTree().AutoAcceptQuit = false;
            GetWindow().CloseRequested += QuitGame;
            GetWindow().FocusEntered += () => { if (_page is Page.Story or Page.Puzzles) RequestStorySync(); };
            int.TryParse(Arg("seed"), out _seed);
            _draftMode = _args.Contains("--draft");
            if (command == "pve")
                _botDifficulty = Arg("difficulty") switch
                {
                    "easy" => BotDifficulty.Easy,
                    "" or "medium" => BotDifficulty.Medium,
                    "insane" => BotDifficulty.Insane,
                    _ => throw new ArgumentException("--difficulty 可选 easy、medium 或 insane")
                };
            switch (command)
            {
                case "pve":
                case "hotseat":
                case "host":
                case "join":
                    if (Arg("address") != "") _address.Text = Arg("address");
                    Start(command);
                    break;
                case "ranked":
                    if (Arg("address") != "") _rankedAddress.Text = Arg("address");
                    if (Arg("name") != "") _nickname.Text = Arg("name");
                    Go(Page.Ranked);
                    ConnectRanked();
                    break;
                case "story": OpenStory(); break;
                case "puzzles": OpenPuzzles(); break;
                case "gallery": Go(Page.Gallery); break;
                case "decks": EditDeck(CurrentDeck); break;
                case "watch":
                    int seat = Arg("seat") == "1" ? 1 : 0;
                    if (Arg("file") is { Length: > 0 } path) WatchFile(path, seat);
                    else
                    {
                        LoadReplays();
                        Watch(Arg("name"), seat);
                    }
                    break;
                case "ui-test": StartUiTest(); break;
                default: OfferMenuLogin(); break;
            }
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private string Arg(string key) => _args.FirstOrDefault(x => x.StartsWith($"--{key}="))?[(key.Length + 3)..] ?? "";

    private async void QuitGame()
    {
        if (ProcessMode == ProcessModeEnum.Disabled) return;
        var tree = GetTree();
        UpdateReconnect(leaving: true);
        _audio.Stop();
        ProcessMode = ProcessModeEnum.Disabled;
        // The mixer runs in real time even when fixed-fps playback accelerates the game clock.
        await Task.Delay(120);
        if (IsInstanceValid(tree)) tree.Quit();
    }

    private void Go(Page page)
    {
        _hits.Clear();
        _heroGrab = null;
        _popover = null;
        _pressed = null;
        _confirm = _handover = _drag = false;
        if (_page == Page.Match && page == Page.Home)
        {
            UpdateReconnect(leaving: true);
            if (_mode == "join" && View["winner"] == null) _roomSeat = _session.GuestSeat;
        }
        // The three menu views share a backdrop and crest. Only animate their entrance once.
        if (!IsMenu(_page) || !IsMenu(page)) _entered = _clock;
        if (page == Page.DeckEditor) _editorReturn = _page == Page.Custom ? Page.Custom : Page.Home;
        _page = page;
        if (page == Page.Home)
        {
            UpdateAccountLabel();
            _assembledPuzzle = null;
        }
        _world.Visible = page is not (Page.Match or Page.Story or Page.Puzzles or Page.PuzzleLineup or Page.Dialogue);
        if (page is Page.Home or Page.Modes) ReleaseStoryScene();
        _prismSky.Visible = IsMenu(page);
        _detail = null;
        _detailPreview = null;
        _notice = "";
        _address.Visible = page == Page.Online;
        HideRoomFields();
        _rankedAddress.Visible = _nickname.Visible = (page is Page.Ranked or Page.Custom) && ShowLobbyFields;
        if (page == Page.Gallery)
        {
            if (PreviewingSkill) ClearBoard(); // Keep the hero and scroll position from the preview.
            else BrowseHeroes(CurrentDeck);
        }
        if (page is Page.Home or Page.Modes or Page.Story or Page.Puzzles or Page.PuzzleLineup or Page.Dialogue)
        {
            _lineup = null;
            _session.Close();
            ClearBoard();
        }
    }

    private void Start(string mode, (string Preset, int Seed)? practice = null)
    {
        ClearBoard();
        _mode = mode;
        Go(Page.Waiting);
        _practice = practice;
        int seed = practice?.Seed ?? (_seed == 0 ? Random.Shared.Next(1, int.MaxValue) : _seed);
        if (practice is { } opening)
            _session.Start(mode, opening.Preset, seed, difficulty: _botDifficulty);
        else if (_draftMode || mode == "join")
            _session.Start(mode, "", seed, _address.Text, draft: _draftMode, difficulty: _botDifficulty);
        else
        {
            var opponent = OpponentDeck();
            _session.Start(mode, IsPreset ? Presets[_deckIndex] : "", seed,
                _address.Text, deck: IsPreset ? null : CurrentDeck.Cards, opponentDeck: opponent?.Cards,
                towerSkill: CurrentDeck.TowerSkill, opponentTowerSkill: opponent?.TowerSkill, difficulty: _botDifficulty);
        }
    }

    private void Notify(string message, float seconds = 2.6f)
    {
        _notice = message;
        _noticeUntil = _clock + seconds;
    }

    public override void _ExitTree()
    {
        _deckSync?.Dispose();
        _storySync?.Dispose();
    }

    public override void _Process(double delta)
    {
        if (_library == null) return;
        float dt = (float)delta;
        _clock += dt;
        _hoverTime += dt;
        UpdateReconnect();
        PollDeckSync();
        PollStorySync();
        if (_page == Page.Match)
        {
            Advance(dt);
            // Submit only from the frame loop, never recursively from a session snapshot.
            if (AutoPassing && _elapsed >= _duration + .3f && _pressed == null && !_drag) PrimaryAction();
        }
        if (_page is Page.DeckEditor or Page.Gallery) SettleHeroes(dt);
        _audio.Update(dt, _page == Page.Match, _page == Page.Match && !Busy && View["winner"] != null);
        if (_testing) RunUiTest();
        UpdateBackdrop(dt);
        if (LastReplayFrame && !Busy && _clock >= _nextFrame + 1.8f && _args.Contains("--quit-on-end"))
            QuitGame();
#if GODOT_WEB
        // Keep processing input and sync while Godot reuses the static canvas commands.
        if (_drawnPuzzles is { } previous && _hits.Count > 0 && previous == CurrentPuzzleFrame) return;
#endif
        QueueRedraw();
    }

    private static bool RotatedHit(Rect2 box, float angle, Vector2 point) =>
        box.HasPoint(angle == 0 ? point : box.GetCenter() + (point - box.GetCenter()).Rotated(-angle));

    private Hit? At(Vector2 p)
    {
        var hit = _hits.FindLast(h => h.Contains(p));
        // A lifted card can overlap a unit between mouse motion and redraw.
        // Give the board the same priority as Rack() during that transition.
        if (hit is { Hand: true, Extension: not null } && p.Y <= Lane(true, 0).End.Y)
            return _hits.FindLast(h => h.Unit > 0 && h.Contains(p)) ?? hit;
        return hit;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouse mouse && CardHoverInput(mouse)) return;
        if (_page is Page.DeckEditor or Page.Gallery && HeroScrollInput(ev)) return;
        if (_page == Page.DeckEditor && DeckScrollInput(ev)) return;
        if (ev is InputEventMouseMotion && !_drag && _pressed is { Source: > 0 } or { DeckDrag: true }
            && _pointer.DistanceTo(_pressPoint) > 9)
        {
            _audio.Play(Sound.Pick);
            _drag = true;
            if (_pressed.Hand) PrepareCard(_pressed.Source);
            else _selected = _pressed.Source;
        }
        if (ev is not InputEventMouseButton b) return;
        var hit = At(_pointer);
        if (b is { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            if (_drag || _detail != null || Choosing && _battlePanel == BattlePanel.None) Back();
            else if (hit?.Card is { } card)
            {
                (_detailUnit, _detailPreview) = (hit.DetailUnit, hit.Preview);
                _detail = card;
                _hits.Clear();
                _audio.Play(Sound.Pick);
            }
            else if (_battlePanel != BattlePanel.None) Back();
            return;
        }
        if (_battlePanel == BattlePanel.History && _detail == null &&
            b is { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown })
        {
            ScrollHistory(b.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            return;
        }
        if (b.ButtonIndex != MouseButton.Left) return;
        if (b.Pressed)
        {
            _pressPoint = _pointer;
            _pressed = hit;
            _drag = false;
            return;
        }
        var pressed = _pressed;
        _pressed = null;
        if (_drag)
        {
            _drag = false;
            if (pressed is { DeckDrag: true, Card: { } card })
            {
                if (_page == Page.Match) DropDraftHero(card);
                else DropDeckCard(card);
            }
            else if (_page == Page.Match && Deploying) DropHero();
            else if (_cardPrompt != null && HoveredChoice() is { } target) Respond(target);
            else if (HoveredSpellTarget() is int other) Respond(other);
            else if (hit?.Slot >= 0 && Accepts(hit.Slot)) Place(hit.Slot);
            else if (InstantSpellSelected && OverBattlefield) Play(_selected, 0);
            else if (_selected != 0) Back();
        }
        else if (pressed?.Click != null && pressed.Contains(_pointer))
        {
            (_detailUnit, _detailPreview) = (pressed.DetailUnit, pressed.Preview);
            pressed.Click();
            if (_detail != null) _hits.Clear();
            if (pressed.Card != null)
            {
                if (pressed.Skill == null && (_page != Page.Match || pressed.Source > 0 || _detail != null)) _audio.Play(Sound.Pick);
            }
            else if (pressed.Click != Back && pressed.Slot < 0) _audio.Play(Sound.Click);
        }
        else if (pressed == null && hit == null && _page == Page.Match && Choosing && !DeploymentStage && !BattleModal) Back();
    }

    public override void _Input(InputEvent ev)
    {
        if (ev is InputEventMouse mouse)
            _prismTarget = (mouse.Position * 2 / ScreenRect.Size - Vector2.One).Clamp(-Vector2.One, Vector2.One);
        if (_audio == null || ev is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.F7) _audio.ToggleMusic();
        if (k.Keycode == Key.F8)
        {
            _audio.ToggleEffects();
            _audio.Play(Sound.Click);
        }
        if (k.Keycode == Key.Escape) { Back(); return; }
        if (_detail == null && HandleStoryKey(k.Keycode)) return;
        if (_page == Page.Match && !_drag && k.Keycode == Key.D && (HasDeckLists || HasPuzzleDeck))
        {
            if (_battlePanel == BattlePanel.Decks && _detail == null) Back();
            else if (!BattleModal) OpenDeckTracker();
        }
        if (_page == Page.Match && !_drag && !BattleModal)
        {
            if (k.Keycode == Key.Space && !Choosing) PrimaryAction();
            if (k.Keycode == Key.P) TogglePreview();
            if (PreviewingSkill && k.Keycode is Key.Left or Key.Right)
                CyclePreview(k.Keycode == Key.Left ? -1 : 1);
        }
        if (k.Keycode == Key.F11) ToggleFullscreen();
    }

    private static bool Fullscreen => DisplayServer.WindowGetMode() is
        DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;

    private static void ToggleFullscreen() => DisplayServer.WindowSetMode(Fullscreen
        ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);

    private void Back()
    {
        _popover = null;
        _hoverTime = 0;
        if (_page == Page.Match)
        {
            _hits.Clear();
            _pressed = null;
        }
        if (_heroGrab != null) { _heroGrab = null; _pressed = null; }
        else if (_detail != null) _detail = null;
        else if (_spellWarning != null) _spellWarning = null;
        else if (_battlePanel != BattlePanel.None) _battlePanel = BattlePanel.None;
        else if (_confirm) _confirm = false;
        else if (_deckDialog != DeckDialog.None) CancelDeckDialog();
        else if (_addressBeforeSettings != null) CloseLoginSettings();
        else if (_registration != "") BackToEmail();
        else if (_emailProfile != null) EndEmail();
        else if (_drag || Choosing)
        {
            ResetPlanning();
            _selected = 0;
            _previewOrigin = _pointer;
            _drag = false;
            _pressed = null;
        }
        else if (_page == Page.Custom && _session.Ranked is { Room: not null } room) room.LeaveRoom();
        else if (_page == Page.Ranked && _session.Ranked?.Board?.Queued == true) _session.Ranked.Cancel();
        else if (_page == Page.Ranked) Go(_rankedReturn);
        else if (_page is Page.Lineup or Page.Custom) Go(Page.Modes);
        else if (_page == Page.Online) Go(Page.Ranked);
        else if (_page == Page.Waiting) { _session.Close(); Go(Page.Online); }
        else if (_page == Page.DeckEditor) LeaveEditor(FinishDeckEdit);
        else if (_page == Page.PuzzleLineup && _lineupHint > 0) CloseLineupHint();
        else if (_page == Page.PuzzleLineup) ShowPuzzles(_puzzleIndex);
        else if (_page == Page.Dialogue || StoryBattle && View["winner"] != null) ReturnToLevels();
        else if (PositionLesson) { ClearBoard(); Go(Page.Lineup); }
        else if (PreviewingSkill) Go(Page.Gallery);
        else if (_page == Page.Match && _mode != "watch" && View["winner"] == null) _confirm = true;
        else if (_page == Page.Match && _mode == "ranked") ReturnToLobby();
        else Go(Page.Home);
        _audio.Play(Sound.Back);
    }

#if GODOT_WEB
    // Rebuilding the catalogue's polygons creates hundreds of WebGL objects per frame.
    // Art and cloud progress can arrive independently of pointer and keyboard input.
    private readonly record struct PuzzleFrame(int Index, Vector2 Pointer, Texture2D? Scene,
        StoryProgress Progress, string Sync, bool SaveFailed);
    private PuzzleFrame? _drawnPuzzles;
    private PuzzleFrame? CurrentPuzzleFrame => _page == Page.Puzzles && Age >= PageFade
        && _detail == null && _deckDialog == DeckDialog.None
        ? new(_puzzleIndex, _pointer, _storyScene, _storyProgress, StorySyncStatus, _storySaveFailed) : null;

    private (string Mode, string Phase) _webStage;

    // Publish before drawing, even if this is the first frame that never finishes.
    // Only fixed categories cross the bridge. Never send a view or a room identifier.
    private (string Mode, string Phase) WebStage()
    {
        if (_page != Page.Match) return _page switch
        {
            Page.Ranked => ("ranked", "lobby"),
            Page.Custom => ("custom", "lobby"),
            Page.Story => ("story", "select"),
            Page.Dialogue => ("story", "dialogue"),
            Page.Puzzles => ("puzzle", "select"),
            Page.PuzzleLineup => ("puzzle", "lineup"),
            Page.Lineup => ("menu", "lineup"),
            Page.Gallery => ("menu", "gallery"),
            Page.DeckEditor => ("menu", "deck"),
            Page.Waiting => ("menu", "waiting"),
            _ => ("menu", "menu")
        };
        string mode = _mode switch
        {
            "ranked" => _customInfo != null ? "custom" : "ranked",
            "pve" or "hotseat" or "story" or "puzzle" => _mode,
            "watch" => "replay",
            _ => "unknown"
        };
        if (_current == null) return (mode, "waiting");
        if (Busy) return (mode, _combat ? "combat" : "animation");
        if (View["winner"] != null) return (mode, "over");
        if (Prompt != null) return (mode, "choice");
        if (View["phase"] is JsonValue value && value.TryGetValue<string>(out var phase) &&
            phase is "draft" or "draft_setup" or "deploy" or "actions") return (mode, phase);
        return (mode, "unknown");
    }

    private void PublishWebStage()
    {
        if (!OperatingSystem.IsBrowser()) return;
        var stage = WebStage();
        if (stage == _webStage) return;
        _webStage = stage;
        try
        {
            JSHost.GlobalThis.SetProperty("prismMode", stage.Mode);
            JSHost.GlobalThis.SetProperty("prismPhase", stage.Phase);
        }
        catch (JSException) { } // Never interrupt rendering for diagnostics.
    }
#endif

    public override void _Draw()
    {
        if (_library == null) return;
#if GODOT_WEB
        PublishWebStage();
        _drawnPuzzles = CurrentPuzzleFrame;
#endif
        _hits.Clear();
        _keywords.Clear();
        Backdrop();
        switch (_page)
        {
            case Page.Home: case Page.Modes: case Page.Settings: MainMenu(); break;
            case Page.Story: DrawChapters(); break;
            case Page.Puzzles: DrawPuzzles(); break;
            case Page.PuzzleLineup: DrawPuzzleLineup(); break;
            case Page.Dialogue: DrawDialogue(); break;
            case Page.Lineup: DrawLineup(); break;
            case Page.Ranked: case Page.Custom: MultiplayerLobby(); break;
            case Page.Online: case Page.Waiting: Online(); break;
            case Page.Guide: Guide(); break;
            case Page.Gallery: case Page.DeckEditor: HeroBrowser(); break;
            case Page.Match: Battle(); break;
        }
        if (_clock < _noticeUntil && _notice != "" && _page == Page.Match && !BattleModal)
            BattleToast(_notice);
        if (_detail != null)
        {
            if (_page == Page.Match) InspectCard(_detail);
            else Detail(_detail);
        }
        if (_deckDialog != DeckDialog.None) DrawDeckDialog();
        DrawCardHelp();
        if (_page == Page.Match) DrawBattleClock();
        if (Age < PageFade) DrawRect(ScreenRect, Alpha(Ink, 1 - Age / PageFade));
    }
}
