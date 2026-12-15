using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>Serialize queue, clock, seat and rating changes. A send only enqueues bytes
/// for one socket, so a slow peer never holds the lobby lock during network I/O.</summary>
internal sealed class RankedLobby(Ladder ladder, ILogger<RankedLobby> log)
{
    public const int MaxPlayers = 256;

    internal sealed class Player(string name)
    {
        public string Name { get; } = name;
        public Action<JsonObject>? Send;
        public MatchAuthority? Match;
        public int Seat;
        public void Notify(string status) => Send?.Invoke(new() { ["status"] = status });
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Player> _players = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<MatchAuthority> _matches = [];
    private sealed record Entry(Player Player, string[] Deck, string TowerSkill);
    private Entry? _waiting;

    private void Board(Player player)
    {
        var board = ladder.Read(player.Name, _waiting?.Player == player);
        player.Send?.Invoke(new() { ["lobby"] = RankedProtocol.Node(board) });
    }

    public Player? Login(JsonObject hello, Action<JsonObject> send)
    {
        Player? Reject(string message, bool retry = false)
        {
            send(new() { ["error"] = message, ["retry"] = retry });
            return null;
        }
        if (hello["version"] is not JsonValue v || !v.TryGetValue<int>(out var version)
            || version != RankedProtocol.Version || RankedProtocol.Text(hello["bundle"]) != GameMatch.BundleId)
            return Reject("协议或卡组版本不匹配，请更新游戏");
        string name = RankedProtocol.Text(hello["name"]) ?? "";
        if (!RankedProtocol.ValidName(name)) return Reject(RankedProtocol.NameHint);
        if (RankedProtocol.Text(hello["key"]) is not { Length: 64 } key || !key.All(char.IsAsciiHexDigit))
            return Reject("无效的登录凭据");

        lock (_gate)
        {
            // Disconnected seats still occupy a slot until the grace period ends.
            if (_players.Count >= MaxPlayers && !_players.ContainsKey(name))
                return Reject("服务器已满，请稍后再试");
            var canonical = ladder.Login(name, Convert.FromHexString(key));
            if (canonical == null) return Reject("昵称已被使用，请换一个昵称");
            if (_players.TryGetValue(canonical, out var existing))
            {
                if (existing.Send != null) return Reject("该玩家已在线，请先断开原连接", retry: true);
                var match = existing.Match!;
                match.Tick(Environment.TickCount64);
                if (match.Game.Winner == null)
                {
                    existing.Send = send;
                    match.Resumed(existing.Seat);
                    match.Begin();
                    return existing;
                }
            }
            var player = new Player(canonical) { Send = send };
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
            if (_waiting?.Player == player) _waiting = null;
            if (player.Match != null) player.Match.Lost(player.Seat);
            else _players.Remove(player.Name);
        }
    }

    public void Receive(Player player, JsonObject message)
    {
        lock (_gate)
        {
            if (RankedProtocol.Text(message["cmd"]) == "ping")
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
            switch (RankedProtocol.Text(message["cmd"]))
            {
                case "board":
                    Board(player);
                    break;
                case "cancel":
                    if (_waiting?.Player == player) _waiting = null;
                    Board(player);
                    break;
                case "queue":
                    if (_waiting?.Player == player)
                    {
                        Board(player);
                        return;
                    }
                    Entry entry;
                    try
                    {
                        var deck = CardValidator.ReadDeck(message["deck"]);
                        GameMatch.ValidateDeck(deck);
                        entry = new(player, deck, CardValidator.ReadTowerSkill(message["towerSkill"]));
                    }
                    catch (InvalidDataException)
                    {
                        player.Notify("牌组不符合构筑规则，请重新选择");
                        return;
                    }
                    if (_waiting is { } first)
                    {
                        _waiting = null;
                        Start(first, entry);
                    }
                    else
                    {
                        _waiting = entry;
                        Board(player);
                    }
                    break;
                default:
                    player.Notify("无效操作");
                    break;
            }
        }
    }

    private void Start(Entry first, Entry second)
    {
        var (a, deckA, skillA) = first;
        var (b, deckB, skillB) = second;
        Player[] players = [a, b];
        Standing[] scores = [ladder.Read(a.Name).Me, ladder.Read(b.Name).Me];
        int? change = null;
        string? ending = null;
        var game = new GameMatch(seedValue: BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long))),
            firstPlayer: -1, deck: deckA, opponentDeck: deckB, towerSkill: skillA, opponentTowerSkill: skillB);
        var match = new MatchAuthority(game, "server");
        _matches.Add(match);
        for (int i = 0; i < 2; i++)
        {
            players[i].Match = match;
            players[i].Seat = i;
        }
        match.Output += (seat, message) =>
        {
            if (message["view"] is JsonObject view)
                view["ranked"] = RankedProtocol.Node(new RankedMatchInfo(scores[seat], scores[1 - seat],
                    seat == 0 ? change : -change, ending));
            players[seat].Send?.Invoke(message);
        };
        match.Accepted += (_, reason) =>
        {
            if (game.Winner == null) return;
            ending = reason;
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
            _matches.Remove(match);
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
            foreach (var match in _matches.ToArray()) match.Tick(now);
    }
}
