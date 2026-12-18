using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal static partial class SessionTests
{
    // Called by tests/ranked.sh against a separate Kestrel process and throwaway database.
    public static void Ranked(int port, string directory, bool restart)
    {
        if (directory == "") throw new ArgumentException("请运行 tests/ranked.sh");
        string address = $"127.0.0.1:{port}";
        RankedProfile sun = new(address, "日轮"), frost = new(address, "霜潮"),
            third = new(address, "远行者"), fourth = new(address, "Moon");
        Check(sun.Endpoint() == $"ws://127.0.0.1:{port}/pvp" &&
            new RankedProfile("wss://cards.example", "Moon").Endpoint() == "wss://cards.example/pvp", "server URLs");
        using var a = new Peer();
        using var b = new Peer();
        using var c = new Peer();
        using var d = new Peer();
        Peer[] all = [a, b, c, d];
        void Wait(Func<bool> condition) => PumpUntil(condition, all);
        a.Session.ConnectRanked(sun, directory);
        b.Session.ConnectRanked(frost, directory);
        c.Session.ConnectRanked(third, directory);
        d.Session.ConnectRanked(fourth, directory);
        Wait(() => all.All(p => p.Client.Board != null));
        if (restart)
        {
            Check(all.All(p => p.Client.Board!.Top.Length == 4), "persistence after server restart");
            Check(c.Client.Board!.Me is { Wins: 1, Rating: 1016 } && d.Client.Board!.Me is { Losses: 1, Rating: 984 },
                "saved win and loss");
            FullLadder(c, d, address, directory);
            GD.Print("RANKED_RESTART_OK");
            return;
        }
        Check(all.All(p => p.Client.Board!.Me is { Rating: 1000, Rank: 0 } && p.Client.Board.Top.Length == 0),
            "new accounts must earn a rank");
        using (var other = new Peer())
        {
            other.Session.ConnectRanked(sun, directory);
            PumpUntil(() => other.Status != "", other);
            Check(other.Status.Contains("已在线"), "duplicate login: " + other.Status);
            other.Status = "";
            other.Session.ConnectRanked(fourth with { Name = "moon" }, Path.Combine(directory, "other"));
            PumpUntil(() => other.Status != "", other);
            Check(other.Status.Contains("已被使用"), "name alone cannot claim a player: " + other.Status);
        }
        string[] deckA = GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_MIRROR", "PF1_HERO_FROST");
        string[] deckB = GameMatch.Presets.GetProperty("breakthrough").Deserialize<string[]>()!;
        a.Client.Queue([.. Enumerable.Repeat(deckA[0], 30)]);
        Wait(() => !a.Client.Pending);
        Check(!a.Client.Board!.Queued && a.Status.Contains("牌组"), "invalid deck rejected");
        a.Client.Queue(deckA, "unknown");
        Wait(() => !a.Client.Pending);
        Check(!a.Client.Board!.Queued && a.Status.Contains("牌组"), "invalid tower skill rejected");
        a.Client.Queue(deckA);
        Wait(() => a.Client.Board?.Queued == true);
        a.Client.Cancel();
        Wait(() => a.Client.Board?.Queued == false);
        b.Client.Queue(deckB, "recall");
        Wait(() => b.Client.Board?.Queued == true);
        Check(a.Count == 0, "cancel must leave the queue");
        a.Client.Queue(deckA, "draw");
        Wait(() => a.Count == 1 && b.Count == 1);
        Check(a.Seat == 1 && b.Seat == 0, "queue order");
        Check((string)a.Legal["towerSkills"]!.AsArray().Single()!["skill"]! == "draw" &&
            (string)b.Legal["towerSkills"]!.AsArray().Single()!["skill"]! == "recall",
            "ranked players each get their own tower skill");
        foreach (var (peer, deck) in new[] { (a, deckA), (b, deckB) })
        {
            var heroes = peer.View["zones"]![$"p{peer.Seat}:fountain"]!.AsArray()
                .Select(id => (string)peer.View["entities"]![id!.ToString()]!["cardId"]!);
            Check(heroes.SequenceEqual(GameMatch.DeckHeroes(deck).Take(2)) &&
                JsonNode.DeepEquals(peer.Legal["deploy"]!["heroes"], peer.View["zones"]![$"p{peer.Seat}:fountain"]),
                "server offers the two starters from each player's own deck");
            Check(!peer.View.ContainsKey("deck") && !peer.View.ContainsKey("key"), "private data");
        }

        c.Client.Queue(deckA);
        Wait(() => c.Client.Board?.Queued == true);
        d.Client.Queue(deckB);
        Wait(() => c.Count == 1 && d.Count == 1);
        a.Session.Submit(MatchBot.Fallback(a.View, a.Legal));
        Wait(() => a.Count == 2);
        a.Session.Close();
        Wait(() => !b.Session.CanSubmit);
        Check(b.Count == 1 && c.Count == 1 && d.Count == 1, "secret submission and match isolation");

        // Try to submit a stale win, then concede with a forged player number.
        d.Client.Send(new() { ["seq"] = -1, ["intent"] = new JsonObject { ["t"] = "concede" } });
        Wait(() => d.Count == 2);
        Check(d.View["winner"] == null && (int)d.View["seq"]! == 0, "stale sequence");
        d.Session.Submit(new() { ["t"] = "concede", ["player"] = c.Seat });
        Wait(() => c.Client.Board != null && d.Client.Board != null);
        Check(c.Client.Board!.Me is { Rank: 1, Rating: 1016, Wins: 1 } &&
            d.Client.Board!.Me is { Rank: 2, Rating: 984, Losses: 1 }, "server owns result and Elo");
        Check((int)c.View["ranked"]!["change"]! == 16 && (int)d.View["ranked"]!["change"]! == -16,
            "both players see their own result");
        Check(b.Count == 1 && !b.Session.CanSubmit, "second game left first paused");

        a.Session.ConnectRanked(sun, directory);
        Wait(() => a.Count > 2 && b.Session.CanSubmit);
        Check((bool)a.View["deployed"]![a.Seat]! && a.Session.CanSubmit, "resume by saved identity");
        b.Session.Submit(MatchBot.Fallback(b.View, b.Legal));
        Wait(() => (string?)a.View["phase"] == "actions" && (string?)b.View["phase"] == "actions");
        var first = a.MyTurn ? a : b;
        var skill = first.Legal["actions"]!.AsArray().First(row => (string?)row!["t"] == "use_skill")!["intent"]!;
        string hero = skill["hero"]!.ToString();
        first.Session.Submit(skill.AsObject());
        Wait(() => (bool?)a.View["entities"]![hero]!["skillUsed"] == true &&
            (bool?)b.View["entities"]![hero]!["skillUsed"] == true);
        int cooldown = (int)a.View["entities"]![hero]!["skillCooldown"]!;
        // The server closes only this socket for an oversized frame. Keep the
        // game client alive to exercise its actual automatic reconnect loop.
        int beforeDrop = b.Count;
        b.Client.Send(new() { ["padding"] = new string('x', 4096) });
        Wait(() => !a.Session.CanSubmit && !b.Session.CanSubmit);
        Wait(() => a.Session.CanSubmit && b.Session.CanSubmit && b.Count > beforeDrop);
        Check((bool)a.View["deployed"]![a.Seat]! && (bool)b.View["entities"]![hero]!["skillUsed"]! &&
            cooldown > 0 && (int)b.View["entities"]![hero]!["skillCooldown"]! == cooldown,
            "automatic reconnect retained deployment and skill cooldown");
        var bot = new MatchBot();
        for (int i = 0; i < 512 && a.View["winner"] == null; i++)
        {
            // Wait for this actor's own response to avoid double-sending a stale choice.
            Wait(() => a.MyTurn || b.MyTurn || a.View["winner"] != null || b.View["winner"] != null);
            if (a.View["winner"] != null || b.View["winner"] != null) break;
            var actor = a.MyTurn ? a : b;
            int before = actor.Count;
            actor.Session.Submit(bot.Choose(actor.View, actor.Legal));
            Wait(() => actor.Count > before);
            Thread.Sleep(35);
        }
        Wait(() => a.Client.Board != null && b.Client.Board != null);
        Check(a.View["winner"] != null && JsonNode.DeepEquals(a.View["winner"], b.View["winner"])
            && JsonNode.DeepEquals(a.View["seq"], b.View["seq"]) && a.Client.Board!.Top.Length == 4, "terminal projections");
        Check(a.Client.Board!.Top.Sum(s => s.Rating) == 4000 &&
            a.Client.Board.Top.All(s => s.Wins + s.Losses + s.Draws == 1), "one settlement per match");
        GD.Print($"RANKED_TESTS_OK winner={a.View["winner"]} round={a.View["round"]} seq={a.View["seq"]}");
    }

    private static void FullLadder(Peer winner, Peer loser, string address, string directory)
    {
        string[] deck = GameMatch.Presets.GetProperty("mixed").Deserialize<string[]>()!;
        void Play(Peer rival)
        {
            winner.Client.Queue(deck);
            PumpUntil(() => winner.Client.Board?.Queued == true, winner, rival);
            rival.Client.Queue(deck);
            PumpUntil(() => winner.Session.CanSubmit && rival.Session.CanSubmit, winner, rival);
            rival.Session.Submit(new() { ["t"] = "concede" });
            PumpUntil(() => winner.Client.Board != null && rival.Client.Board != null, winner, rival);
        }
        Play(loser);
        Check(winner.Client.Board!.Me.Rating == 1031 && loser.Client.Board!.Me.Rating == 969, "Elo adjusts to prior ratings");
        for (int i = 0; i < 7; i++)
        {
            using var challenger = new Peer();
            challenger.Session.ConnectRanked(new(address, $"挑战者{i + 1}"), directory);
            PumpUntil(() => challenger.Client.Board != null, challenger);
            Play(challenger);
        }
        loser.Client.Refresh();
        PumpUntil(() => !loser.Client.Pending, loser);
        var board = loser.Client.Board!;
        Check(board.Top.Length == 10 && board.Me.Rank == 11 && !board.Top.Contains(board.Me), "own rank beyond top ten");
        Check(board.Top[0].Wins == 9 && board.Top.Select(p => p.Rank).SequenceEqual(Enumerable.Range(1, 10)),
            "sorted standings after repeated matches");
    }
}
