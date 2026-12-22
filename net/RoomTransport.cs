using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Prismfront;

// A LAN seat is only valid in this process and while the host is still running.
internal sealed record RoomSeat(string Address, int Port, string Token, long Until);

/// <summary>One ENet room. No global MultiplayerAPI, so a headless match can
/// run alongside two independent clients in the same process.</summary>
internal sealed class RoomTransport : IDisposable
{
    public const int DefaultPort = 27355;
    private const int Protocol = MatchAuthority.ProtocolVersion, HandshakeMs = 8000, RetryMs = 1000;
    private static long Now => System.Environment.TickCount64;

    public event Action? Ready;
    public event Action<int>? Resumed;
    public event Action<int>? Lost;
    public event Action<int, JsonObject>? Received;
    public event Action<string>? Status;

    private ENetMultiplayerPeer? _peer;
    private bool _server, _started, _draft;
    private readonly int[] _peers = [0, 0];
    private readonly string[] _tokens = ["", ""];
    private readonly Dictionary<int, long> _pending = [];

    private int _port;
    private string _address = "", _token = "";
    private long _retryAt, _expiresAt, _attemptUntil;
    public int ReconnectSeconds { get; set; } = 90;
    public bool Active => _peer != null || _retryAt != 0;
    public RoomSeat? GuestSeat => _token == "" || !Active ? null :
        new(_address, _port, _token, _expiresAt != 0 ? _expiresAt : Now + ReconnectSeconds * 1000);

    public Error Listen(int port, bool dedicated, bool draft = false)
    {
        _server = true;
        _draft = draft;
        if (!dedicated)
        {
            _peers[0] = 1;
            _tokens[0] = "host";
        }
        // Leave room for a handshake before binding a reconnecting peer to a seat.
        return NewPeer().CreateServer(port, 4);
    }

    private ENetMultiplayerPeer NewPeer()
    {
        _peer = new ENetMultiplayerPeer();
        _peer.PeerConnected += Connected;
        _peer.PeerDisconnected += Disconnected;
        return _peer;
    }

    public Error Join(string address, int port, RoomSeat? resume = null)
    {
        _address = address;
        _port = port;
        _token = resume?.Token ?? "";
        _expiresAt = resume?.Until ?? Now + HandshakeMs;
        return Connect();
    }

    private Error Connect()
    {
        _retryAt = 0;
        _attemptUntil = Now + HandshakeMs;
        return NewPeer().CreateClient(_address, _port);
    }

    public void Dispose()
    {
        _expiresAt = _retryAt = 0;
        ClosePeer();
    }

    private void ClosePeer()
    {
        if (_peer == null) return;
        _peer.PeerConnected -= Connected;
        _peer.PeerDisconnected -= Disconnected;
        if (_peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected)
            _peer.Host.Flush();
        _peer.Close();
        _peer.Dispose();
        _peer = null;
    }

    public void Send(int seat, JsonObject message)
    {
        if (_server)
        {
            if (_peers[seat] > 1) Write(_peers[seat], message);
        }
        else if (_token != "" && _expiresAt == 0) Write(1, message);
    }

    private void Write(int id, JsonObject message)
    {
        if (_peer == null) return;
        _peer.SetTargetPeer(id);
        _peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        _peer.PutPacket(JsonSerializer.SerializeToUtf8Bytes(message));
    }

    private void Connected(long id)
    {
        if (_server) _pending[(int)id] = Now + HandshakeMs;
        else if (id == 1) Write(1, new()
        {
            ["version"] = Protocol, ["hello"] = _token, ["bundle"] = GameMatch.BundleId, ["supportsDraft"] = true
        });
    }

