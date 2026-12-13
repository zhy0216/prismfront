using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front : Control
{
    private enum Page { Home, Guide, Gallery, DeckEditor, Replays, Ranked, Online, Waiting, Match }
    private Page _page;
    private CardLibrary _library = null!;
    private GameAudio _audio = null!;
    private MatchSession _session = null!;
    private LineEdit _address = null!;
    private string _mode = "", _notice = "";
    private int _deckIndex, _seed;
    private static readonly string[] Presets = ["concentrated", "spread", "mixed", "breakthrough", "frostfire"];
    private static readonly string[] DeckNames = ["疾袭", "万象", "均衡", "破阵", "霜火"];
    private static readonly string[] DeckNotes = ["邻位快攻", "沉默包抄", "攻城决斗", "狼群集火", "冰火连击"];
    private static readonly string[] Factions = ["red", "green", "blue"];
    private static readonly string[] FactionNames = ["燎火汗庭", "翠冠议会", "折光学府"];
    private float _clock, _entered, _noticeUntil;
    private float Age => _clock - _entered;
    private Card? _detail;
    private bool _confirm, _handover;
    private Vector2 _pointer;
    private record Hit(Rect2 Box, Action? Click, Card? Card = null, int Source = 0, int Slot = -1, int Unit = 0,
        bool DeckDrag = false, bool ColorLocked = false, bool Skill = false);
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
            _session.Status += message => Notify(message, 90);
            _address = TextField(new(552, 409, 496, 52), "主机地址", 255);
            _address.Text = "127.0.0.1";
            _deckIndex = Math.Max(0, Array.IndexOf(Presets, Arg("preset")));
            SetupDecks(command == "ui-test" ? TestDeckDirectory() : ProjectSettings.GlobalizePath("user://decks"));
            SetupRanked(_testFolder == null ? ProjectSettings.GlobalizePath("user://ranked") : Path.Combine(_testFolder.FullName, "ranked"));
            _audio = new(this, _testFolder == null ? "user://audio.cfg" : Path.Combine(_testFolder.FullName, "audio.cfg"));
            GetTree().AutoAcceptQuit = false;
            GetWindow().CloseRequested += QuitGame;
            int.TryParse(Arg("seed"), out _seed);
            LoadReplays();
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
                case "gallery": Go(Page.Gallery); break;
                case "decks": EditDeck(CurrentDeck); break;
                case "watch":
                    int seat = Arg("seat") == "1" ? 1 : 0;
                    if (Arg("file") is { Length: > 0 } path) WatchFile(path, seat);
                    else Watch(Arg("name"), seat);
                    break;
                case "ui-test": StartUiTest(); break;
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
        _audio.Stop();
        ProcessMode = ProcessModeEnum.Disabled;
        // The mixer runs in real time even when fixed-fps playback accelerates the game clock.
        await Task.Delay(120);
        if (IsInstanceValid(tree)) tree.Quit();
    }

    private void Go(Page page)
    {
        _hits.Clear();
        _pressed = null;
        _confirm = _handover = _drag = false;
        _page = page;
        _entered = _clock;
        _detail = null;
        _notice = "";
        _address.Visible = page == Page.Online;
        _rankedAddress.Visible = _nickname.Visible = page == Page.Ranked && _session.Ranked?.Connected != true;
        if (page == Page.Gallery) BrowseHeroes(CurrentDeck);
        if (page == Page.Replays)
        {
            string folder = ProjectSettings.GlobalizePath("user://matches");
            _lastMatch = Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*.json").OrderDescending(StringComparer.Ordinal).FirstOrDefault() : null;
        }
        if (page == Page.Home)
        {
            _session.Close();
            ClearBoard();
        }
    }

    private void Start(string mode)
    {
        ClearBoard();
        _mode = mode;
        Go(Page.Waiting);
        _session.Start(mode, IsPreset ? Presets[_deckIndex] : "", _seed == 0 ? Random.Shared.Next(1, int.MaxValue) : _seed,
            _address.Text, IsPreset ? null : CurrentDeck.Cards);
    }

    private void Notify(string message, float seconds = 2.6f)
    {
        _notice = message;
        _noticeUntil = _clock + seconds;
    }

    public override void _Process(double delta)
    {
        if (_library == null) return;
        float dt = (float)delta;
        _clock += dt;
        _hoverTime += dt;
        if (_page == Page.Match) Advance(dt);
        _audio.Update(dt, _page == Page.Match, _page == Page.Match && !Busy && View["winner"] != null);
        if (_testing) RunUiTest();
        if (LastReplayFrame && !Busy && _clock >= _nextFrame + 1.8f && _args.Contains("--quit-on-end"))
            QuitGame();
        QueueRedraw();
    }

    private Hit? At(Vector2 p) => _hits.FindLast(h => h.Box.HasPoint(p));

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouse mouse)
        {
            if (At(mouse.Position)?.Card != At(_pointer)?.Card) _hoverTime = 0;
            _pointer = mouse.Position;
        }
        if (ev is InputEventMouseMotion && !_drag && _pressed is { Source: > 0 } or { DeckDrag: true }
            && _pointer.DistanceTo(_pressPoint) > 9)
        {
            _audio.Play(Sound.Pick);
            _drag = true;
            _selectMover = false;
            _pendingCopy = null;
            _selected = _pressed.Source;
        }
        if (ev is not InputEventMouseButton b) return;
        var hit = At(_pointer);
        if (b is { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            if (_drag || _pendingCopy != null || _selected != 0 || _detail != null || _selectMover || _skillPrompt != null) Back();
            else if (hit?.Card is { } card)
            {
                _detail = card;
                _audio.Play(Sound.Pick);
            }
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
        // A swap choice applies to exactly one click, including a click outside the group.
        if (_pendingCopy != null && pressed?.Click != Back)
        {
            _pendingCopy = null;
            _hits.Clear();
        }
        if (_drag)
        {
            _drag = false;
            if (pressed is { DeckDrag: true, Card: { } card }) DropDeckCard(card);
            else if (_page == Page.Match && Deploying) DropHero();
            else if (hit?.Slot >= 0 && _selected > 0 && !Face(_selected).Spell) Place(hit.Slot);
            else if (_selected > 0 && Face(_selected).Spell && _pointer.Y < 625) Play(_selected, 0);
            else
            {
                _selected = 0;
                _audio.Play(Sound.Back);
            }
        }
        else if (pressed?.Click != null && pressed.Box.HasPoint(_pointer))
        {
            pressed.Click();
            if (pressed.Card != null)
            {
                if (!pressed.Skill && (_page != Page.Match || pressed.Source > 0 || _detail != null)) _audio.Play(Sound.Pick);
            }
            else if (pressed.Click != Back && pressed.Slot < 0) _audio.Play(Sound.Click);
        }
    }

    public override void _Input(InputEvent ev)
    {
        if (_audio == null || ev is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.F7) _audio.ToggleMusic();
        if (k.Keycode == Key.F8)
        {
            _audio.ToggleEffects();
            _audio.Play(Sound.Click);
        }
        if (k.Keycode == Key.Escape) Back();
        if (k.Keycode == Key.Space && _page == Page.Match && !_confirm && !_handover && !_drag && _detail == null)
            PrimaryAction();
        if (k.Keycode == Key.F11)
            DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }

    private void Back()
    {
        if (_detail != null) _detail = null;
        else if (_deckDialog != DeckDialog.None) CancelDeckDialog();
        else if (_pendingCopy != null) { _pendingCopy = null; _pressed = null; _hits.Clear(); }
        else if (_skillPrompt != null) { _skillPrompt = null; _pressed = null; _hits.Clear(); }
        else if (_drag || _selected != 0 || _selectMover)
        {
            _selected = 0;
            _previewOrigin = _pointer;
            _selectMover = _drag = false;
            _pressed = null;
        }
        else if (_page == Page.Ranked && _session.Ranked?.Board?.Queued == true) _session.Ranked.Cancel();
        else if (_page == Page.Online) Go(Page.Ranked);
        else if (_page == Page.Waiting) { _session.Close(); Go(Page.Online); }
        else if (_page == Page.DeckEditor) LeaveEditor(() => Go(Page.Home));
        else if (_page == Page.Match && _mode != "watch" && View["winner"] == null) _confirm = !_confirm;
        else if (_page == Page.Match && _mode == "ranked") ReturnToLobby();
        else Go(Page.Home);
        _audio.Play(Sound.Back);
    }

    public override void _Draw()
    {
        if (_library == null) return;
        _hits.Clear();
        Backdrop();
        switch (_page)
        {
            case Page.Home: Home(); break;
            case Page.Ranked: RankedLobby(); break;
            case Page.Online: case Page.Waiting: Online(); break;
            case Page.Guide: Guide(); break;
            case Page.Gallery: case Page.DeckEditor: HeroBrowser(); break;
            case Page.Replays: ReplayList(); break;
            case Page.Match: Battle(); break;
        }
        if (_clock < _noticeUntil && _notice != "" && _page == Page.Match && !_handover)
        {
            Panel(new(405, 102, 790, 48), Ink, Gold);
            Text(_notice, 800, 126, 20, Ivory, false);
        }
        if (_detail != null) Detail(_detail);
        if (_deckDialog != DeckDialog.None) DrawDeckDialog();
        if (Age < 0.35f) DrawRect(ScreenRect, Alpha(Ink, 1 - Age / .35f));
    }
}
