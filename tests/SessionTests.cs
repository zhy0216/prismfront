using System.Text.Json.Nodes;
using System.Text.Json;
using Godot;

namespace Prismfront;

internal static partial class SessionTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private sealed class Peer : IDisposable
    {
        public readonly MatchSession Session = new() { SaveResults = false, BotDelayMs = 0 };
        public JsonObject View = new(), Legal = new();
        public JsonObject? Record;
        public string Status = "";
        public int Seat = -1, Count;

        public Peer()
        {
            Session.Snapshot += (view, legal, seat, events) =>
            {
                Seat = seat;
                View = view;
                Legal = legal;
                Count++;
                Check(legal["player"]!.GetValue<int>() == seat, "legal belongs to another seat");
                string hand = $"p{1 - seat}:hand";
                foreach (var card in view["zones"]![hand]!.AsArray())
                    Check(view["entities"]![card!.ToString()]!["cardId"] == null, "opponent hand exposed");
                if (view["draft"] != null)
                    Check(view["deckLists"]!.AsArray().Count == 0, "decks dealt before draft finished");
                else
                    Check(view["deckLists"]![1 - seat]!["cards"]!.AsObject().All(pair => pair.Value!.AsObject().Count == 2 &&
                        pair.Value["total"] != null && pair.Value["remaining"] != null), "opponent deck breakdown exposed");
                Check(!view.ContainsKey("seed"), "seed exposed");
                foreach (var entry in events.OfType<JsonObject>())
                    if (entry["name"]!.ToString() == "card_drawn"
                        && entry["player"]!.ToString() != view["players"]![seat]!["baseId"]!.ToString())
                        Check(entry["cardId"] == null, "opponent draw exposed");
            };
            Session.Status += text => Status = text;
            Session.Finished += record => Record = record;
        }

        public RankedClient Client => Session.Ranked!;
        public bool MyTurn => Seat >= 0 && View["winner"] == null &&
            (View["pendingInput"] is JsonObject input ? input["player"]!.GetValue<int>() == Seat :
            View["phase"]!.ToString() == "draft_setup" ? Legal["draftSetup"] != null :
            View["phase"]!.ToString() == "deploy" ? !View["deployed"]![Seat]!.GetValue<bool>() :
            View["priority"]!.GetValue<int>() == Seat);

        public void Dispose()
        {
            Session.Close();
            Session.Free();
        }
    }

    private static void ReplayBot(JsonObject record, BotDifficulty difficulty)
    {
        var bot = Bot.LocalBot.Create((int)record["seed"]! ^ 0x5a5a5a5a, difficulty);
        var moves = record["intents"]!.AsArray();
        Recording.Replay(record, (game, _, _) =>
        {
            // Each frame precedes the next recorded move, including the opening pick or deployment.
            if (game.Seq == moves.Count || (int)moves[game.Seq]!["player"]! != 1) return;
            var expected = bot.Choose(game.View(1), game.Legal(1));
            expected["player"] = 1;
            Check(JsonNode.DeepEquals(expected, moves[game.Seq]), $"PvE did not use {difficulty} at seq {game.Seq}");
        });
    }

    private static void Local(string mode, string preset = "mixed", string[]? deck = null, string[]? opponent = null,
        bool draft = false, BotDifficulty difficulty = BotDifficulty.Medium)
    {
        using var peer = new Peer();
        var bot = new MatchBot();
        peer.Session.Start(mode, preset, 7001, deck: deck, opponentDeck: opponent, draft: draft, difficulty: difficulty);
        var opening = new GameMatch(preset, 7001, deck: deck, opponentDeck: opponent, draft: draft);
        Check(JsonNode.DeepEquals(peer.View, opening.View(0)), "local match uses both selected decks");
        if (opponent != null) Array.Clear(opponent);
        Check(peer.Seat == 0 && peer.MyTurn, "initial seat");
        peer.Session.Tick(long.MaxValue);
        peer.Session.Submit(new() { ["t"] = "deploy", ["picks"] = new JsonArray("bad") });
        peer.Session.Submit(new() { ["t"] = "concede", ["seq"] = -1 });
        Check(peer.Count == 1, "timeout, malformed or stale intent advanced local game");
        for (int step = 0; step < 512 && peer.Record == null; step++)
        {
            if (mode == "pve") Check(peer.Seat == 0, "PvE exposed the bot seat");
            else Check(peer.MyTurn, "hotseat selected the wrong player");
            if (peer.MyTurn) peer.Session.Submit(bot.Choose(peer.View, peer.Legal));
            else peer.Session._Process(0);
        }
        Check(peer.Record != null, $"{mode} stalled · {peer.Status}");
        if (mode == "pve") ReplayBot(peer.Record!, difficulty);
        else Simulation.Replay(peer.Record!, false);
        if (draft)
        {
            var record = JsonNode.Parse(peer.Record!.ToJsonString())!.AsObject();
            var replay = Recording.FromMatch(record, peer.Seat);
            Check(record["preset"] == null && record["deck"] == null && record["opponentDeck"] == null &&
                replay.Frames.Take(6).All(f => f.View["draft"] != null) &&
                replay.Frames.Skip(6).Take(2).All(f => (string?)f.View["phase"] == "draft_setup") &&
                (string?)replay.Frames[8].View["phase"] == "deploy" &&
                (string?)record["towerSkill"] == (string?)peer.View["players"]![0]!["towerSkill"] &&
                (string?)record["opponentTowerSkill"] == (string?)peer.View["players"]![1]!["towerSkill"] &&
                JsonNode.DeepEquals(replay.Frames[^1].View, peer.View), "replay all six picks, both setups and the game");
        }
        if (opponent != null)
        {
            var record = JsonNode.Parse(peer.Record!.ToJsonString())!.AsObject();
            var replay = Recording.FromMatch(record, 1);
            Check(JsonNode.DeepEquals(replay.Frames[0].View, opening.View(1)), "opponent's exact initial hand and roster");
            record["opponentDeck"]![0] = "UNKNOWN";
            try { Recording.Replay(record); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("accepted invalid opponent deck in recording");
        }
    }

    private static void PumpUntil(Func<bool> condition, params Peer[] peers)
    {
        long end = System.Environment.TickCount64 + 5000;
        while (!condition())
        {
            if (System.Environment.TickCount64 > end)
                throw new TimeoutException(string.Join(", ", peers.Select(p => $"{p.Seat} seq={p.View["seq"]} {p.Status}")));
            foreach (var peer in peers) peer.Session._Process(0);
            Thread.Sleep(2);
        }
    }

    private static void OpeningFormations()
    {
        foreach (var difficulty in Enum.GetValues<BotDifficulty>())
        {
            var game = new GameMatch();
            foreach (int id in game.Zones["p1:hand"].ToArray()) game.Move(id, "graveyard");
            var bird = game.Create(1, "PF1_G26", "hand");
            var legal = game.Legal(1);
            (int Left, int Right) Choose(int seed)
            {
                var move = Bot.LocalBot.Create(seed, difficulty).Choose(game.View(1), legal);
                var lanes = move["picks"]!.AsArray().Select(p => (int)p!["slot"]!).Order().ToArray();
                return (lanes[0], lanes[1]);
            }
            var before = game.View(1);
            var pair = Choose(57);
            Check(pair.Right - pair.Left == 2 && Choose(57) == pair && JsonNode.DeepEquals(before, game.View(1)),
                "the bird can armor both heroes without changing the live state");
            Check(game.Submit(0, MatchBot.Fallback(game.View(0), game.Legal(0))).Ok && Choose(57) == pair,
                "an unrevealed opposing formation cannot influence the opening");
            game.Players[1].Crystals = 2;
            var spread = Enumerable.Range(1, 16).Select(Choose).Distinct().ToArray();
            Check(spread.Length >= 3 && spread.All(p => p.Right - p.Left >= 3),
                "without mana for the bird the bot spreads out across different lanes");
            game.Players[1].Crystals = 5;
            game.Move(bird.Id, "graveyard");
            game.Create(1, "PF1_G21", "hand"); // Only affects minions.
            game.Create(1, "PF1_G52", "hand"); // Needs blue support.
            game.Create(1, "PF1_B28", "hand"); // Locked before blue debuts.
            Check(Choose(1) == spread[0], "only a playable bonus to both heroes earns the gap");
            game.Create(1, "PF1_R01", "hand");
            var scout = Choose(1);
            Check(scout.Right - scout.Left == 2, "a scout can also boost both heroes");
        }
    }

    private static void DelayedLocalBot()
    {
        using var peer = new Peer();
        peer.Session.BotDelayMs = 5;
        peer.Session.Start("pve", "mixed", 7001, difficulty: BotDifficulty.Insane);
        peer.Session.Submit(MatchBot.Fallback(peer.View, peer.Legal));
        peer.Session.Tick(0);
        Check((int)peer.View["seq"]! == 1, "the bot waits before revealing its deployment");
        PumpUntil(() => (string?)peer.View["phase"] == "actions", peer);
        peer.Session.Submit(new() { ["t"] = "pass" });
        Check(!peer.MyTurn, "the bot is considering a reply");
        peer.Session.Start("hotseat", "red", 9001);
        peer.Session.Tick(long.MaxValue);
        Check((int)peer.View["seq"]! == 0 && peer.MyTurn, "leaving PvE discards pending bot decisions");
    }

    private static void WorkerDecisions()
    {
        var game = new GameMatch("blue", 34);
        var pending = new TaskCompletionSource<JsonObject?>();
        int requests = 0;
        var authority = new MatchAuthority(game, "pve", Bot.LocalBot.Create(123, BotDifficulty.Medium), () => 1000)
        {
            BotDelayMs = 850,
            BotWorker = (view, legal) =>
            {
                Check(JsonNode.DeepEquals(view, game.View(1)) && JsonNode.DeepEquals(legal, game.Legal(1)),
                    "worker only sees the opponent projection and its legal actions");
                requests++;
                return pending.Task;
            }
        };
        authority.Begin();
        authority.Receive(0, new() { ["seq"] = 0, ["intent"] = MatchBot.Fallback(game.View(0), game.Legal(0)) });
        Check(requests == 1, "start the search during the presentation delay");
        pending.SetResult(MatchBot.Fallback(game.View(1), game.Legal(1)));
        authority.Tick(1849);
        Check(game.Seq == 1, "an early reply must wait for the delay");
        authority.Tick(1850);
        Check(game.Seq == 2 && game.Priority == 0, "apply a ready reply once");

        pending = new();
        authority.Receive(0, new() { ["seq"] = 2, ["intent"] = new JsonObject { ["t"] = "pass" } });
        authority.Tick(2000);
        authority.Tick(2100);
        Check(requests == 2 && game.Seq == 3, "keep ticking without blocking or duplicating a pending search");
        pending.SetResult(null);
        authority.Tick(2200);
        Check(game.Seq == 4, "a failed worker falls back to the local bot");
        authority.CancelBot();
    }

    private static void PassUntilRoundThree(Peer a, Peer b)
    {
        // Wait for both views after each public action, including the simultaneous reveal.
        for (int round = 1; round <= 2; round++)
        {
            for (int i = 0; i < 2; i++)
            {
                var actor = a.MyTurn ? a : b;
                int seq = (int)actor.View["seq"]!;
                actor.Session.Submit(new() { ["t"] = "pass" });
                PumpUntil(() => (int)a.View["seq"]! > seq && (int)b.View["seq"]! > seq, a, b);
            }
            foreach (var peer in new[] { a, b })
                if ((string?)peer.View["phase"] == "deploy" && peer.MyTurn)
                    peer.Session.Submit(MatchBot.Fallback(peer.View, peer.Legal));
            PumpUntil(() => (string?)a.View["phase"] == "actions" && (string?)b.View["phase"] == "actions", a, b);
        }
    }

    private static void Hosted(int port)
    {
        using var host = new Peer();
        using var guest = new Peer();
        string address = $"127.0.0.1:{port}";
        var deck = GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_BLUE", "PF1_HERO_FROST").Reverse().ToArray();
        var expected = new GameMatch(seedValue: 123, deck: deck, towerSkill: "draw", opponentTowerSkill: "purify");
        host.Session.Start("host", "spread", 123, address, deck, towerSkill: "draw", opponentTowerSkill: "purify");
        Array.Clear(deck); // Editing the source must not change the game or its recording.
        Check(host.Session.IsListening && host.Count == 0, "host must wait for guest");
        guest.Session.Start("join", "mixed", 999, address, deck: []);
        PumpUntil(() => guest.Count > 0, host, guest);
        Check(host.Seat == 0 && guest.Seat == 1, "seat ownership");
        foreach (var peer in new[] { host, guest })
        {
            var view = expected.View(peer.Seat);
            Check(JsonNode.DeepEquals(peer.View["entities"], view["entities"]) &&
                JsonNode.DeepEquals(peer.View["deckLists"], view["deckLists"]) &&
                !peer.View.ContainsKey("deck"), "both seats get the host's deck counts without its order");
        }
        var deployment = MatchBot.Fallback(guest.View, guest.Legal);
        deployment["picks"]![1]!["slot"] = 6; // Keep both blink heroes alive through the opening cooldown.
        guest.Session.Submit(deployment);
        PumpUntil(() => guest.Count == 2, host, guest);
        Check(host.Count == 1, "secret deploy changed opponent draft");
        host.Session.Tick(long.MaxValue);
        Check(host.View["phase"]!.ToString() == "actions", "deploy timeout");
        PumpUntil(() => (string?)guest.View["phase"] == "actions", host, guest);
        Check((int)guest.View["entities"]!["63"]!["skillCooldown"]! == 1, "guest sees the round-one cooldown tick");
        PassUntilRoundThree(host, guest);
        host.Session.Submit(new() { ["t"] = "use_skill", ["hero"] = 63, ["chosen"] = 66 });
        PumpUntil(() => guest.MyTurn, host, guest);
        Check((bool)guest.View["entities"]!["63"]!["skillUsed"]! &&
            (int)guest.View["entities"]!["63"]!["skillCooldown"]! == 2 &&
            (bool)guest.View["entities"]!["66"]!["flags"]!["stunned"]!, "guest sees the host's skill and its target");
        int seq = (int)guest.View["seq"]!;
        guest.Session.Submit(new() { ["t"] = "use_skill", ["hero"] = 66, ["chosen"] = 63 });
        PumpUntil(() => guest.Status.Contains("stunned"), host, guest);
        Check((int)host.View["seq"]! == seq, "rejected skill does not consume the guest's action");
        guest.Session.Submit(new() { ["t"] = "shift", ["unit"] = 67, ["slot"] = 5 });
        PumpUntil(() => guest.Status.Contains("invalid_skill"), host, guest);
        Check((int)host.View["seq"]! == seq && guest.Legal["shift"]!.AsArray().Count == 0,
            "a guest without shift cannot move a unit by sending a direct command");
        guest.Session.Submit(new() { ["t"] = "tower_skill", ["skill"] = "purify", ["unit"] = "66" });
        PumpUntil(() => guest.Status == "无效操作", host, guest);
        Check((int)host.View["seq"]! == seq, "malformed tower target rejected before spending crystals");
        guest.Session.Submit(new()
        {
            ["t"] = "tower_skill", ["skill"] = "purify", ["unit"] = 66, ["player"] = 0, ["cost"] = 0
        });
        PumpUntil(() => host.MyTurn && !guest.MyTurn, host, guest);
        var player = host.View["players"]![1]!;
        Check((int)player["crystals"]! == 6 && (int)player["towerUses"]! == 1 &&
            host.View["entities"]!["66"]!["flags"]!["stunned"] == null,
            "authority binds the guest's tower skill, recomputes its cost and removes the stun");
        int handSize = (int)host.View["zoneCounts"]!["p0:hand"]!;
        var publicList = guest.View["deckLists"]![0];
        host.Session.Submit(new() { ["t"] = "tower_skill", ["skill"] = "draw" });
        PumpUntil(() => guest.MyTurn, host, guest);
        Check((int)host.View["zones"]!["p0:hand"]![handSize]! == expected.Zones["p0:deck"][4] &&
            (int)guest.View["zoneCounts"]!["p0:hand"]! == handSize + 1 &&
            JsonNode.DeepEquals(guest.View["deckLists"]![0], publicList) &&
            (int)guest.View["players"]![0]!["crystals"]! == 3, "only the host sees the drawn card");
        guest.Session.Submit(new() { ["t"] = "tower_skill", ["skill"] = "purify", ["unit"] = 66 });
        PumpUntil(() => guest.Status == "操作无效 · tower_skill_used", host, guest);
        Check(guest.MyTurn && (string?)guest.Legal["towerSkills"]![0]!["reason"] == "tower_skill_used" &&
            (int)guest.View["players"]![1]!["crystals"]! == 6, "a network client cannot use a second tower skill");
        guest.Status = "";
        guest.Session.Submit(new() { ["t"] = "use_skill", ["hero"] = 67,
            ["chosen"] = new JsonObject { ["slot"] = 4, ["target"] = 63 }, ["player"] = 0 });
        PumpUntil(() => guest.Status == "无效操作", host, guest);
        Check(guest.MyTurn && (int)guest.View["players"]![1]!["crystals"]! == 6,
            "a malformed composite choice cannot spend mana");
        guest.Session.Submit(new() { ["t"] = "use_skill", ["hero"] = 67,
            ["chosen"] = new JsonObject { ["slot"] = 4 }, ["player"] = 0 });
        PumpUntil(() => host.MyTurn && !guest.MyTurn, host, guest);
        Check((int)host.View["slots"]![1]![4]! == 67 &&
            (string?)host.View["entities"]![host.View["slots"]![1]![6]!.ToString()]!["cardId"] == "PF1_ECHO",
            "the guest's blink is bound to its own row and leaves an afterimage");
        guest.Session.Submit(new() { ["t"] = "concede", ["player"] = 0 });
        PumpUntil(() => guest.View["winner"] != null, host, guest);
        Check(host.View["winner"]!.GetValue<int>() == 0, "forged seat accepted");
        var record = JsonNode.Parse(host.Record!.ToJsonString())!.AsObject();
        var replay = Recording.FromMatch(record, 1);
        Check(JsonNode.DeepEquals(replay.Frames[^1].View["players"], guest.View["players"]) &&
            record["intents"]!.AsArray().Where(i => (string?)i!["t"] == "tower_skill")
                .Select(i => ((string?)i!["skill"], (int?)i["cost"])).SequenceEqual([("purify", null), ("draw", null)]),
            "replay reproduces tower uses and costs from the validated intent");
        Check(replay.Frames.Sum(f => f.Events.Count(e => (string?)e!["name"] == "skill_used")) == 2 &&
            (int)replay.Frames[^1].View["entities"]!["67"]!["skillCooldown"]! == 2 &&
            JsonNode.DeepEquals(replay.Frames[^1].View["entities"], guest.View["entities"]),
            "replay reproduces accepted skills, omitting the rejected attempt");
        Check(JsonNode.DeepEquals(replay.Frames[0].View, expected.View(1)), "custom deck replay");
        record["deck"]![0] = "UNKNOWN";
        try { Recording.Replay(record); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("accepted invalid deck in recording");
    }

    private static void DraftSetupEndings()
    {
        // One shared deadline must finish both choices even when seat 1 has initiative.
        var game = new GameMatch(firstPlayer: 1, draft: true);
        var server = new MatchAuthority(game, "server");
        server.Begin();
        for (int i = 0; i < 6; i++) server.Tick(long.MaxValue);
        var picks = game.View(0)["draft"]!["picks"]!;
        server.Tick(long.MaxValue);
        Check(game.Seq == 8 && game.Phase == "deploy" && game.Initiative == 1,
            "a shared setup timeout does not consume the deployment clock");
        for (int seat = 0; seat < 2; seat++)
            Check(game.Players[seat].TowerSkill == GameMatch.DefaultTowerSkill &&
                JsonNode.DeepEquals(game.View(seat)["deckLists"]![seat]!["heroes"], picks[seat]),
                "both teams default to the pick order and shift");

        using var peer = new Peer();
        peer.Session.Start("hotseat", "", 73, draft: true);
        for (int i = 0; i < 6; i++) peer.Session.Submit(MatchBot.Fallback(peer.View, peer.Legal));
        var choice = MatchBot.Fallback(peer.View, peer.Legal);
        choice["towerSkill"] = "draw";
        peer.Session.Submit(choice);
        peer.Session.Submit(new() { ["t"] = "concede" });
        var replay = Recording.Replay(peer.Record!);
        Check(replay.Winner is 0 && replay.Round == 0 && replay.Entities.Count == 2 &&
            (string?)replay.View(0)["draft"]!["setup"]!["towerSkill"] == "draw" &&
            (string?)replay.View(1)["draft"]!["setup"]!["towerSkill"] == "shift" &&
            replay.Legal(1)["draftSetup"] == null, "concession during setup replays without exposing the other choice");
    }

    private static void HostedDraft(int port)
    {
        using var host = new Peer();
        using var guest = new Peer();
        string address = $"127.0.0.1:{port}";
        host.Session.Start("host", "", 73, address, draft: true);
        guest.Session.Start("join", "mixed", 0, address);
        PumpUntil(() => guest.Count > 0, host, guest);
        var choice = MatchBot.Fallback(host.View, host.Legal);
        guest.Session.Submit(choice);
        PumpUntil(() => guest.Status.Contains("wrong_player"), host, guest);
        Check(host.Count == 1 && guest.Count == 1, "rejected out-of-turn pick");
        host.Session.Tick(long.MaxValue);
        PumpUntil(() => guest.MyTurn, host, guest);
        Check(JsonNode.DeepEquals(host.View["draft"], guest.View["draft"]) &&
            JsonNode.DeepEquals(guest.View["draft"]!["picks"]![0]![0], choice["hero"]),
            "host timeout auto-picks and broadcasts the same offer");
        guest.Session.Submit(new() { ["t"] = "draft", ["hero"] = 2 });
        PumpUntil(() => guest.Status == "无效操作", host, guest);
        guest.Session.Submit(new() { ["t"] = "concede" });
        PumpUntil(() => guest.View["winner"] != null, host, guest);
        var replay = Recording.Replay(host.Record!);
        Check(replay.Winner is 0 && JsonNode.DeepEquals(replay.View(0)["draft"], guest.View["draft"]),
            "replay restores the pick and refill after a draft timeout and early concession");

        host.Session.Start("host", "", 73, address, draft: true);
        guest.Session.Start("join", "mixed", 0, address);
        PumpUntil(() => guest.View["winner"] == null && guest.Session.CanSubmit, host, guest);
        for (int i = 1; i <= 6; i++)
        {
            host.Session.Tick(long.MaxValue);
            PumpUntil(() => (int)guest.View["seq"]! == i, host, guest);
        }
        Check(host.MyTurn && guest.MyTurn && (string?)guest.View["phase"] == "draft_setup", "simultaneous LAN setup");
        var setup = MatchBot.Fallback(guest.View, guest.Legal);
        setup["heroes"]![0] = 17;
        guest.Session.Submit(setup);
        PumpUntil(() => guest.Status == "无效操作", host, guest);
        setup = MatchBot.Fallback(guest.View, guest.Legal);
        setup["towerSkill"] = "unavailable";
        guest.Session.Submit(setup);
        PumpUntil(() => guest.Status.Contains("invalid_skill"), host, guest);
        setup["towerSkill"] = "recall";
        setup["player"] = host.Seat;
        var order = setup["heroes"]!.AsArray().Reverse().Select(id => (string)id!).ToArray();
        setup["heroes"] = JsonSerializer.SerializeToNode(order);
        guest.Session.Submit(setup);
        PumpUntil(() => !guest.MyTurn, host, guest);
        Check((int)host.View["seq"]! == 6 && (int)guest.View["seq"]! == 7 && host.MyTurn &&
            (bool)guest.View["draft"]!["setup"]!["confirmed"]!, "only the bound guest receives the confirmation");
        var hostPicks = host.View["draft"]!["picks"]![0];
        host.Session.Tick(long.MaxValue);
        PumpUntil(() => (string?)guest.View["phase"] == "deploy", host, guest);
        Check((int)host.View["seq"]! == 8 && (int)guest.View["seq"]! == 8 &&
            JsonNode.DeepEquals(host.View["deckLists"]![0]!["heroes"], hostPicks) &&
            JsonNode.DeepEquals(host.View["deckLists"]![1]!["heroes"], setup["heroes"]) &&
            (string?)host.View["players"]![0]!["towerSkill"] == "shift" &&
            (string?)host.View["players"]![1]!["towerSkill"] == "recall",
            "setup timeout keeps the guest's choices, defaults the host and gives deployment its own clock");
        host.Session.Submit(new() { ["t"] = "concede" });
        Check(Recording.Replay(host.Record!).Players[1].TowerSkill == "recall", "timed setup and bound seat replay");
    }

    private static void Reconnect(int port)
    {
        using var host = new Peer();
        host.Session.Start("host", "concentrated", 7001, $"127.0.0.1:{port}", towerSkill: "initiative");
        var hello = new JsonObject { ["version"] = MatchAuthority.ProtocolVersion, ["bundle"] = GameMatch.BundleId, ["hello"] = "" };
        using var guest = new ENetMultiplayerPeer();
        guest.PeerConnected += id =>
        {
            guest.SetTargetPeer(1);
            guest.PutPacket(JsonSerializer.SerializeToUtf8Bytes(hello));
        };
        void Connect()
        {
            Check(guest.CreateClient("127.0.0.1", port) == Error.Ok, "connect");
            PumpUntil(() => { guest.Poll(); return guest.GetAvailablePacketCount() > 0; }, host);
            string token = JsonNode.Parse(guest.GetPacket())!["token"]!.GetValue<string>();
            Check(token.Length >= 32, "missing reconnect token");
            hello["hello"] = token;
        }
        void Drop()
        {
            guest.DisconnectPeer(1);
            PumpUntil(() => { guest.Poll(); return host.Status.Contains("掉线"); }, host);
            guest.Close();
        }
        Connect();
        host.Session.Submit(MatchBot.Fallback(host.View, host.Legal));
        Drop();
        int count = host.Count;
        host.Session.Tick(System.Environment.TickCount64 + 31000);
        Check(host.Count == count, "action timer advanced while paused");
        using (var stranger = new Peer())
        {
            stranger.Session.Start("join", "mixed", 0, $"127.0.0.1:{port}");
            PumpUntil(() => stranger.Status.Contains("凭据") || stranger.Count > 0, host, stranger);
            Check(stranger.Count == 0, "a new client claimed an existing seat");
        }
        Connect();
        Check(host.Count == count + 1 && host.View["deployed"]![0]!.GetValue<bool>(), "resume lost pending deployment");
        Check(host.View["players"]!.AsArray().All(p => (string)p!["towerSkill"]! == "initiative"),
            "both LAN seats retain the host deck's skill across reconnects");
        host.Session.Tick(long.MaxValue); // Complete the guest's deployment.
        host.Session.Submit(new() { ["t"] = "play_card", ["card"] = 4, ["slot"] = 2 });
        host.Session.Tick(long.MaxValue); // The guest passes first.
        host.Session.Submit(new() { ["t"] = "tower_skill", ["skill"] = "initiative" });
        Drop();
        Connect();
        Check((int?)host.View["priority"] == 0 && (bool?)host.View["players"]![0]!["quickReady"] == true &&
            (bool?)host.Legal["pass"]!["legal"] == true, "reconnect after quickcast keeps the caster in control");
        host.Session.Tick(long.MaxValue);
        Check((int?)host.View["consecutivePasses"] == 1 && (int?)host.View["priority"] == 1,
            "passing after quickcast still allows a response");
        host.Session.Tick(long.MaxValue);
        Check((int?)host.View["round"] == 2 && (int?)host.View["initiative"] == 0,
            "the guest passed last, so the host opens round two");
        Drop();
        host.Session.Tick(long.MaxValue);
        Check(host.Record?["reason"]?.ToString() == "disconnect_timeout"
            && host.Record["winner"]!.GetValue<int>() == 0, "disconnect did not forfeit");
        Check(Recording.Replay(host.Record!).Initiative == (int?)host.View["initiative"], "replay preserves initiative");
    }

    private static void ClientRetries(int port)
    {
        using var server = new ENetMultiplayerPeer();
        using var client = new RoomTransport();
        Check(server.CreateServer(port, 2) == Error.Ok, "test room failed");
        bool acknowledged = false;
        client.Status += text => acknowledged |= text.Contains("已连接");
        Check(client.Join("127.0.0.1", port) == Error.Ok, "client failed");
        bool Poll()
        {
            client.Poll();
            server.Poll();
            return server.GetAvailablePacketCount() > 0;
        }
        PumpUntil(Poll);
        int original = server.GetPacketPeer();
        Check(JsonNode.Parse(server.GetPacket())!["hello"]!.ToString() == "", "unexpected initial token");
        server.SetTargetPeer(original);
        server.PutPacket(JsonSerializer.SerializeToUtf8Bytes(new { token = "test-token" }));
        PumpUntil(() => { Poll(); return acknowledged; });
        server.DisconnectPeer(original);
        PumpUntil(Poll);
        Check(JsonNode.Parse(server.GetPacket())!["hello"]!.ToString() == "test-token", "client lost token");
        server.Close();
    }

    public static void Online(string preset, int seed, int port)
    {
        using var server = new Peer();
        using var a = new Peer();
        using var b = new Peer();
        string address = $"127.0.0.1:{port}";
        server.Session.Start("server", preset, seed, address);
        Check(server.Session.IsListening, server.Status);
        foreach (var peer in new[] { a, b })
        {
            var bot = new MatchBot();
            peer.Session.Snapshot += (_, _, _, _) =>
            {
                if (peer.MyTurn) peer.Session.Submit(bot.Choose(peer.View, peer.Legal));
            };
            peer.Session.Start("join", preset, 0, address);
        }
        PumpUntil(() => a.View["winner"] != null && b.View["winner"] != null, server, a, b);
        Check(a.Seat != b.Seat && server.Record != null, "two distinct seats required");
        foreach (string key in new[] { "winner", "seq", "round" })
            Check(JsonNode.DeepEquals(a.View[key], b.View[key]) && JsonNode.DeepEquals(a.View[key], server.Record![key]),
                $"peers disagree on {key}");
        GD.Print($"ONLINE_MATCH_OVER winner={a.View["winner"]} seq={a.View["seq"]} round={a.View["round"]}");
        Simulation.Replay(server.Record!, false);
    }

    private static void RoundRobinScores()
    {
        static JsonObject Pair(string first, string second, int a, int b, int draws) => new()
        {
            ["p0"] = first, ["p1"] = second, ["completedGames"] = a + b + draws,
            ["wins"] = new JsonObject { ["0"] = a, ["1"] = b, ["draw"] = draws }
        };
        var table = Simulation.Standings(["red", "green", "blue"],
            [Pair("red", "green", 2, 0, 1), Pair("green", "red", 1, 0, 0), Pair("red", "blue", 0, 0, 0)]);
        Check((int)table["red"]!["games"]! == 4 && (int)table["red"]!["wins"]! == 2 &&
            (int)table["red"]!["losses"]! == 1 && (int)table["red"]!["draws"]! == 1 &&
            (double)table["red"]!["score"]! == .625 && (double)table["green"]!["score"]! == .375,
            "standings count each seat and award half a point per draw");
        Check(table["blue"]!["score"] == null, "unfinished games give no score");
    }

    public static void Run()
    {
        RoundRobinScores();
        BattleClocks();
        CustomBoards();
        var trained = Bot.LocalBot.Profile(BotDifficulty.Insane);
        Check(trained is
            { Planning.Model: not null, Planning.Continuation: not null, Selection.Lookahead: > 0 },
            "the strongest local bot needs the trained position model, follow-ups and draft search");
        var easy = Bot.LocalBot.Profile(BotDifficulty.Easy);
        var medium = Bot.LocalBot.Profile(BotDifficulty.Medium);
        Check(easy.Planning?.Model == trained.Planning?.Model && medium.Planning?.Model == trained.Planning?.Model &&
            easy.Planning?.Blend < medium.Planning?.Blend && medium.Planning?.Blend < trained.Planning?.Blend &&
            easy.Selection == null && medium.Selection?.Lookahead == 0,
            "the easier levels share the model with progressively stronger evaluation and draft planning");
        OpeningFormations();
        DelayedLocalBot();
        WorkerDecisions();
        foreach (var difficulty in Enum.GetValues<BotDifficulty>())
        {
            Local("pve", difficulty: difficulty);
            Local("pve", draft: true, difficulty: difficulty);
        }
        Local("hotseat");
        Local("hotseat", draft: true);
        Local("pve", "breakthrough");
        Local("hotseat", "breakthrough");
        Local("hotseat", "dawn");
        Local("pve", "thunder");
        Local("pve", "dawn");
        Local("pve", "convoy");
        Local("pve", "vesper");
        Local("pve", "gale", opponent: GameMatch.BuildDeck("PF1_HERO_BULL", "PF1_HERO_SHELL", "PF1_HERO_CLOCK"));
        Local("pve", "red", opponent: GameMatch.BuildDeck("PF1_HERO_MOON", "PF1_HERO_STAR", "PF1_HERO_BLUE"));
        Local("hotseat", deck: GameMatch.BuildDeck("PF1_HERO_MIRROR", "PF1_HERO_FROST", "PF1_HERO_DUEL"),
            opponent: GameMatch.BuildDeck("PF1_HERO_GREEN", "PF1_HERO_BULL", "PF1_HERO_BREACH"));
        foreach (string preset in GameMatch.ColorPresets) Local("pve", preset);
        int port = Random.Shared.Next(22000, 48000);
        Hosted(port);
        DraftSetupEndings();
        HostedDraft(port + 5);
        Online("spread", 7401, port + 1);
        Online("breakthrough", 7001, port + 4);
        Reconnect(port + 2);
        ClientRetries(port + 3);
        GD.Print("SESSION_TESTS_OK");
    }
}
