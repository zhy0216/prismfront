using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal static partial class SessionTests
{
    // Exercise the actual wire snapshots and deadlines without real-time sleeps.
    private sealed class TimedMatch
    {
        public readonly MatchAuthority Authority;
        public GameMatch Game => Authority.Game;
        public readonly JsonObject[] Views = [new(), new()];
        public long Now;
        public BattleClock Clock { get; private set; }

        public TimedMatch(GameMatch game, string mode = "server")
        {
            Authority = new(game, mode, milliseconds: () => Now);
            Authority.Output += (seat, packet) =>
            {
                if (packet["view"] is not JsonObject view) return;
                Views[seat] = view;
                Clock = view["battleClock"]!.Deserialize<BattleClock>(JsonSerializerOptions.Web);
                Check(Clock.SecondsLeft() == (int)view["actionSecondsLeft"]!, "snapshot uses the earliest deadline");
            };
            Authority.Begin();
        }

        public void Send(int seat, JsonObject intent) =>
            Authority.Receive(seat, new() { ["seq"] = (int)Views[seat]["seq"]!, ["intent"] = intent });

        public void Refresh(int seat = 0) => Authority.Receive(seat, new() { ["seq"] = -1 });
        public void Advance(int ms) => Authority.Tick(Now += ms);
        public void Expire() => Advance(Clock.DelayMs + Clock.RemainingMs());
        public void Pass(int seat) => Send(seat, new() { ["t"] = "pass" });
    }

    private static void BattleClocks()
    {
        var match = new TimedMatch(new GameMatch(firstPlayer: 1, draft: true), "host");
        var game = match.Game;
        var opening = new TimeBank(150_000);
        for (int pick = 0; pick < 6; pick++)
        {
            Check(match.Clock == new BattleClock(opening, opening, -1, 30_000, 0, 0), "separate draft clock");
            match.Expire();
        }
        match.Advance(20_000);
        match.Send(0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        Check(game.Phase == "draft_setup" && match.Clock.ActionMs == 10_000 &&
            (int)match.Views[1]["seq"]! == 6, "private confirmation preserves the shared deadline");
        match.Expire();
        Check(game.Phase == "deploy" && match.Clock.ActionMs == 30_000, "fresh deployment deadline");
        match.Expire();
        Check(match.Clock is { Actor: 1, ActionMs: 60_000, GraceMs: 5000, DelayMs: > 0 } &&
            match.Clock.Seat0 == opening && match.Clock.Seat1 == opening &&
            JsonNode.DeepEquals(match.Views[0]["battleClock"], match.Views[1]["battleClock"]),
            "draft, setup and deployment do not incur penalties, charges or a round-one bonus");
        int reveal = match.Clock.DelayMs;
        match.Advance(reveal - 1);
        match.Authority.Lost(1);
        match.Advance(3000);
        match.Authority.Resumed(1);
        match.Authority.Begin();
        Check(match.Clock.DelayMs == 1, "animation resumes without charging either player");
        match.Advance(1 + 2750);
        match.Authority.Begin();
        Check(match.Clock is { ActionMs: 57_250, GraceMs: 2250 }, "rebroadcast does not reset an active deadline");
        match.Advance(2250);
        match.Refresh();
        Check(match.Clock is { ActionMs: 55_000, GraceMs: 0, DelayMs: 0 } && match.Clock.Seat1 == opening,
            "animation is excluded, grace is part of the action limit");
        match.Advance(1);
        match.Pass(0);
        match.Send(1, new() { ["t"] = "respond", ["chosen"] = 7 });
        match.Refresh(1);
        Check(match.Clock is { ActionMs: 54_999, Seat1.Millis: 149_999 } && match.Clock.Seat0 == opening,
            "rejected and stale moves cannot reset the clock or charge the other seat");
        match.Authority.Lost(0);
        match.Advance(70_000);
        match.Authority.Resumed(0);
        match.Authority.Begin();
        Check(match.Clock is { ActionMs: 54_999, GraceMs: 0, Seat1.Millis: 149_999 },
            "reconnect restores the exact remaining time without refreshing grace");
        match.Advance(24_999);
        match.Refresh(1);
        Check(match.Clock is { Actor: 1, ActionMs: 30_000, Seat1.Millis: 125_000, Seat1.Shortened: false },
            "the former 30-second cutoff is now the midpoint of a normal action");
        match.Now += 30_000;
        match.Send(1, new() { ["t"] = "concede" });
        Check(game.Winner == null && game.ConsecutivePasses == 1 && match.Clock.Actor == 0 &&
            match.Clock.Seat1 == new TimeBank(95_000, true) && match.Clock.Seat0 == opening,
            "a late packet triggers exactly one automatic pass even before the next tick");
        match.Expire();
        Check(game.Round == 2 && match.Clock is { Actor: -1, ActionMs: 30_000 } &&
            match.Clock.Seat0 == new TimeBank(125_000, true) && match.Clock.Seat0 == match.Clock.Seat1,
            "each player gets one cumulative round bonus and an independent timeout penalty");
        match.Expire();
        Check(match.Clock is { Actor: 1, ActionMs: 10_000, GraceMs: 5000 }, "deployment does not clear the penalty");
        match.Expire();
        Check(match.Clock is { Actor: 0, ActionMs: 10_000 } && match.Clock.Seat1 == new TimeBank(120_000, true),
            "repeated timeout costs five seconds and keeps the shortened window");
        match.Pass(0);
        Check(game.Round == 3 && match.Clock.Seat0 == new TimeBank(155_000) &&
            match.Clock.Seat1 == new TimeBank(150_000, true), "manual pass restores only its own clock");
        if (game.Phase == "deploy") match.Expire();
        Check(match.Clock is { Actor: 1, ActionMs: 10_000 }, "short window survives a round transition");
        match.Pass(1);
        Check(match.Clock is { Actor: 0, ActionMs: 60_000, Seat1.Shortened: false }, "normal limit restored");

        PendingClock(false);
        PendingClock(true);
        QueuedQuickcast();
        ClockForfeit(false);
        ClockForfeit(true);
        CustomClocks();
    }

    private static void CustomClocks()
    {
        var rules = new MatchSettings(120, 47, 8, 22, 16);
        var match = new TimedMatch(new GameMatch(settings: rules));
        Check(match.Clock is { ActionMs: 16_000, Actor: -1, Seat0.Millis: 47_000, Seat1.Millis: 47_000 },
            "custom preparation and initial banks");
        match.Expire();
        Check(match.Clock is { ActionMs: 22_000, GraceMs: 5000, Actor: 0 }, "custom action limit");
        match.Expire();
        Check(match.Clock.Seat0 == new TimeBank(30_000, true), "custom action timeout charges the bank");
        match.Pass(1);
        Check(match.Game.Round == 2 && match.Clock.Seat0.Millis == 38_000 && match.Clock.Seat1.Millis == 55_000,
            "custom round increment applies to both banks");
        match.Expire();
        Check(match.Clock is { ActionMs: 10_000, Actor: 0 }, "shortened window respects custom play");
        var shortGame = new TimedMatch(new GameMatch(settings: rules with { InitialBankSeconds = 10 }));
        shortGame.Expire();
        shortGame.Expire();
        Check(shortGame.Game.Winner is 1 && (string?)shortGame.Views[1]["endReason"] == "clock_timeout",
            "a small bank can expire before the custom action limit");

        // Use open lanes so the same wave would deal more than one damage on either side.
        var game = new GameMatch(settings: rules with { BaseHp = 1 });
        for (int side = 0; side < 2; side++)
        {
            var picks = MatchBot.Fallback(game.View(side), game.Legal(side));
            picks["picks"]![0]!["slot"] = side * 5;
            picks["picks"]![1]!["slot"] = side * 5 + 1;
            Check(game.Submit(side, picks).Ok, "custom deployment");
        }
        var prediction = GameMatch.Predict(game.View(0));
        Check(prediction!.BaseDamage.SequenceEqual([1, 1]), "forecast caps damage at the custom base health");
        game.Submit(0, new() { ["t"] = "pass" });
        game.Submit(1, new() { ["t"] = "pass" });
        Check(game.Winner is "draw", "custom health decides when the match ends");
    }

    private static void QueuedQuickcast()
    {
        var match = new TimedMatch(new GameMatch(towerSkill: "initiative"));
        match.Expire();
        match.Expire();
        match.Pass(1);
        if (match.Game.Phase == "deploy") match.Expire();
        Check(match.Clock is { Actor: 0, ActionMs: 10_000 }, "setup for a shortened quickcast");
        match.Advance(match.Clock.DelayMs + 6000);
        match.Send(0, new() { ["t"] = "tower_skill", ["skill"] = "initiative" });
        int animation = match.Clock.DelayMs;
        Check(match.Clock is { Actor: 0, ActionMs: 60_000, GraceMs: 5000 } &&
            match.Clock.Seat0 == new TimeBank(124_000), "a manual action restores the full limit immediately");
        match.Send(0, new() { ["t"] = "tower_skill", ["skill"] = "initiative" });
        Check(animation > 0 && match.Clock.DelayMs == animation && match.Game.Players[0].QuickReady,
            "rejecting a second tower skill adds no animation or delay");
        var minion = match.Game.Create(0, "PF1_G02", "hand");
        match.Send(0, new() { ["t"] = "play_card", ["card"] = minion.Id, ["slot"] = 5 });
        Check(minion.Slot == 5 && match.Clock.DelayMs > animation && match.Clock.GraceMs == 5000 &&
            match.Clock.Actor == 0 && !match.Game.Players[0].QuickReady,
            "accepting a quick cast queues both animations ahead of the next clock");
    }

    private static void PendingClock(bool automatic)
    {
        var game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_STAR", "PF1_HERO_BULL"));
        var match = new TimedMatch(game);
        match.Expire();
        var spell = game.Create(0, "PF1_R54", "hand");
        match.Advance(match.Clock.DelayMs + 4000);
        match.Send(0, new() { ["t"] = "play_card", ["card"] = spell.Id, ["slot"] = -1 });
        Check(game.PendingInput != null && match.Clock is { Actor: 0, ActionMs: 56_000, GraceMs: 1000, DelayMs: > 0 },
            "casting a spell keeps the original decision clock");
        if (automatic)
        {
            int before = game.Seq;
            match.Expire();
            Check(game.Seq == before + 2 && game.PendingInput == null && match.Clock.Actor == 1 &&
                match.Clock.Seat0 == new TimeBank(95_000, true), "both remaining targets default at one deadline");
            return;
        }
        match.Advance(match.Clock.DelayMs + 8000);
        match.Send(0, new() { ["t"] = "respond", ["chosen"] = 63 });
        Check(match.Clock is { Actor: 0, ActionMs: 48_000, GraceMs: 0, Seat0.Millis: 143_000 },
            "the first choice consumes the last free second and seven bank seconds");
        match.Advance(match.Clock.DelayMs + 47_999);
        match.Send(0, new() { ["t"] = "respond", ["chosen"] = 66 });
        Check(game.PendingInput == null && match.Clock is { Actor: 1, ActionMs: 60_000, GraceMs: 5000 } &&
            match.Clock.Seat0 == new TimeBank(95_001), "last millisecond is playable");
    }

    private static void ClockForfeit(bool tie)
    {
        var match = new TimedMatch(new GameMatch(towerSkill: "initiative"));
        var game = match.Game;
        var intents = new JsonArray();
        string? reason = null;
        match.Authority.Accepted += (action, why) => { intents.Add(action); reason = why; };
        // Five decisions across three rounds leave 18s or exactly 55s in the bank.
        int charge = tie ? 31_000 : 38_400;
        for (int round = 1; round <= 3; round++)
        {
            if (game.Phase == "deploy") match.Expire();
            match.Advance(match.Clock.DelayMs + 5000 + charge);
            match.Send(0, new() { ["t"] = "tower_skill", ["skill"] = "initiative" });
            Check(match.Clock is { Actor: 0, ActionMs: 60_000, GraceMs: 5000, DelayMs: > 0 },
                "a completed quickcast grants a new window to the same seat");
            if (round == 3) break;
            match.Advance(match.Clock.DelayMs + 5000 + charge);
            match.Pass(0);
            match.Pass(1);
        }
        Check(match.Clock.Seat0.Millis == (tie ? 55_000 : 18_000) && match.Clock.Seat1.Millis == 210_000,
            "only the active player pays time, bonuses accumulate without a cap");
        match.Advance(match.Clock.DelayMs + match.Clock.RemainingMs() - 1);
        match.Refresh();
        Check(game.Winner == null && match.Clock.Seat0.Millis == 1 && match.Clock.SecondsLeft() == 1,
            "round the display up without rounding the deadline");
        if (tie) match.Advance(1);
        else { match.Now++; match.Pass(0); }
        match.Authority.Tick(long.MaxValue);
        Check(game.Winner is 1 && reason == "clock_timeout" && match.Clock.Seat0.Millis == 0 &&
            match.Views.All(view => (string?)view["endReason"] == reason) && intents.Count == game.Seq,
            "the bank takes precedence over a pass or a simultaneous action timeout");
        var record = new JsonObject
        {
            ["seed"] = 7001, ["preset"] = "concentrated", ["towerSkill"] = "initiative",
            ["bundleId"] = GameMatch.BundleId, ["rulesVersion"] = GameMatch.RulesVersion,
            ["intents"] = intents, ["seq"] = game.Seq, ["round"] = game.Round, ["winner"] = 1, ["reason"] = reason
        };
        var replay = Recording.FromMatch(record, 0);
        Check((string?)replay.Frames[^1].View["endReason"] == "clock_timeout",
            "a time forfeit can be replayed without replaying wall time");
    }
}
