using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal static partial class SessionTests
{
    private static void CustomBoards()
    {
        for (int count = 5; count <= 11; count++)
        {
            var game = new GameMatch(firstPlayer: 0, settings: MatchSettings.Standard with { Slots = count });
            for (int seat = 0; seat < 2; seat++)
            {
                var legal = game.Legal(seat);
                Check(legal["deploy"]!["slots"]!.AsArray().Select(s => (int)s!).SequenceEqual(Enumerable.Range(0, count)),
                    $"all {count} lanes are available to either seat");
                var deploy = MatchBot.Fallback(game.View(seat), legal);
                var picks = deploy["picks"]!;
                picks[0]!["slot"] = count;
                Check(game.Submit(seat, deploy).Reason == "invalid_slot", "reject deployment beyond the last lane");
                picks[0]!["slot"] = seat == 0 ? 0 : count - 1;
                picks[1]!["slot"] = seat == 0 ? 1 : count - 2;
                Check(game.Submit(seat, deploy).Ok, "deploy at the board edges");
            }
            var view = game.View(0);
            int hero = game.Slots[0][0]!.Value;
            Check(new GameMatch(view).Rules.Board.Slots == count &&
                GameMatch.Predict(view)!.Attacks.Any(a => a.Seat == 1 && a.Slot == count - 1 && a.Open),
                $"forecast includes the last of {count} lanes");
            var shift = new JsonObject { ["t"] = "shift", ["unit"] = hero, ["slot"] = count };
            Check(game.Submit(0, shift).Reason == "invalid_slot", "reject movement off the board");
            shift["slot"] = count - 1;
            Check(GameMatch.Predict(view, hero, count - 1)?.Landing == count - 1 &&
                game.Submit(0, shift).Ok && game.Slots[0][^1] == hero && game.Slots[0][0] == null,
                $"predicted and actual movement to lane {count} agree");
        }
    }

    private static void CustomRooms(string address, string directory, string[] deckA, string[] deckB)
    {
        using var host = new Peer();
        using var a = new Peer();
        using var b = new Peer();
        using var observer = new Peer();
        Peer[] all = [host, a, b, observer];
        void Wait(Func<bool> condition) => PumpUntil(condition, all);
        var owner = new RankedProfile(address, "房主");
        host.Session.ConnectRanked(owner, directory);
        a.Session.ConnectRanked(new(address, "客人甲"), directory);
        b.Session.ConnectRanked(new(address, "客人乙"), directory);
        observer.Session.ConnectRanked(new(address, "观星者"), directory);
        Wait(() => all.All(p => p.Client.Board is { RoomsEnabled: true, VariableSlots: true }));
        foreach (var peer in all) peer.Client.ListRooms();
        Wait(() => all.All(p => p.Client.Rooms is { Length: 0 }));

        var settings = new MatchSettings(71, 92, 7, 24, 19, 11);
        foreach (var invalid in new[] { settings with { BaseHp = 0 }, settings with { InitialBankSeconds = int.MaxValue },
            settings with { RoundBonusSeconds = -1 }, settings with { ActionSeconds = 1 }, settings with { PreparationSeconds = 0 },
            settings with { Slots = 4 }, settings with { Slots = 12 } })
        {
            host.Client.CreateRoom(false, invalid);
            Wait(() => !host.Client.Pending);
            Check(host.Client.Room == null && host.Status.Contains("设置"), "invalid room settings rejected");
        }
        host.Status = "";
        var incomplete = RankedProtocol.Node(settings).AsObject();
        incomplete.Remove("roundBonusSeconds");
        host.Client.Send(new() { ["cmd"] = "createRoom", ["draft"] = false, ["settings"] = incomplete });
        Wait(() => host.Status != "");
        Check(host.Client.Room == null && host.Status.Contains("设置"), "missing setting must not default to zero");
        host.Client.QueueDraft();
        Wait(() => host.Client.Board!.Queued);
        host.Client.CreateRoom(false, settings);
        Wait(() => !host.Client.Pending);
        Check(host.Client.Room == null && host.Client.Board!.Queued, "a queued player cannot create a room");
        host.Client.Cancel();
        Wait(() => !host.Client.Pending);

        host.Client.CreateRoom(false, settings);
        Wait(() => host.Client.Room != null && all.Skip(1).All(p => p.Client.Rooms?.Length == 1));
        var listing = observer.Client.Rooms!.Single();
        Check(listing == host.Client.Room!.Listing && listing is { Full: false, Draft: false, Host: "房主" } &&
            listing.Settings == settings, "live room list includes the host and rules");
        host.Client.Queue(deckA);
        Wait(() => !host.Client.Pending);
        Check(host.Client.Room != null && !host.Client.Board!.Queued, "a host cannot also queue for ranked play");

        // Both guests saw the same empty seat. Only one of these requests can take it.
        a.Client.JoinRoom(listing.Id);
        b.Client.JoinRoom(listing.Id);
        Wait(() => !a.Client.Pending && !b.Client.Pending && host.Client.Room!.Guest != null &&
            observer.Client.Rooms!.Single().Full);
        var (guest, spare) = a.Client.Room != null ? (a, b) : (b, a);
        Check(guest.Client.Room == host.Client.Room && spare.Client.Room == null && spare.Status.Contains("已满") &&
            all.All(p => p.Count == 0 && !p.Session.CanSubmit), "no match until both occupants are ready");
        var firstPair = host.Client.Room!.Pair;
        host.Client.SetReady(true, deckA);
        Wait(() => guest.Client.Room!.HostReady && !host.Client.Pending);
        guest.Client.SetReady(true, ["bad"]);
        Wait(() => !guest.Client.Pending);
        Check(guest.Status.Contains("牌组") && !guest.Client.Room!.GuestReady && host.Count == 0,
            "an invalid ready cannot start the game");
        guest.Client.SetReady(true, deckB[1..]);
        Wait(() => !guest.Client.Pending);
        Check(guest.Status.Contains("牌组") && !guest.Client.Room!.GuestReady && host.Count == 0,
            "a saved draft cannot ready up in a constructed room");
        guest.Client.LeaveRoom();
        Wait(() => host.Client.Room is { Guest: null, HostReady: false } && guest.Client.Rooms != null &&
            !observer.Client.Rooms!.Single().Full);
        spare.Client.JoinRoom(listing.Id);
        Wait(() => spare.Client.Room != null && host.Client.Room!.Guest != null);
        host.Status = "";
        host.Client.Send(new()
        {
            ["cmd"] = "readyRoom", ["id"] = listing.Id, ["pair"] = firstPair, ["deck"] = RankedProtocol.Node(deckA)
        });
        Wait(() => host.Status != "");
        Check(host.Status.Contains("变化") && !host.Client.Room!.HostReady, "a stale ready cannot follow a replacement guest");

        // Unready and pick an entirely different deck and tower skill after joining.
        spare.Client.SetReady(true, deckA, "draw");
        Wait(() => host.Client.Room!.GuestReady && !spare.Client.Pending);
        spare.Client.SetReady(false);
        Wait(() => !host.Client.Room!.GuestReady && !spare.Client.Pending);
        host.Client.SetReady(true, deckA, "recall");
        Wait(() => spare.Client.Room!.HostReady && !host.Client.Pending);
        host.Client.SetReady(true, deckB, "draw");
        Wait(() => !host.Client.Pending);
        Check(!host.Client.Playing && host.Client.Room!.HostReady, "duplicate ready stays locked");
        spare.Client.SetReady(true, deckB, "purify");
        Wait(() => host.Session.CanSubmit && spare.Session.CanSubmit && observer.Client.Rooms!.Length == 0);
        foreach (var (peer, deck, skill) in new[] { (host, deckA, "recall"), (spare, deckB, "purify") })
        {
            var view = peer.View;
            var clock = view["battleClock"]!.Deserialize<BattleClock>(JsonSerializerOptions.Web);
            Check(peer.Count == 1 && peer.Client.CustomMatch && peer.Client.Room == null && view["ranked"] == null &&
                (int)view["room"]!["id"]! == listing.Id && (string?)view["room"]!["me"] == peer.Client.Profile.Name &&
                (string?)view["players"]![peer.Seat]!["towerSkill"] == skill &&
                view["deckLists"]![peer.Seat]!["heroes"]!.AsArray().Select(id => (string)id!).SequenceEqual(GameMatch.DeckHeroes(deck)),
                "room starts once, with both locked choices and no ranked result");
            var rules = view["rules"]!;
            Check((int)rules["board"]!["slots"]! == settings.Slots &&
                view["slots"]!.AsArray().All(row => row!.AsArray().Count == settings.Slots) &&
                (int)rules["baseHp"]! == settings.BaseHp && (int)rules["actionSeconds"]! == settings.ActionSeconds &&
                (int)rules["preparationSeconds"]! == settings.PreparationSeconds &&
                (int)rules["initialBankSeconds"]! == settings.InitialBankSeconds && (int)rules["roundBonusSeconds"]! == settings.RoundBonusSeconds &&
                clock is { Actor: -1, ActionMs: > 0 and <= 19_000, Seat0.Millis: 92_000, Seat1.Millis: 92_000 } &&
                view["players"]!.AsArray().All(p => (int)view["entities"]![p!["baseId"]!.ToString()]!["tags"]!["health"]! == 71),
                "both players get the configured board, bases, preparation deadline and banks");
        }

        // Run a second room to a normal combat result while the first is still deploying.
        guest.Client.CreateRoom(false, new(1, 10, 0, 10, 10, 5));
        Wait(() => guest.Client.Room != null && observer.Client.Rooms?.Length == 1);
        observer.Client.JoinRoom(guest.Client.Room!.Listing.Id);
        Wait(() => guest.Client.Room!.Guest != null && observer.Client.Room != null);
        var preset = GameMatch.Presets.GetProperty("concentrated").Deserialize<string[]>()!;
        guest.Client.SetReady(true, preset);
        observer.Client.SetReady(true, preset);
        Wait(() => guest.Session.CanSubmit && observer.Session.CanSubmit);
        foreach (var peer in new[] { guest, observer })
        {
            Check(peer.Count == 1 && (int)peer.View["rules"]!["baseHp"]! == 1 &&
                peer.View["slots"]!.AsArray().All(row => row!.AsArray().Count == 5), "simultaneous ready starts one five-lane match");
            var picks = MatchBot.Fallback(peer.View, peer.Legal);
            picks["picks"]![0]!["slot"] = peer.Seat * 3;
            picks["picks"]![1]!["slot"] = peer.Seat * 3 + 1;
            peer.Session.Submit(picks);
        }
        Wait(() => (string?)guest.View["phase"] == "actions" && (string?)observer.View["phase"] == "actions");
        var (first, second) = guest.MyTurn ? (guest, observer) : (observer, guest);
        first.Session.Submit(new() { ["t"] = "pass" });
        Wait(() => second.MyTurn);
        second.Session.Submit(new() { ["t"] = "pass" });
        Wait(() => guest.Client.Rooms != null && observer.Client.Rooms != null);
        Check((string?)guest.View["winner"] == "draw" && (string?)observer.View["endReason"] == "base_destroyed" &&
            guest.Client.Board!.Me.Draws == 0 && observer.Client.Board!.Me.Draws == 0 &&
            host.Count == 1 && spare.Count == 1, "custom health decides combat without touching another room or the ladder");

        host.Session.Close();
        Wait(() => !spare.Session.CanSubmit);
        host.Session.ConnectRanked(owner, directory);
        Wait(() => host.Session.CanSubmit && spare.Session.CanSubmit);
        Check(host.Client.CustomMatch && (int)host.View["room"]!["id"]! == listing.Id &&
            (int)host.View["rules"]!["baseHp"]! == 71 && host.Legal["deploy"]!["slots"]!.AsArray().Count == 11,
            "reconnect restores custom settings and seat");
        host.Session.Submit(new() { ["t"] = "concede" });
        Wait(() => host.Client.Rooms != null && spare.Client.Rooms != null);
        Check(host.Client.Board!.Me == new Standing(owner.Name) && spare.Client.Board!.Me == new Standing(spare.Client.Profile.Name) &&
            (string?)spare.View["endReason"] == "concede", "custom games do not affect the ladder");

        host.Client.CreateRoom(true, settings with { Slots = 6 });
        Wait(() => host.Client.Room != null && observer.Client.Rooms?.Length == 1);
        var draft = observer.Client.Rooms!.Single();
        guest.Client.JoinRoom(listing.Id);
        Wait(() => !guest.Client.Pending);
        Check(guest.Client.Room == null && draft.Id != listing.Id, "stale join must not enter the next room");
        guest.Client.JoinRoom(draft.Id);
        Wait(() => host.Client.Room!.Guest != null && guest.Client.Room != null);
        guest.Client.SetReady(true);
        Wait(() => host.Client.Room!.GuestReady);
        host.Client.SetReady(true);
        Wait(() => host.Session.CanSubmit && guest.Session.CanSubmit);
        Check((string?)host.View["phase"] == "draft" && (int)guest.View["rules"]!["preparationSeconds"]! == 19 &&
            (int)guest.View["rules"]!["board"]!["slots"]! == 6,
            "both must ready for a custom draft without submitting constructed decks");
        guest.Session.Submit(new() { ["t"] = "concede" });
        Wait(() => host.Client.Rooms != null && guest.Client.Rooms != null);

        host.Client.CreateRoom(false, settings);
        Wait(() => host.Client.Room != null);
        guest.Client.JoinRoom(host.Client.Room!.Listing.Id);
        Wait(() => host.Client.Room!.Guest != null && guest.Client.Room != null);
        host.Client.SetReady(true, deckA);
        Wait(() => guest.Client.Room!.HostReady && !host.Client.Pending);
        guest.Session.Close();
        Wait(() => host.Client.Room is { Guest: null, HostReady: false });
        spare.Client.JoinRoom(host.Client.Room!.Listing.Id);
        Wait(() => spare.Client.Room != null && host.Client.Room!.Guest != null);
        host.Session.Close();
        Wait(() => spare.Client.Rooms is { Length: 0 } && observer.Client.Rooms is { Length: 0 });
        Check(spare.Status.Contains("解散") && !spare.Client.Playing, "a disconnected host removes the room for everyone");
        GD.Print("CUSTOM_ROOM_TESTS_OK");
    }
}
