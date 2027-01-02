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
            RankedBots(a, b, sun, directory);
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
        string[] deckA = GameMatch.BuildDeck("PF1_HERO_FROST", "PF1_HERO_MIRROR", "PF1_HERO_RED");
        string[] deckB = GameMatch.Presets.GetProperty("breakthrough").Deserialize<string[]>()!;
        CustomRooms(address, directory, deckA, deckB);
        a.Client.Queue([.. Enumerable.Repeat(deckA[0], 30)]);
        Wait(() => !a.Client.Pending);
        Check(!a.Client.Board!.Queued && a.Status.Contains("牌组"), "invalid deck rejected");
        a.Client.Queue(deckA[1..]);
        Wait(() => !a.Client.Pending);
        Check(!a.Client.Board!.Queued && a.Status.Contains("牌组"), "a short deck cannot enter matchmaking");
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
        c.Client.QueueDraft();
        Wait(() => c.Client.Board is { Queued: true, Draft: true });
        c.Client.Queue(deckA);
        Wait(() => !c.Client.Pending);
        Check(c.Client.Board is { Queued: true, Draft: true } && b.Client.Board is { Queued: true, Draft: false },
            "a player cannot enter both queues");
        c.Client.Cancel();
        Wait(() => c.Client.Board is { Queued: false, Draft: false });
        d.Client.QueueDraft();
        Wait(() => d.Client.Board is { Queued: true, Draft: true });
        a.Client.Queue(deckA, "draw");
        Wait(() => a.Count == 1 && b.Count == 1);
        Check(a.Seat == 1 && b.Seat == 0, "queue order");
        Check((string)a.Legal["towerSkills"]!.AsArray().Single()!["skill"]! == "draw" &&
            (string)b.Legal["towerSkills"]!.AsArray().Single()!["skill"]! == "recall",
            "ranked players each get their own tower skill");
        foreach (var (peer, deck) in new[] { (a, deckA), (b, deckB) })
        {
            Check((int)peer.View["rules"]!["board"]!["slots"]! == 7, "ranked play uses seven lanes");
            var heroes = peer.View["zones"]![$"p{peer.Seat}:fountain"]!.AsArray()
                .Select(id => (string)peer.View["entities"]![id!.ToString()]!["cardId"]!);
            Check(heroes.SequenceEqual(GameMatch.DeckHeroes(deck).Take(2)) &&
                JsonNode.DeepEquals(peer.Legal["deploy"]!["heroes"], peer.View["zones"]![$"p{peer.Seat}:fountain"]),
                "server offers the two starters from each player's own deck");
            Check(!peer.View.ContainsKey("deck") && !peer.View.ContainsKey("key"), "private data");
        }

        c.Client.QueueDraft();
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
        RankedDraft(c, d, third, directory);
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
        PassUntilRoundThree(a, b);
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

    // The restarted fixture has a two-second wait, shorter than PumpUntil's deadline.
    private static void RankedBots(Peer constructed, Peer draft, RankedProfile profile, string directory)
    {
        void Wait(Func<bool> done) => PumpUntil(done, constructed, draft);
        static Standing Opponent(Peer p) =>
            p.View["ranked"]!["opponent"]!.Deserialize<Standing>(JsonSerializerOptions.Web)!;
        var original = constructed.Client.Board!.Me;
        constructed.Client.Queue(GameMatch.Presets.GetProperty("mixed").Deserialize<string[]>()!, "draw");
        draft.Client.QueueDraft();
        Wait(() => constructed.Client.Board?.Queued == true && draft.Client.Board?.Queued == true);
        Check(constructed.Status.Contains("AI") && draft.Status.Contains("AI"), "tell both queues about rated AI");
        Wait(() => constructed.Session.CanSubmit && draft.Session.CanSubmit);
        var bot = Opponent(constructed);
        Check(bot.IsBot && !RankedProtocol.ValidName(bot.Name) && Opponent(draft).IsBot &&
            Opponent(draft).Name != bot.Name, "different AI identities for concurrent games");
        Check((string?)constructed.View["phase"] == "deploy" && (string?)draft.View["phase"] == "draft" &&
            (string?)constructed.View["players"]![constructed.Seat]!["towerSkill"] == "draw", "preserve queue formats and deck");

        // Leave before the AI has locked its secret deployment, then resume.
        constructed.Session.Close();
        constructed.Session.ConnectRanked(profile, directory, TimeSpan.FromSeconds(5));
        Wait(() => constructed.Session.CanSubmit);
        Check(Opponent(constructed) == bot, "the assigned bot survives a reconnect");
        constructed.Session.Submit(MatchBot.Fallback(constructed.View, constructed.Legal));
        Wait(() => (string?)constructed.View["phase"] == "actions");
        int afterBotAction = (int)constructed.View["seq"]! + (constructed.MyTurn ? 2 : 1);
        if (constructed.MyTurn) constructed.Session.Submit(new() { ["t"] = "pass" });
        Wait(() => (int)constructed.View["seq"]! >= afterBotAction);
        constructed.Session.Submit(new() { ["t"] = "concede" });
        Wait(() => constructed.Client.Board != null);
        var me = constructed.Client.Board!.Me;
        var winner = Opponent(constructed);
        int delta = (int)constructed.View["ranked"]!["change"]!;
        Check(winner.Wins == 1 && me.Losses == original.Losses + 1 && delta < 0 &&
            winner.Rating == bot.Rating - delta && me.Rating == original.Rating + delta &&
            constructed.Client.Board.Top.Contains(winner), "one Elo settlement and a visible AI standing");

        while ((string?)draft.View["phase"] is "draft" or "draft_setup" or "deploy")
        {
            int seq = (int)draft.View["seq"]!;
            if (draft.MyTurn) draft.Session.Submit(MatchBot.Fallback(draft.View, draft.Legal));
            Wait(() => (int)draft.View["seq"]! > seq);
        }
        Check((string?)draft.View["phase"] == "actions" && draft.View["deckLists"]!.AsArray().Count == 2,
            "AI drafts, confirms its lineup and deploys");
        draft.Session.Submit(new() { ["t"] = "concede" });
        Wait(() => draft.Client.Board != null);
        Check(Opponent(draft).Wins == 1, "independent draft settlement");
        GD.Print("RANKED_BOTS_OK");
    }

    private static void RankedDraft(Peer c, Peer d, RankedProfile third, string directory)
    {
        void Wait(Func<bool> condition) => PumpUntil(condition, c, d);
        Check(c.Seat == 1 && d.Seat == 0 && (string?)c.View["phase"] == "draft", "independent draft queue");
        var (a, b) = c.MyTurn ? (c, d) : (d, c);
        List<string>[] picked = [[], []];
        foreach (var actor in new[] { a, b, b, a, b, a })
        {
            int seq = (int)c.View["seq"]!;
            Check(actor.MyTurn && JsonNode.DeepEquals(c.View["draft"], d.View["draft"]) &&
                actor.Legal["draft"]!.AsArray().Count == 3 &&
                JsonNode.DeepEquals(actor.Legal["draft"], actor.View["draft"]!["offers"]), "all three shared offers are selectable");
            string hero = (string)actor.Legal["draft"]![0]!;
            picked[actor.Seat].Add(hero);
            actor.Session.Submit(new() { ["t"] = "draft", ["hero"] = hero });
            Wait(() => (int)c.View["seq"]! == seq + 1 && (int)d.View["seq"]! == seq + 1);
            if (seq != 0) continue;
            var before = c.View["draft"];
            c.Session.Close();
            Wait(() => !d.Session.CanSubmit);
            c.Session.ConnectRanked(third, directory);
            Wait(() => c.Session.CanSubmit && d.Session.CanSubmit);
            Check(JsonNode.DeepEquals(before, c.View["draft"]), "draft offers and picks survive reconnection");
        }
        Check(c.MyTurn && d.MyTurn && (string?)c.View["phase"] == "draft_setup" &&
            (string?)d.View["phase"] == "draft_setup", "both ranked players can set up at once");
        foreach (var team in picked) team.Reverse();
        void Confirm(Peer peer, string skill) => peer.Session.Submit(new()
        {
            ["t"] = "draft_setup", ["heroes"] = JsonSerializer.SerializeToNode(picked[peer.Seat]), ["towerSkill"] = skill
        });
        Confirm(c, "draw");
        Wait(() => !c.MyTurn);
        Check(d.MyTurn && (int)d.View["seq"]! == 6, "private confirmation leaves the other player's turn intact");
        c.Session.Close();
        Wait(() => !d.Session.CanSubmit);
        c.Session.ConnectRanked(third, directory);
        Wait(() => c.Session.CanSubmit && d.Session.CanSubmit);
        Check(!c.MyTurn && (string?)c.View["draft"]!["setup"]!["towerSkill"] == "draw" &&
            JsonNode.DeepEquals(c.View["draft"]!["setup"]!["heroes"], JsonSerializer.SerializeToNode(picked[c.Seat])) &&
            (string?)d.View["players"]![c.Seat]!["towerSkill"] == "shift" &&
            (string?)d.View["draft"]!["setup"]!["towerSkill"] == "shift" && d.MyTurn,
            "ranked reconnect restores the confirmed setup only for its owner");
        Confirm(d, "initiative");
        Wait(() => (string?)c.View["phase"] == "deploy" && (string?)d.View["phase"] == "deploy");
        foreach (var peer in new[] { c, d })
        {
            var deck = peer.View["deckLists"]![peer.Seat]!;
            Check((string?)peer.View["phase"] == "deploy" && (int)peer.View["initiative"]! == a.Seat &&
                (string?)peer.View["players"]![c.Seat]!["towerSkill"] == "draw" &&
                (string?)peer.View["players"]![d.Seat]!["towerSkill"] == "initiative" &&
                deck["heroes"]!.AsArray().Select(id => (string)id!).SequenceEqual(picked[peer.Seat]) &&
                deck["cards"]!.AsObject().Sum(card => (int)card.Value!["total"]!) == GameMatch.DeckSize,
                "ranked draft builds both decks and gives first picker initiative");
        }
    }

    // Account requests use a separate socket even when a match is queued.
    public static void AccountSync(int port, string directory, string mailbox)
    {
        if (directory == "") throw new ArgumentException("请运行 tests/ranked.sh");
        var account = new RankedProfile($"127.0.0.1:{port}", "云上");
        string other = Path.Combine(directory, "device2");
        using var lobby = new Peer();
        using var request = new Peer();
        void Wait() => PumpUntil(() => !request.Client.Connecting, request, lobby);
        void Login(string folder, bool register)
        {
            string challenge = "";
            request.Session.NewRankedClient().SendCode(account, "decks@example.org", value => challenge = value);
            Wait();
            Check(challenge.Length == 32, "request email login " + request.Status);
            bool signedIn = false;
            string ticket = "";
            void SignedIn(RankedProfile profile, bool created) => signedIn = profile == account && created == register;
            request.Session.NewRankedClient().VerifyCode(account, folder, challenge, File.ReadAllText(mailbox),
                SignedIn, (value, _) => ticket = value);
            Wait();
            if (register)
            {
                Check(!signedIn && ticket.Length == 64 && !account.Saved(folder), "choose a name before creating the account");
                request.Session.NewRankedClient().Register(account, folder, ticket, SignedIn,
                    (_, message) => throw new InvalidDataException(message));
                Wait();
            }
            Check(signedIn && account.HasSession(folder), "email login " + request.Status);
        }

        DeckSyncPage Sync(string folder, long after, DeckRevision? revision = null)
        {
            DeckSyncPage? result = null;
            request.Session.NewRankedClient().SyncDecks(account, folder, after, revision, page => result = page);
            Wait();
            return result ?? throw new InvalidDataException("deck sync " + request.Status);
        }

        StoryProgress Story(string folder, int cleared, int puzzles = 0)
        {
            StoryProgress? result = null;
            request.Session.NewRankedClient().SyncStory(account, folder, new(cleared, puzzles), (progress, supportsHeroes) =>
            {
                Check(supportsHeroes, "server advertises hero puzzle sync");
                result = progress;
            });
            Wait();
            return result ?? throw new InvalidDataException("story sync " + request.Status);
        }

        request.Session.NewRankedClient().SyncStory(account, directory, new(2), (_, _) => throw new InvalidDataException());
        Check(!request.Client.Connecting && request.Status.Contains("邮箱") && !account.Saved(directory),
            "story sync never registers a guest");
        request.Session.NewRankedClient().SyncDecks(account, directory, 0, null, _ => throw new InvalidDataException());
        Check(!request.Client.Connecting && request.Status.Contains("邮箱") && !account.Saved(directory),
            "sync never registers a guest");
        Login(directory, true);
        var deck = new SavedDeck("星辰", GameMatch.Presets.GetProperty("mixed").Deserialize<string[]>()!, "draw");
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var first = new DeckRevision(Guid.NewGuid().ToString("N"), now, deck);
        var edited = new DeckRevision(Guid.NewGuid().ToString("N"), now + 1, deck with { TowerSkill = "recall" });
        int logins = 0;
        lobby.Session.ConnectRanked(account, directory);
        lobby.Client.SignedIn += profile => { if (profile == RankedProfile.Last(directory)) logins++; };
        PumpUntil(() => lobby.Client.Board?.EmailBound == true, lobby);
        lobby.Client.Queue(deck.Cards);
        PumpUntil(() => lobby.Client.Board!.Queued, lobby);

        var saved = Sync(directory, 0, first);
        Check(saved.Revisions.Single().Id == first.Id && !saved.More, "append from a queued player");
        var retry = Sync(directory, 0, first);
        Check(retry.Cursor == saved.Cursor && retry.Revisions.Single().Id == first.Id, "lost acknowledgement retry");
        Check(Sync(directory, saved.Cursor).Revisions.Length == 0, "nothing new since last sync");
        Check(Story(directory, 0) == default && Story(directory, 0, 1) == new StoryProgress(0, 1) &&
            Story(directory, 3) == new StoryProgress(3, 1), "play puzzles first and keep wins when starting the story");
        Login(other, false);
        Check(account.Key(other) != account.Key(directory), "different sessions on two devices");
        Check(Story(other, 0, 1 << 29) == new StoryProgress(3, 1 << 29 | 1) &&
            Story(other, 7).Cleared == 7 && Story(directory, 4).Cleared == 7 &&
            Story(directory, 10).StoryComplete && Story(other, 7).StoryComplete, "two devices keep their furthest story progress");
        Check(Story(other, 10, 1 << 19).SolvedCount == 3 && Story(directory, 8).Puzzles == (1 << 29 | 1 << 19 | 1),
            "puzzles from both devices survive an older save");
        Check(Story(directory, 10, 1 << 20).SolvedCount == 4 &&
            Story(other, 10).Puzzles == (1 << 29 | 1 << 20 | 1 << 19 | 1), "both sets of puzzle wins sync across devices");
        var restored = Sync(other, 0, edited);
        Check(restored.Revisions.Select(r => r.Id).SequenceEqual([first.Id, edited.Id]) &&
            restored.Revisions[0].Deck.TowerSkill == "draw" && restored.Revisions[0].Deck.Cards.SequenceEqual(deck.Cards),
            "both saves can be retrieved on a new device");
        var update = Sync(directory, saved.Cursor);
        Check(update.Cursor == restored.Cursor && update.Revisions.Single().Deck.TowerSkill == "recall",
            "incremental pull includes the edit made elsewhere");
        var draft = new DeckDraft(deck);
        draft.ChangeHero(1, null);
        var unfinished = new DeckRevision(Guid.NewGuid().ToString("N"), now + 2, draft.Snapshot(deck.Name));
        Sync(directory, update.Cursor, unfinished);
        var downloaded = Sync(other, update.Cursor).Revisions.Single();
        Check(downloaded.SameContents(unfinished) && !downloaded.Deck.Playable &&
            new DeckDraft(downloaded.Deck).Heroes.SequenceEqual(draft.Heroes),
            "sync an unfinished roster between devices without making it playable");
        lobby.Client.Refresh();
        PumpUntil(() => !lobby.Client.Pending, lobby);
        Check(logins == 1 && lobby.Client.Board?.Queued == true, "sync preserves the queue and login");
        GD.Print("STORY_SYNC_OK");
        GD.Print("DECK_SYNC_OK");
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
