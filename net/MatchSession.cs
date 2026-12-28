using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Prismfront;

/// <summary>Godot adapter. Remote clients never instantiate the authoritative game.</summary>
public partial class MatchSession : Node
{
    public event Action<JsonObject, JsonObject, int, JsonArray>? Snapshot;
    public event Action<string>? Status;
    public event Action<JsonObject>? Finished;
    public bool CanSubmit { get; private set; }

    internal int BotDelayMs { get; set; } = 850;
    internal bool SaveResults { get; set; } = true;
    internal bool IsListening => _link != null && _mode is "host" or "server";
    internal RoomSeat? GuestSeat => _link?.GuestSeat;
    internal bool Joining => _mode == "join" && _link?.Active == true;

    internal RankedClient? Ranked { get; private set; }

    internal RankedClient NewRankedClient()
    {
        Close();
        _mode = "ranked";
        Ranked = new();
        Ranked.Received += Receive;
        return Ranked;
    }

    internal void ConnectRanked(RankedProfile profile, string directory, TimeSpan resumeFor = default) =>
        NewRankedClient().Connect(profile, directory, resumeFor);

    private string _mode = "";
    private MatchAuthority? _authority;
    private IDisposable? _botWorker;
    private RoomTransport? _link;
    private int _seat, _seq;
    private JsonObject _record = new();
    internal StoryRun? Story { get; private set; }

    internal void StartStory(StoryPuzzle puzzle)
    {
        Close();
        _mode = "story";
        Story = new(puzzle);
        PublishStory([]);
    }

    internal void UndoStory()
    {
        if (Story is not { CanUndo: true }) return;
        Story.Undo();
        PublishStory([]);
    }

    // Keep the same sequence checks and response protocol as a live board.
    // A chapter has no remote peer, bot, clock, match record or rating.
    private void PublishStory(JsonArray events)
    {
        var game = Story!.Game;
        _seat = 0;
        _seq = game.Seq;
        CanSubmit = game.Winner == null;
        Snapshot?.Invoke(game.View(0), game.Legal(0), 0, game.ProjectEvents(0, events));
    }

    public void Start(string mode, string preset, int seed, string address = "127.0.0.1",
        string[]? deck = null, string[]? opponentDeck = null,
        string towerSkill = GameMatch.DefaultTowerSkill, string? opponentTowerSkill = null, bool draft = false,
        BotDifficulty difficulty = BotDifficulty.Medium)
    {
        Close();
        _mode = mode;
        if (mode != "join")
        {
            var game = new GameMatch(preset, seed, deck: deck, opponentDeck: opponentDeck,
                towerSkill: towerSkill, opponentTowerSkill: opponentTowerSkill, draft: draft);
            int botSeed = seed ^ 0x5a5a5a5a;
            _authority = new(game, mode,
                mode == "pve" ? Bot.LocalBot.Create(botSeed, difficulty) : null) { BotDelayMs = BotDelayMs };
#if GODOT_WEB
            if (OperatingSystem.IsBrowser() && mode == "pve" && BotDelayMs > 0 &&
                Bot.BrowserBot.TryOpen(botSeed, difficulty) is { } worker)
            {
                _botWorker = worker;
                _authority.BotWorker = worker.Choose;
            }
#endif
            _authority.Output += (seat, packet) =>
            {
                if (mode == "server" || mode == "host" && seat == 1) _link!.Send(seat, packet);
                else Receive(packet);
            };
            _authority.Accepted += Record;
            _authority.Finished += () =>
            {
                StopWorker();
                Finished?.Invoke(_record);
            };
            _record = new()
            {
                ["bundleId"] = GameMatch.BundleId,
                ["rulesVersion"] = GameMatch.RulesVersion,
                ["seed"] = seed,
                ["intents"] = new JsonArray()
            };
            // Draft decks come from the seed, picks and both setup confirmations.
            if (draft) _record["draft"] = true;
            else
            {
                if (deck == null) _record["preset"] = preset;
                else _record["deck"] = JsonSerializer.SerializeToNode(deck);
                if (opponentDeck != null) _record["opponentDeck"] = JsonSerializer.SerializeToNode(opponentDeck);
            }
        }
        if (mode is "pve" or "hotseat")
        {
            _authority!.Begin();
            return;
        }

        var parts = address.Trim().Split(':');
        int port = RoomTransport.DefaultPort;
        if (parts.Length > 2 || (parts.Length == 2 && !int.TryParse(parts[1], out port))
            || port is < 1 or > 65535 || (mode == "join" && string.IsNullOrWhiteSpace(parts[0])))
        {
            Status?.Invoke("请填写主机名或 IPv4 地址，可附加端口号");
            return;
        }
        OpenRoom(parts[0], port);
    }

