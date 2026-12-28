using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Polled on the game thread. A re-login restores an existing seat but
/// never silently requeues a player after a lost lobby connection.</summary>
internal sealed class RankedClient(string disconnectMessage = "连接已断开，请检查服务器地址后重新连接") : IDisposable
{
    public event Action<JsonObject>? Received;
    public event Action? MatchExpired;
    public event Action<RankedProfile>? SignedIn;
    public event Action<RankedProfile>? LoggedOut;
    public event Action? RoomMembershipChanged;
    public Ranking? Board { get; private set; }
    public RoomListing[]? Rooms { get; private set; }
    public RoomState? Room { get; private set; }
    public bool CustomMatch { get; private set; }
    public bool Connected { get; private set; }
    public bool Connecting => !Connected && (_socket != null || _retryAt != 0);
    public bool Pending { get; private set; }
    public bool Playing => _playing;
    public int ReconnectSeconds => _grace;
    public RankedProfile Profile { get; private set; } = null!;

    private WebSocketPeer? _socket;
    private string _endpoint = "", _hello = "", _directory = "";
    private Action<JsonObject>? _reply;
    private bool _sentHello, _playing;
    private int _grace = 90;
    private long _attemptUntil, _retryAt, _reconnectUntil, _lastPacket, _nextPing;
    private static long Now => System.Environment.TickCount64;

    public void Connect(RankedProfile profile, string directory, TimeSpan resumeFor = default)
    {
        try
        {
            Profile = profile;
            _directory = directory;
            _endpoint = profile.Endpoint();
            _hello = new JsonObject
            {
                ["name"] = profile.Name, ["key"] = profile.Key(directory),
                ["version"] = RankedProtocol.Version, ["bundle"] = GameMatch.BundleId, ["variableSlots"] = true
            }.ToJsonString();
            if (resumeFor > TimeSpan.Zero)
            {
                // The old socket may still be closing. Retry as for a dropped match.
                _playing = true;
                _reconnectUntil = Now + (long)resumeFor.TotalMilliseconds;
            }
            Open();
        }
        catch (InvalidDataException error) { Fail(error.Message); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Fail("无法读写本机登录凭据，请检查文件权限");
        }
    }

    // Each account request uses its own short-lived /pvp socket, separate
    // from the match event stream and any reconnect attempts.
    private void AccountRequest(RankedProfile profile, JsonObject request, Action<JsonObject> reply)
    {
        _endpoint = profile.EmailEndpoint();
        request["version"] = RankedProtocol.Version;
        request["bundle"] = GameMatch.BundleId;
        _hello = request.ToJsonString();
        _reply = reply;
        Open();
    }

    public void SendCode(RankedProfile profile, string email, Action<string> sent) =>
        AccountRequest(profile, new() { ["cmd"] = "emailCode", ["email"] = email }, packet =>
        {
            if (RankedProtocol.Text(packet["challenge"]) is not { Length: 32 } challenge) throw new JsonException();
            sent(challenge);
        });

    public void VerifyCode(RankedProfile profile, string directory, string challenge, string code,
        Action<RankedProfile, bool> verified, Action<string, string?> chooseName) =>
        EmailLogin(profile, directory, new() { ["challenge"] = challenge, ["code"] = code }, verified, chooseName);

    public void Register(RankedProfile profile, string directory, string registration,
        Action<RankedProfile, bool> verified, Action<string, string?> chooseName) =>
        EmailLogin(profile, directory, new()
        {
            ["registration"] = registration, ["name"] = profile.Name, ["key"] = profile.BindingKey(directory)
        }, verified, chooseName);

    private void EmailLogin(RankedProfile profile, string directory, JsonObject request,
        Action<RankedProfile, bool> verified, Action<string, string?> chooseName)
    {
        request["cmd"] = "emailVerify";
        AccountRequest(profile, request, packet =>
        {
            if (RankedProtocol.Text(packet["registration"]) is { } ticket)
            {
                if (!RankedProtocol.ValidKey(ticket)) throw new JsonException();
                chooseName(ticket, RankedProtocol.Text(packet["nameError"]));
                return;
            }
            string? key = RankedProtocol.Text(packet["key"]);
            if (RankedProtocol.Text(packet["name"]) is not { } name || !RankedProtocol.ValidName(name)
                || !RankedProtocol.ValidKey(key) || packet["created"] is not JsonValue value
                || !value.TryGetValue<bool>(out bool created)) throw new JsonException();
            var signedIn = profile with { Name = name };
            signedIn.SaveSession(directory, key!);
            verified(signedIn, created);
        });
    }

    public void SyncDecks(RankedProfile profile, string directory, long after, DeckRevision? revision, Action<DeckSyncPage> synced)
    {
        var request = new JsonObject { ["cmd"] = "deckSync", ["after"] = after };
        if (revision != null) request["revision"] = RankedProtocol.Node(revision);
        SyncAccount(profile, directory, request, packet =>
        {
            var page = packet["sync"]?.Deserialize<DeckSyncPage>(RankedProtocol.StrictJson) ?? throw new JsonException();
            if (page.Revisions.Any(r => r == null) ||
                (page.Revisions.Length == 0 ? page.More || page.Cursor != after : page.Cursor <= after))
                throw new JsonException();
            synced(page);
        });
    }

