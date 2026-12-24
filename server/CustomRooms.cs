using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed partial class RankedLobby
{
    // All membership changes run under the same lock as matchmaking and disconnects.
    private sealed class Room(int id, Player host, bool draft, MatchSettings settings)
    {
        public readonly int Id = id;
        public readonly Player Host = host;
        public Player? Guest;
        public int Pair;
        public Entry? HostChoice, GuestChoice;
        public bool StandardSize => settings.Slots == MatchSettings.Standard.Slots;
        public RoomListing Listing => new(Id, Host.Name, draft, settings, Guest != null);
        public RoomState State => new(Listing, Guest?.Name, Pair, HostChoice != null, GuestChoice != null);

        public void Update(Player caller, string? notice = null)
        {
            var state = State;
            void Send(Player player) => player.Send?.Invoke(new()
            {
                ["room"] = RankedProtocol.Node(state), ["push"] = player != caller, ["status"] = notice
            });
            Send(Host);
            if (Guest != null) Send(Guest);
        }
    }

    private readonly List<Room> _rooms = [];
    private readonly HashSet<Player> _browsingRooms = [];
    private int _nextRoomId = 1001;
    private bool _roomsChanged;

    private Room? RoomOf(Player player) => _rooms.Find(room => room.Host == player || room.Guest == player);

    private JsonObject RoomList(bool variableSlots, bool push, string? notice = null) => new()
    {
        ["rooms"] = RankedProtocol.Node(_rooms.Where(room => variableSlots || room.StandardSize).Select(room => room.Listing)),
        ["push"] = push, ["status"] = notice
    };

    private void ShowRooms(Player player, string? notice = null, bool push = false)
    {
        if (player.Send == null) return;
        _browsingRooms.Add(player);
        player.Send(RoomList(player.VariableSlots, push, notice));
    }

    // Collapse bursts of joins and departures into one list per tick. A push
    // never acknowledges another request that is still in flight.
    private void PublishRooms()
    {
        if (!_roomsChanged) return;
        _roomsChanged = false;
        // Clients without variable board support can only display the standard size.
        foreach (var group in _browsingRooms.GroupBy(player => player.VariableSlots))
        {
            var packet = RoomList(group.Key, push: true);
            foreach (var player in group) player.Send?.Invoke(packet);
        }
    }

    private void CreateRoom(Player player, JsonObject message)
    {
        MatchSettings? settings;
        try { settings = message["settings"]?.Deserialize<MatchSettings>(RankedProtocol.StrictJson); }
        catch (JsonException) { settings = null; }
        if (settings == null || !RoomLimits.Valid(settings) ||
            (!player.VariableSlots && settings.Slots != MatchSettings.Standard.Slots) ||
            message["draft"] is not JsonValue format || !format.TryGetValue<bool>(out bool draft))
        {
            player.Notify("房间设置无效，请检查格数、基地血量和时间");
            return;
        }
        var room = new Room(_nextRoomId++, player, draft, settings);
        _browsingRooms.Remove(player);
        _rooms.Add(room);
        _roomsChanged = true;
        room.Update(player);
    }

    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out int n) ? n : null;

    private void JoinRoom(Player player, JsonObject message)
    {
        int? id = Number(message["id"]);
        var room = _rooms.Find(r => r.Id == id && (player.VariableSlots || r.StandardSize));
        if (room == null || room.Guest != null)
        {
            ShowRooms(player, room == null ? "房间已关闭或对局已开始" : "房间已满，请选择其他房间");
            return;
        }
        _browsingRooms.Remove(player);
        room.Guest = player;
        room.Pair++;
        _roomsChanged = true;
        room.Update(player);
    }

    private void LeaveRoom(Room room, Player player)
    {
        if (room.Host == player)
        {
            _rooms.Remove(room);
            if (room.Guest != null) ShowRooms(room.Guest, "房主已解散房间", push: true);
        }
        else
        {
            room.Guest = null;
            room.HostChoice = room.GuestChoice = null;
            room.Update(player, "对手已离开，等待新玩家加入");
        }
        _roomsChanged = true;
        ShowRooms(player);
    }

    private void InRoom(Room room, Player player, string? command, JsonObject message)
    {
        if (Number(message["id"]) != room.Id)
        {
            player.Notify("请先离开当前房间");
            return;
        }
        if (command == "leaveRoom")
        {
            LeaveRoom(room, player);
            return;
        }
        // A ready packet sent before a guest left cannot commit the host to a new rival.
        if (command is not ("readyRoom" or "unreadyRoom") || room.Guest == null ||
            Number(message["pair"]) != room.Pair)
        {
            player.Notify("房间成员已变化，请重新确认");
            return;
        }
        ref var choice = ref (room.Host == player ? ref room.HostChoice : ref room.GuestChoice);
        bool ready = command == "readyRoom";
        if ((choice != null) == ready)
        {
            // Repeating ready must not replace a locked deck or notify the opponent again.
            player.Send?.Invoke(new() { ["room"] = RankedProtocol.Node(room.State) });
            return;
        }
        if (ready)
        {
            choice = room.Listing.Draft ? new(player) : ReadEntry(player, message);
            if (choice == null) return;
        }
        else choice = null;
        if (room.HostChoice != null && room.GuestChoice != null)
        {
            _rooms.Remove(room);
            _roomsChanged = true;
            Start(room.HostChoice, room.GuestChoice, room.Listing);
        }
        else room.Update(player);
    }
}