    private void Disconnected(long id)
    {
        if (_server)
        {
            _pending.Remove((int)id);
            int seat = Array.IndexOf(_peers, (int)id);
            if (seat < 0) return;
            _peers[seat] = 0;
            if (!_started) _tokens[seat] = "";
            else Lost?.Invoke(seat);
        }
        else if (id == 1 && _expiresAt == 0)
        {
            _expiresAt = Now + ReconnectSeconds * 1000;
            Status?.Invoke("与房主失去连接，正在重连…");
        }
    }

    public void Poll()
    {
        long now = Now;
        if (!_server && _expiresAt != 0 && now >= _expiresAt)
        {
            Dispose();
            Status?.Invoke("连接超时，请检查房主地址");
            return;
        }
        if (_retryAt != 0)
        {
            if (now >= _retryAt) Connect();
            return;
        }
        if (_peer == null) return;
        _peer.Poll();
        if (_server)
        {
            foreach (var (id, until) in _pending)
                if (now >= until)
                {
                    _pending.Remove(id);
                    _peer.DisconnectPeer(id);
                }
        }
        else if (_peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Disconnected
            || (_expiresAt != 0 && now >= _attemptUntil))
        {
            Disconnected(1);
            ClosePeer();
            _retryAt = now + RetryMs;
            return;
        }
        // Never deserialize game objects or executable resources from the wire.
        while (_peer is { } peer && peer.GetAvailablePacketCount() > 0)
        {
            int id = peer.GetPacketPeer();
            var bytes = peer.GetPacket();
            if (bytes.Length > (_server ? 4096 : 1048576)) continue;
            try
            {
                if (JsonNode.Parse(bytes, documentOptions: new() { AllowDuplicateProperties = false }) is not JsonObject msg)
                    continue;
                if (_server) FromClient(id, msg);
                else if (id == 1) FromHost(msg);
            }
            catch (JsonException) { /* Drop malformed frames. */ }
        }
    }

    private void FromClient(int id, JsonObject message)
    {
        int seat = Array.IndexOf(_peers, id);
        if (seat >= 0)
        {
            Received?.Invoke(seat, message);
            return;
        }
        if (!_pending.Remove(id)) return;
        if (message["version"] is not JsonValue value || !value.TryGetValue<int>(out int protocol)
            || protocol != Protocol || message["bundle"]?.ToString() != GameMatch.BundleId
            || message["hello"]?.GetValueKind() != JsonValueKind.String)
        {
            Reject(id, "协议或卡组版本不匹配");
            return;
        }
        if (_draft && message["supportsDraft"]?.GetValueKind() != JsonValueKind.True)
        {
            Reject(id, "此房间使用英雄轮抽，请更新游戏后加入");
            return;
        }
        seat = Array.IndexOf(_tokens, message["hello"]!.GetValue<string>());
        // A client may notice a network partition before the host does.
        // Never transfer a connected seat. Let its owner retry after ENet times out.
        if (seat >= 0 && _peers[seat] > 1)
        {
            _peer?.DisconnectPeer(id);
            return;
        }
        if (seat < 0 || _peers[seat] != 0)
        {
            Reject(id, "房间已满，或重连凭据无效");
            return;
        }
        if (_tokens[seat] == "") _tokens[seat] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _peers[seat] = id;
        Write(id, new() { ["token"] = _tokens[seat] });
        if (_started) Resumed?.Invoke(seat);
        if (_peers.Contains(0)) return;
        _started = true;
        Ready?.Invoke();
    }

    private void Reject(int id, string error)
    {
        Write(id, new() { ["error"] = error });
        _peer?.GetPeer(id).PeerDisconnectLater();
    }

    private void FromHost(JsonObject message)
    {
        if (message["error"] != null)
        {
            Dispose();
            Status?.Invoke(message["error"]!.ToString());
        }
        else if (message["token"]?.GetValueKind() == JsonValueKind.String)
        {
            _token = message["token"]!.GetValue<string>();
            _expiresAt = 0;
            Status?.Invoke("已连接，等待另一名玩家…");
        }
        else if (_expiresAt == 0) Received?.Invoke(0, message);
    }
}