    public void SyncStory(RankedProfile profile, string directory, StoryProgress local, Action<StoryProgress, bool> synced)
    {
        var request = local.ToPacket();
        request["cmd"] = "storySync";
        SyncAccount(profile, directory, request, packet =>
        {
            if (local.Puzzles != 0 && !packet.ContainsKey("puzzles"))
            {
                Fail("服务器暂不支持同步谜题进度");
                return;
            }
            // A server with only the original twenty puzzles can still supply
            // classic wins from another device. Keep the new wins locally.
            bool supportsHeroes = packet.ContainsKey("heroPuzzles");
            if (!RankedProtocol.TryStoryProgress(packet, out var progress) ||
                progress.Merge(local.ForServer(supportsHeroes)) != progress)
                throw new JsonException();
            synced(progress, supportsHeroes);
        });
    }

    private void SyncAccount(RankedProfile profile, string directory, JsonObject request, Action<JsonObject> reply)
    {
        try
        {
            request["account"] = profile.Name;
            request["session"] = profile.Key(directory, sessionOnly: true);
            AccountRequest(profile, request, reply);
        }
        catch (InvalidDataException error) { Fail(error.Message); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Fail("无法读取本机登录凭据，请检查文件权限");
        }
    }

    private void Open()
    {
        _retryAt = 0;
        _sentHello = false;
        _attemptUntil = Now + (_reply == null ? 8000 : 16000);
        _socket = new WebSocketPeer { InboundBufferSize = 1048576 };
        if (_socket.ConnectToUrl(_endpoint) != Error.Ok) Dropped();
    }

    public void Queue(string[] deck, string towerSkill = GameMatch.DefaultTowerSkill) =>
        Request(new() { ["cmd"] = "queue", ["deck"] = RankedProtocol.Node(deck), ["towerSkill"] = towerSkill });
    public void QueueDraft() => Request(new() { ["cmd"] = "queueDraft" });
    public void Cancel() => Request(new() { ["cmd"] = "cancel" });
    public void Refresh() => Request(new() { ["cmd"] = "board" });
    public void Logout() => Request(new() { ["cmd"] = "logout" });
    public void ListRooms() => Request(new() { ["cmd"] = "rooms" });
    public void CreateRoom(bool draft, MatchSettings settings) => Request(new()
    {
        ["cmd"] = "createRoom", ["draft"] = draft, ["settings"] = RankedProtocol.Node(settings)
    });
    public void JoinRoom(int id) => Request(new() { ["cmd"] = "joinRoom", ["id"] = id });
    public void LeaveRoom() => Request(new() { ["cmd"] = "leaveRoom", ["id"] = Room?.Listing.Id });

    public void SetReady(bool ready, string[]? deck = null, string towerSkill = GameMatch.DefaultTowerSkill)
    {
        if (Room is not { Guest: not null } room) return;
        var message = new JsonObject
        {
            ["cmd"] = ready ? "readyRoom" : "unreadyRoom", ["id"] = room.Listing.Id, ["pair"] = room.Pair
        };
        if (ready && !room.Listing.Draft)
        {
            message["deck"] = RankedProtocol.Node(deck);
            message["towerSkill"] = towerSkill;
        }
        Request(message);
    }

    private void SetRooms(RoomListing[]? rooms = null, RoomState? room = null)
    {
        // A change of opponent invalidates a pending click. The other player
        // toggling ready should not interrupt a click or an open deck picker.
        bool changed = (Rooms == null) != (rooms == null) || Room?.Listing.Id != room?.Listing.Id ||
            Room?.Pair != room?.Pair || Room?.Guest != room?.Guest;
        Rooms = rooms;
        Room = room;
        if (changed) RoomMembershipChanged?.Invoke();
    }

    private void Request(JsonObject message)
    {
        if (!Connected || _playing || Pending) return;
        Pending = true;
        Send(message);
    }

    public void Send(JsonObject message)
    {
        if (Connected && _socket?.SendText(message.ToJsonString()) != Error.Ok) Dropped();
    }

    private void CloseSocket()
    {
        if (_socket != null)
        {
            _socket.Close(-1);
            _socket.Dispose();
            _socket = null;
        }
        Board = null;
        SetRooms();
        Connected = Pending = false;
    }

    public void Dispose()
    {
        CloseSocket();
        _retryAt = _reconnectUntil = 0;
        _playing = CustomMatch = false;
        _hello = "";
        _reply = null;
    }

    private void Fail(string text)
    {
        Dispose();
        Received?.Invoke(new() { ["status"] = text, ["paused"] = true });
    }