    internal void Rejoin(RoomSeat seat)
    {
        Close();
        _mode = "join";
        OpenRoom(seat.Address, seat.Port, seat);
    }

    private void OpenRoom(string address, int port, RoomSeat? resume = null)
    {
        _link = new RoomTransport();
        _link.Status += text =>
        {
            if (_mode == "join") CanSubmit = false;
            Status?.Invoke(text);
        };
        if (_authority != null)
        {
            _link.Ready += _authority.Begin;
            _link.Resumed += _authority.Resumed;
            _link.Lost += _authority.Lost;
            _link.Received += _authority.Receive;
        }
        else _link.Received += (_, message) => Receive(message);
        var error = _mode == "join" ? _link.Join(address, port, resume)
            : _link.Listen(port, _mode == "server", _authority!.Game.Phase == "draft");
        if (error != Error.Ok)
        {
            Close();
            Status?.Invoke(_mode == "join" ? "无法连接到房主，请检查地址" : "无法建立房间，请检查端口是否被占用");
            return;
        }
        Status?.Invoke(_mode == "join" ? "正在连接房主…" : $"房间已开启，等待对手加入 · UDP {port}");
    }

    private void StopWorker()
    {
        _botWorker?.Dispose();
        _botWorker = null;
    }

    public void Close()
    {
        Story = null;
        Ranked?.Dispose();
        Ranked = null;
        _link?.Dispose();
        _link = null;
        _authority?.CancelBot();
        StopWorker();
        _authority = null;
        CanSubmit = false;
    }

    public override void _ExitTree() => Close();

    public void Submit(JsonObject intent)
    {
        if (!CanSubmit)
        {
            Status?.Invoke("对局尚未开始、已暂停或已结束");
            return;
        }
        if (intent.ContainsKey("seq") && (intent["seq"] is not JsonValue value
            || !value.TryGetValue<int>(out int n) || n != _seq))
        {
            Status?.Invoke("局面已变化，请重新选择");
            return;
        }
        if (Story != null)
        {
            var result = Story.Submit(intent);
            if (result.Ok) PublishStory(result.Events);
            else Status?.Invoke("这个行动无法完成，请重新选择");
            return;
        }
        JsonObject message = new() { ["seq"] = _seq, ["intent"] = intent.DeepClone() };
        if (Ranked != null) Ranked.Send(message);
        else if (_mode == "join") _link!.Send(_seat, message);
        else _authority!.Receive(_seat, message);
    }

    private void Receive(JsonObject message)
    {
        bool paused = (bool?)message["paused"] == true;
        if (message["status"] is JsonValue status)
        {
            if (paused) CanSubmit = false;
            Status?.Invoke(status.ToString());
        }
        else if (message["view"] is JsonObject view && message["legal"] is JsonObject legal
            && message["events"] is JsonArray events && message["seat"] is JsonValue player
            && player.TryGetValue<int>(out int id) && id is 0 or 1)
        {
            _seat = id;
            _seq = (int)view["seq"]!;
            CanSubmit = !paused && view["winner"] == null;
            if (_mode == "join")
            {
                _link!.ReconnectSeconds = (int)view["rules"]!["reconnectSeconds"]!;
                if (view["winner"] != null) _link.Dispose();
            }
            Status?.Invoke("");
            Snapshot?.Invoke(view, legal, id, events);
        }
    }

    public override void _Process(double delta)
    {
        Ranked?.Poll();
        _link?.Poll();
        Tick(System.Environment.TickCount64);
    }

    internal void Tick(long now) => _authority?.Tick(now);

    private void Record(JsonObject action, string? reason)
    {
        _record["intents"]!.AsArray().Add(action);
        var game = _authority!.Game;
        if (game.Winner == null) return;
        if (game.Round > 0)
        {
            _record["towerSkill"] = game.Players[0].TowerSkill;
            _record["opponentTowerSkill"] = game.Players[1].TowerSkill;
        }
        _record["winner"] = JsonSerializer.SerializeToNode(game.Winner);
        _record["reason"] = reason;
        _record["seq"] = game.Seq;
        _record["round"] = game.Round;
        if (SaveResults) Save();
    }

    private void Save()
    {
        try
        {
            string folder = ProjectSettings.GlobalizePath("user://matches");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{_record["seed"]}.json");
            File.WriteAllText(path, _record.ToJsonString(new() { WriteIndented = true }));
            if (OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("无法保存战报 " + e.Message);
        }
    }
}
