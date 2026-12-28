using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Serialize queue, clock, seat and rating changes. A send only enqueues bytes
/// for one socket, so a slow peer never holds the lobby lock during network I/O.</summary>
internal sealed partial class RankedLobby(Ladder ladder, ILogger<RankedLobby> log,
    IConfiguration? configuration = null, Func<long>? milliseconds = null)
{
    public const int MaxPlayers = 256;
    private long Now => milliseconds?.Invoke() ?? Environment.TickCount64;

    internal sealed class Player(string name)
    {
        public string Name { get; } = name;
        public bool IsBot => RankedProtocol.IsBotName(Name);
        public byte[]? SessionHash;
        public bool LoggedOut;
        public bool VariableSlots;
        public Action<JsonObject>? Send;
        public MatchAuthority? Match;
        public int Seat;
        public void Notify(string status) => Send?.Invoke(new() { ["status"] = status });
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Player> _players = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<MatchAuthority> _matches = [];
    private sealed record Entry(Player Player, string[]? Deck = null, string TowerSkill = GameMatch.DefaultTowerSkill)
    {
        public bool Draft => Deck == null;
        public long QueuedAt { get; init; }
    }

    // At most one waiting player per format, and one format per player.
    private readonly List<Entry> _waiting = [];
    private Entry? Waiting(Player player) => _waiting.Find(entry => entry.Player == player);
    private void Cancel(Player player) => _waiting.RemoveAll(entry => entry.Player == player);

    private void Board(Player player)
    {
        _browsingRooms.Remove(player);
        var entry = Waiting(player);
        var board = ladder.Read(player.Name, entry != null) with
        {
            EmailBound = player.SessionHash != null, Draft = entry?.Draft == true, RoomsEnabled = true,
            VariableSlots = player.VariableSlots
        };
        player.Send?.Invoke(new() { ["lobby"] = RankedProtocol.Node(board) });
    }

    public JsonObject VerifyEmail(JsonObject hello, EmailCodes codes)
    {
        // Older clients include a name and guest key with the code. New clients
        // first sign in by email alone and only choose a name for a new account.
        string? ticket = RankedProtocol.Text(hello["registration"]);
        string next = RandomNumberGenerator.GetHexString(64);
        string? email;
        if (ticket != null)
        {
            email = codes.RedeemRegistration(ticket, next);
            if (email == null) return new() { ["error"] = "注册已失效，请返回重新验证邮箱" };
        }
        else
        {
            email = codes.Redeem(RankedProtocol.Text(hello["challenge"]) ?? "", RankedProtocol.Text(hello["code"]) ?? "",
                hello["name"] == null ? next : null);
            if (email == null) return new() { ["error"] = "验证码错误或已失效，请检查后重试" };
        }
        string name = RankedProtocol.Text(hello["name"]) ?? "";
        string? key = RankedProtocol.Text(hello["key"]);
        lock (_gate)
        {
            // Never upgrade a guest while a socket or a resumable game still owns it.
            // A registered email can log in even if the supplied guest is unavailable.
            bool canBind = !_players.ContainsKey(name) && RankedProtocol.ValidKey(key);
            var account = ladder.LoginByEmail(email, canBind ? name : "", canBind ? Convert.FromHexString(key!) : []);
            if (account == null)
            {
                if (ticket == null && hello["name"] == null) return new() { ["registration"] = next };
                string message = !RankedProtocol.ValidName(name) ? RankedProtocol.NameHint
                    : !RankedProtocol.ValidKey(key) ? "无效的游客凭据"
                    : "昵称已被使用，请换一个昵称";
                return ticket == null ? new() { ["error"] = message + "，并重新获取验证码" }
                    : new() { ["registration"] = next, ["nameError"] = message };
            }
            return new() { ["name"] = account.Value.Name, ["key"] = Convert.ToHexString(account.Value.Key),
                ["created"] = account.Value.Created };
        }
    }

    // Called with the lobby lock held. Sync must never create a guest, take a
    // seat or reconnect a match.
    private string? LoginForSync(JsonObject hello)
    {
        string account;
        string? session;
        try
        {
            account = RankedProtocol.Text(hello["account"]) ?? "";
            session = RankedProtocol.Text(hello["session"]);
        }
        catch (InvalidOperationException) { return null; } // Invalid Unicode in a JSON string.
        if (!RankedProtocol.ValidName(account) || !RankedProtocol.ValidKey(session)) return null;
        return ladder.Login(account, Convert.FromHexString(session!), sessionOnly: true);
    }

    public JsonObject SyncStory(JsonObject hello)
    {
        try
        {
            if (!RankedProtocol.TryStoryProgress(hello, out var progress))
                return new() { ["error"] = "故事进度无效" };
            lock (_gate)
            {
                var name = LoginForSync(hello);
                if (name == null) return new() { ["error"] = "请重新登录邮箱账号后同步故事进度" };
                var saved = ladder.SyncStory(name, progress);
                return new() { ["cleared"] = saved.Cleared, ["puzzles"] = saved.Puzzles };
            }
        }
        catch (SqliteException error)
        {
            log.LogError(error, "Failed to sync story progress");
            return new() { ["error"] = "同步故事进度失败，请稍后重试" };
        }
    }

    public JsonObject SyncDecks(JsonObject hello)
    {
        long after;
        DeckRevision? upload;
        try
        {
            if (hello["after"] is not JsonValue value || !value.TryGetValue<long>(out after) || after < 0)
                return new() { ["error"] = "牌组同步位置无效" };
            upload = hello["revision"]?.Deserialize<DeckRevision>(RankedProtocol.StrictJson)?.Validated();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or InvalidOperationException)
        {
            return new() { ["error"] = "牌组版本无效，请检查名称和构筑规则" };
        }
        try
        {
            DeckSyncPage? page;
            lock (_gate)
            {
                var name = LoginForSync(hello);
                if (name == null) return new() { ["error"] = "请重新登录邮箱账号后同步牌组" };
                page = ladder.SyncDecks(name, after, upload);
            }
            if (page == null) return new() { ["error"] = "牌组版本编号冲突，原版本已保留" };
            return new() { ["sync"] = RankedProtocol.Node(page) };
        }
        catch (Exception error) when (error is SqliteException or JsonException)
        {
            log.LogError(error, "Failed to sync deck history");
            return new() { ["error"] = "同步牌组失败，请稍后重试" };
        }
    }

    public Player? Login(JsonObject hello, Action<JsonObject> send)
    {
        Player? Reject(string message, bool retry = false)
        {
            send(new() { ["error"] = message, ["retry"] = retry });
            return null;
        }
        string name = RankedProtocol.Text(hello["name"]) ?? "";
        if (!RankedProtocol.ValidName(name)) return Reject(RankedProtocol.NameHint);
        string? key = RankedProtocol.Text(hello["key"]);
        if (!RankedProtocol.ValidKey(key))
            return Reject("无效的登录凭据");
        bool variableSlots = hello["variableSlots"] is JsonValue flag && flag.TryGetValue<bool>(out var enabled) && enabled;

        lock (_gate)
        {
            // Disconnected seats still occupy a slot until the grace period ends.
            if (_players.Count >= MaxPlayers && !_players.ContainsKey(name))
                return Reject("服务器已满，请稍后再试");
            byte[] credential = Convert.FromHexString(key!);
            var canonical = ladder.Login(name, credential);
            if (canonical == null) return Reject("昵称已被使用或登录已过期，请用邮箱登录或更换昵称");
            var sessionHash = ladder.IsBound(canonical) ? SHA256.HashData(credential) : null;
            if (_players.TryGetValue(canonical, out var existing))
            {
                if (existing.Send != null) return Reject("该玩家已在线，请先断开原连接", retry: true);
                var match = existing.Match!;
                match.Tick(Now);
                if (match.Game.Winner == null)
                {
                    if (!variableSlots && match.Game.Rules.Board.Slots != MatchSettings.Standard.Slots)
                        return Reject("请更新游戏后重连自定义格数的对局");
                    existing.Send = send;
                    existing.SessionHash = sessionHash;
                    existing.VariableSlots = variableSlots;
                    match.Resumed(existing.Seat);
                    match.Begin();
                    return existing;
                }
            }
            var player = new Player(canonical) { Send = send, SessionHash = sessionHash, VariableSlots = variableSlots };
            Board(player);
            _players.Add(canonical, player);
            return player;
        }
    }

    public void Leave(Player player)
    {
        lock (_gate)
        {
            player.Send = null;
            Cancel(player);
            _browsingRooms.Remove(player);
            if (RoomOf(player) is { } room) LeaveRoom(room, player);
            if (player.Match != null) player.Match.Lost(player.Seat);
            else _players.Remove(player.Name);
        }
    }

    public void Receive(Player player, JsonObject message)
    {
        lock (_gate)
        {
            string? command = RankedProtocol.Text(message["cmd"]);
            if (command == "ping")
            {
                player.Send?.Invoke(new() { ["pong"] = true });
                return;
            }
            if (player.Match is { } match)
            {
                // A cancellation crossing an already assigned match cannot dodge the opponent.
                if (message["intent"] != null) match.Receive(player.Seat, message);
                return;
            }
            if (RoomOf(player) is { } room)
            {
                InRoom(room, player, command, message);
                return;
            }
            switch (command)
            {
                case "logout" when player.SessionHash != null && Waiting(player) == null:
                    _browsingRooms.Remove(player);
                    ladder.Logout(player.Name, player.SessionHash);
                    player.LoggedOut = true;
                    player.Send?.Invoke(new() { ["loggedOut"] = true });
                    break;
                case "board":
                    Board(player);
                    break;
                case "cancel":
                    Cancel(player);
                    Board(player);
                    break;
                case "rooms" or "createRoom" or "joinRoom" when Waiting(player) != null:
                    player.Notify("请先取消排位匹配");
                    break;
                case "rooms":
                    ShowRooms(player);
                    break;
                case "createRoom":
                    CreateRoom(player, message);
                    break;
                case "joinRoom":
                    JoinRoom(player, message);
                    break;
                case "readyRoom" or "unreadyRoom" or "leaveRoom":
                    // A disband can cross a request that the guest already sent.
                    player.Notify("房间已解散或你已离开");
                    break;
                case "queue" or "queueDraft" when Waiting(player) != null:
                    Board(player);
                    break;
                case "queueDraft":
                    Queue(new(player));
                    break;
                case "queue":
                    if (ReadEntry(player, message) is { } entry) Queue(entry);
                    break;
                default:
                    player.Notify("无效操作");
                    break;
            }
        }
    }

    private static Entry? ReadEntry(Player player, JsonObject message)
    {
        try
        {
            var deck = CardValidator.ReadDeck(message["deck"]);
            GameMatch.ValidateDeck(deck);
            return new(player, deck, CardValidator.ReadTowerSkill(message["towerSkill"]));
        }
        catch (InvalidDataException)
        {
            player.Notify("牌组不符合构筑规则，请重新选择");
            return null;
        }
    }

    private void Queue(Entry entry)
    {
        // Only a human can wait for an opponent, even for an internal request.
        if (entry.Player.IsBot) return;
        _browsingRooms.Remove(entry.Player);
        if (_waiting.Find(other => other.Draft == entry.Draft) is { } first)
        {
            _waiting.Remove(first);
            Start(first, entry);
        }
        else
        {
            _waiting.Add(entry with { QueuedAt = Now });
            if (BotWaitSeconds > 0)
                entry.Player.Send?.Invoke(new()
                {
                    ["push"] = true,
                    ["status"] = $"优先匹配其他玩家，{BotWaitSeconds} 秒后由 AI 补位，正常计入排位积分"
                });
            Board(entry.Player);
        }
    }

    private void Start(Entry first, Entry second, RoomListing? room = null, BotSeat? bot = null)
    {
        var (a, deckA, skillA) = first;
        var (b, deckB, skillB) = second;
        // The first seat must always be human. The only legal bot is the
        // server-assigned second seat in a ranked match, never another bot's rival.
        if (a.IsBot || b.IsBot != (bot != null) || room != null && b.IsBot) return;
        Player[] players = [a, b];
        Standing[]? scores = room == null ? [ladder.Read(a.Name).Me, ladder.Read(b.Name).Me] : null;
        int? change = null;
        string? ending = null;
        var game = new GameMatch(seedValue: BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long))),
            firstPlayer: -1, deck: deckA, opponentDeck: deckB, towerSkill: skillA, opponentTowerSkill: skillB,
            draft: first.Draft, settings: room?.Settings);
        var match = new MatchAuthority(game, "server", milliseconds: milliseconds);
        _matches.Add(match);
        if (bot != null) _bots.Add(match, bot);
        for (int i = 0; i < 2; i++)
        {
            players[i].Match = match;
            players[i].Seat = i;
        }
        match.Output += (seat, message) =>
        {
            if (bot != null && seat == 1)
            {
                bot.Observe(message, Now);
                return;
            }
            if (message["view"] is JsonObject view)
            {
                if (room != null)
                    view["room"] = RankedProtocol.Node(new CustomMatchInfo(room.Id, players[seat].Name, players[1 - seat].Name));
                else
                    view["ranked"] = RankedProtocol.Node(new RankedMatchInfo(scores![seat], scores[1 - seat],
                        seat == 0 ? change : -change, ending));
            }
            players[seat].Send?.Invoke(message);
        };
        match.Accepted += (_, reason) =>
        {
            if (game.Winner == null) return;
            ending = reason;
            if (scores != null)
            {
                try
                {
                    change = ladder.Settle(scores[0], scores[1], game.Winner);
                    scores = [ladder.Read(a.Name).Me, ladder.Read(b.Name).Me];
                }
                catch (Exception error) when (error is SqliteException or InvalidOperationException)
                {
                    log.LogError(error, "Failed to save or retrieve the match result");
                    ending = "storage_error";
                }
            }
            _matches.Remove(match);
            _bots.Remove(match);
            foreach (var player in players)
            {
                player.Match = null;
                if (player.Send == null) _players.Remove(player.Name);
            }
        };
        match.Begin();
    }

    public void Tick(long now)
    {
        lock (_gate)
        {
            foreach (var match in _matches.ToArray()) match.Tick(now);
            TickBots(now);
            PublishRooms();
        }
    }
}
