using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Prismfront;

/// <summary>The authority for local and hosted games. Remote clients never
/// instantiate the match or receive the seed, decks or other private state.</summary>
public partial class MatchSession : Node
{
    public event Action<JsonObject, JsonObject, int, JsonArray>? Snapshot;
    public event Action<string>? Status;
    public event Action<JsonObject>? Finished;
    public bool CanSubmit => _active;

    internal int BotDelayMs { get; set; } = 850;
    internal bool SaveResults { get; set; } = true;
    internal bool IsListening => _link != null && _mode is "host" or "server";

    private string _mode = "";
    private GameMatch? _game;
    private MatchBot _bot = new();
    private RoomTransport? _link;
    private int _seat;
    private readonly int[] _lastSeq = [-1, -1];
    private bool _active;
    private long _due;
    private readonly Dictionary<int, long> _missing = [];
    private JsonObject _record = new();
    private static long Now => System.Environment.TickCount64;

    public void Start(string mode, string preset, int seed, string address = "127.0.0.1", string[]? deck = null)
    {
        Close();
        _mode = mode;
        _seat = 0;
        Array.Fill(_lastSeq, -1);
        _missing.Clear();
        if (mode != "join")
        {
            _game = new GameMatch(preset, seed, deck: deck);
            _record = new()
            {
                ["bundleId"] = GameMatch.BundleId,
                ["seed"] = seed,
                ["intents"] = new JsonArray()
            };
            // Save the exact pre-shuffle order so replays survive edits and deleted saves.
            if (deck == null) _record["preset"] = preset;
            else _record["deck"] = JsonSerializer.SerializeToNode(deck);
        }
        if (mode is "pve" or "hotseat")
        {
            if (mode == "pve") _bot = new(seed: seed ^ 0x5a5a5a5a);
            Begin();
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
        _link = new RoomTransport();
        _link.Status += text =>
        {
            if (_mode == "join") _active = false;
            Status?.Invoke(text);
        };
        _link.Ready += Begin;
        _link.Resumed += seat => _missing.Remove(seat);
        _link.Lost += Lost;
        _link.Received += Receive;
        var error = mode == "join" ? _link.Join(parts[0], port) : _link.Listen(port, mode == "server");
        if (error != Error.Ok)
        {
            Close();
            Status?.Invoke(mode == "join" ? "无法连接到房主，请检查地址" : "无法建立房间，请检查端口是否被占用");
            return;
        }
        Status?.Invoke(mode == "join" ? "正在连接房主…" : $"房间已开启，等待对手加入 · UDP {port}");
    }

    public void Close()
    {
        _link?.Dispose();
        _link = null;
        _game = null;
        _active = false;
        _due = 0;
    }

    public override void _ExitTree() => Close();

    public void Submit(JsonObject intent)
    {
        if (!_active)
        {
            Status?.Invoke("对局尚未开始、已暂停或已结束");
            return;
        }
        if (intent.ContainsKey("seq") && !IsInt(intent["seq"], _lastSeq[_seat]))
        {
            Status?.Invoke("局面已变化，请重新选择");
            return;
        }
        if (_mode == "join")
            _link!.Send(_seat, new() { ["seq"] = _lastSeq[_seat], ["intent"] = intent.DeepClone() });
        else Apply(_seat, intent);
    }

    private void Begin()
    {
        if (_game!.Winner != null)
        {
            Broadcast([]);
            return;
        }
        _active = true;
        _missing.Clear();
        Status?.Invoke("");
        Broadcast([]);
    }

    private void Lost(int seat)
    {
        if (_game!.Winner != null) return;
        _active = false;
        int seconds = _game.Rules["reconnectSeconds"]!.GetValue<int>();
        _missing[seat] = Now + seconds * 1000;
        Notify(1 - seat, $"对手掉线，等待重连（{seconds} 秒）");
    }

    private void Receive(int seat, JsonObject message)
    {
        if (_mode == "join")
        {
            if (message["status"] is JsonValue status)
            {
                if (message["paused"]?.GetValue<bool>() == true) _active = false;
                Status?.Invoke(status.ToString());
            }
            else if (message["view"] is JsonObject view && message["legal"] is JsonObject legal
                && message["events"] is JsonArray events && message["seat"] is JsonValue player
                && player.TryGetValue<int>(out int id) && id is 0 or 1)
            {
                _seat = id;
                _lastSeq[id] = view["seq"]!.GetValue<int>();
                _active = view["winner"] == null;
                _link!.ReconnectSeconds = view["rules"]!["reconnectSeconds"]!.GetValue<int>();
                if (!_active) _link.Dispose();
                Status?.Invoke("");
                Snapshot?.Invoke(view, legal, id, events);
            }
            return;
        }
        if (!_active) Notify(seat, "对局尚未开始、已暂停或已结束");
        else if (!IsInt(message["seq"], _lastSeq[seat]))
        {
            Notify(seat, "局面已变化，请重新选择");
            SendSnapshot(seat, []);
        }
        else if (message["intent"] is JsonObject intent) Apply(seat, intent);
    }

    private void Notify(int seat, string text)
    {
        if (Remote(seat)) _link!.Send(seat, new() { ["status"] = text, ["paused"] = !_active });
        else Status?.Invoke(text);
    }

    private bool Remote(int seat) => _mode == "server" || (_mode == "host" && seat == 1);

    private static bool IsInt(JsonNode? node, int? expected = null) =>
        node is JsonValue v && v.TryGetValue<int>(out int n) && (expected == null || n == expected);

    // Bind identity to the connection. Reject malformed picks as a whole.
    private static JsonObject? Bind(int seat, JsonObject intent)
    {
        if (intent["t"] is not JsonValue type || !type.TryGetValue<string>(out var kind)) return null;
        JsonObject action = new() { ["t"] = kind, ["player"] = seat };
        switch (kind)
        {
            case "pass" or "concede": break;
            case "shift" when IsInt(intent["unit"]) && IsInt(intent["slot"]):
                action["unit"] = intent["unit"]!.DeepClone();
                action["slot"] = intent["slot"]!.DeepClone();
                break;
            case "play_card" when IsInt(intent["card"]) && IsInt(intent["slot"]):
                action["card"] = intent["card"]!.DeepClone();
                action["slot"] = intent["slot"]!.DeepClone();
                break;
            case "deploy" when intent["picks"] is JsonArray picks:
                var sanitized = new JsonArray();
                foreach (var pick in picks)
                {
                    if (pick is not JsonObject || !IsInt(pick["hero"]) || !IsInt(pick["slot"])) return null;
                    sanitized.Add(new JsonObject
                    {
                        ["hero"] = pick["hero"]!.DeepClone(),
                        ["slot"] = pick["slot"]!.DeepClone()
                    });
                }
                action["picks"] = sanitized;
                break;
            case "respond" when intent.TryGetPropertyValue("chosen", out var chosen)
                && (chosen == null || IsInt(chosen) || chosen.GetValueKind() == JsonValueKind.String):
                action["chosen"] = chosen?.DeepClone();
                break;
            default: return null;
        }
        return action;
    }

    private void Apply(int seat, JsonObject intent, string? reason = null)
    {
        var action = Bind(seat, intent);
        if (action == null)
        {
            Notify(seat, "无效操作");
            return;
        }
        var result = _game!.Submit(seat, action);
        if (!result.Ok)
        {
            Notify(seat, "操作无效 · " + result.Reason);
            return;
        }
        _record["intents"]!.AsArray().Add(action);
        if (_game.Winner != null)
        {
            _active = false;
            _record["winner"] = JsonSerializer.SerializeToNode(_game.Winner);
            _record["reason"] = reason ?? (action["t"]!.ToString() == "concede" ? "concede" : "base_destroyed");
            _record["seq"] = _game.Seq;
            _record["round"] = _game.Round;
            if (SaveResults) Save();
            Broadcast(result.Events);
            Finished?.Invoke(_record);
        }
        else if (_link != null && action["t"]!.ToString() == "deploy" && _game.Phase == "deploy")
        {
            // Each seat may submit against its own last projection. Do not
            // reset the other player's draft or the shared deploy clock.
            SendSnapshot(seat, []);
        }
        else Broadcast(result.Events);
    }

    private void Broadcast(JsonArray events)
    {
        _due = 0;
        if (_link != null)
        {
            if (_active) _due = Now + _game!.Rules["actionSeconds"]!.GetValue<int>() * 1000;
            SendSnapshot(1, events);
            SendSnapshot(0, events);
            return;
        }
        int actor = MatchBot.Actor(_game!);
        if (_mode == "hotseat" && actor >= 0) _seat = actor;
        else if (_mode == "pve" && actor == 1) _due = Now + BotDelayMs;
        SendSnapshot(_seat, events);
    }

    private void SendSnapshot(int seat, JsonArray events)
    {
        var view = _game!.View(seat);
        if (_link != null) view["actionSecondsLeft"] = (int)Math.Max(0, (_due - Now + 999) / 1000);
        _lastSeq[seat] = _game.Seq;
        var legal = _game.Legal(seat);
        var projected = _game.ProjectEvents(seat, events);
        if (Remote(seat))
            _link!.Send(seat, new() { ["seat"] = seat, ["view"] = view, ["legal"] = legal, ["events"] = projected });
        else Snapshot?.Invoke(view, legal, seat, projected);
    }

    public override void _Process(double delta)
    {
        _link?.Poll();
        if (_game == null || _game.Winner != null) return;
        Tick(Now);
    }

    internal void Tick(long now)
    {
        foreach (var (seat, deadline) in _missing)
            if (now >= deadline)
            {
                Apply(seat, new() { ["t"] = "concede" }, "disconnect_timeout");
                return;
            }
        if (!_active || _due == 0 || now < _due) return;
        _due = 0;
        if (_mode == "pve") Apply(1, _bot.Choose(_game!.View(1), _game.Legal(1)));
        else if (_game!.Phase == "deploy")
        {
            for (int seat = 0; seat < 2 && _game.Phase == "deploy"; seat++)
                if (!_game.Deployed[seat]) Apply(seat, MatchBot.Fallback(_game.View(seat), _game.Legal(seat)), "timeout");
        }
        else
        {
            int actor = MatchBot.Actor(_game);
            Apply(actor, MatchBot.Fallback(_game.View(actor), _game.Legal(actor)), "timeout");
        }
    }

    private void Save()
    {
        try
        {
            string folder = ProjectSettings.GlobalizePath("user://matches");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{_record["seed"]}.json");
            File.WriteAllText(path, _record.ToJsonString(new() { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("无法保存战报 " + e.Message);
        }
    }
}