    private void Dropped()
    {
        CloseSocket();
        if (!_playing)
        {
            Fail(disconnectMessage);
            return;
        }
        if (_reconnectUntil == 0)
        {
            _reconnectUntil = Now + _grace * 1000;
            Received?.Invoke(new() { ["status"] = "与服务器失去连接，正在重连…", ["paused"] = true });
        }
        _retryAt = Now + 1000;
    }

    public void Poll()
    {
        long now = Now;
        if (_reconnectUntil != 0 && now >= _reconnectUntil)
        {
            Fail("重连超时，请重新进入网络对战");
            return;
        }
        if (_retryAt != 0 && now >= _retryAt) Open();
        if (_socket is not { } socket) return;
        socket.Poll();
        if (!_sentHello && socket.GetReadyState() == WebSocketPeer.State.Open)
        {
            _sentHello = true;
            if (socket.SendText(_hello) != Error.Ok) { Dropped(); return; }
        }
        while (_socket == socket && socket.GetAvailablePacketCount() > 0)
        {
            _lastPacket = now;
            _nextPing = now + 8000;
            try { Read(RankedProtocol.Parse(socket.GetPacket())); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Fail("无法更新本机凭据，请检查文件权限，已绑定的账号可通过邮箱重新登录");
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
            {
                Fail("服务器响应无效，请检查游戏版本");
            }
        }
        if (_socket != socket) return;
        if (socket.GetReadyState() == WebSocketPeer.State.Closed ||
            (Connected ? now - _lastPacket > 20000 : now >= _attemptUntil)) Dropped();
        else if (Connected && now >= _nextPing)
        {
            _nextPing = now + 8000;
            Send(new() { ["cmd"] = "ping" });
        }
    }

    private void AcceptLogin(Ranking? board)
    {
        bool first = !Connected;
        if (first) Profile.Remember(_directory);
        Board = board;
        Connected = true;
        _reconnectUntil = 0;
        if (first) SignedIn?.Invoke(Profile);
    }

    private void Read(JsonObject packet)
    {
        if (RankedProtocol.Text(packet["error"]) is string error)
        {
            if (_playing && (bool?)packet["retry"] == true) Dropped();
            else Fail(error);
            return;
        }
        if (_reply is { } reply)
        {
            Dispose();
            reply(packet);
            return;
        }
        if ((bool?)packet["loggedOut"] == true && Board?.EmailBound == true)
        {
            Dispose();
            LoggedOut?.Invoke(Profile.ForgetSession(_directory));
            return;
        }
        if (packet["pong"] != null) return;
        if ((bool?)packet["push"] != true) Pending = false;
        if (packet["rooms"] is JsonArray rooms)
        {
            var list = rooms.Deserialize<RoomListing[]>(RankedProtocol.StrictJson) ?? throw new JsonException();
            if (Board?.RoomsEnabled != true || list.Any(r => r == null || !r.Valid())) throw new JsonException();
            SetRooms(rooms: list);
        }
        else if (packet["room"] is JsonObject state)
        {
            var room = state.Deserialize<RoomState>(RankedProtocol.StrictJson) ?? throw new JsonException();
            if (Board?.RoomsEnabled != true || !room.Listing.Valid() || room.Listing.Full != (room.Guest != null) ||
                (room.Guest != null && !RankedProtocol.ValidName(room.Guest)) ||
                (Board.Me.Name != room.Listing.Host && Board.Me.Name != room.Guest)) throw new JsonException();
            SetRooms(room: room);
        }
        if (packet["lobby"] is JsonObject lobby)
        {
            var board = lobby.Deserialize<Ranking>(JsonSerializerOptions.Web);
            if (board?.Me?.Name == null || board.Top == null || board.Top.Any(row => row?.Name == null))
                throw new JsonException();
            SetRooms();
            AcceptLogin(board);
            if (CustomMatch && board.RoomsEnabled) ListRooms();
            CustomMatch = false;
            if (_playing)
            {
                _playing = false;
                MatchExpired?.Invoke();
            }
            return;
        }
        if (packet["view"] is JsonObject view)
        {
            bool custom = view["room"] is JsonObject;
            if (RankedProtocol.Text(view["bundleId"]) != GameMatch.BundleId || custom == (view["ranked"] is JsonObject)
                || view["rules"]?["reconnectSeconds"] is not JsonValue grace || !grace.TryGetValue<int>(out _grace)
                || view["rules"]?["board"]?["slots"] is not JsonValue size || !size.TryGetValue<int>(out int slots)
                || !(custom ? RoomLimits.Slots.Allows(slots) : slots == MatchSettings.Standard.Slots)
                || view["slots"] is not JsonArray { Count: 2 } rows || rows.Any(r => r is not JsonArray row || row.Count != slots))
                throw new JsonException();
            SetRooms();
            CustomMatch = custom;
            AcceptLogin(null);
            _playing = view["winner"] == null;
            if (!_playing) Refresh();
        }
        Received?.Invoke(packet);
    }
}
