using Microsoft.Data.Sqlite;
using Prismfront.Bot;
using System.Text.Json.Nodes;

namespace Prismfront;

internal sealed partial class RankedLobby
{
    internal int BotWaitSeconds { get; } = WaitSeconds(configuration?["PRISMFRONT_BOT_WAIT_SECONDS"]);
    private readonly Dictionary<MatchAuthority, BotSeat> _bots = [];
    private readonly SemaphoreSlim _workers = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 2));
    private long _retryBotAt;

    private static int WaitSeconds(string? setting) => setting == null ? 60 :
        int.TryParse(setting, out int value) && value is >= 0 and <= 3600 ? value :
        throw new InvalidOperationException("PRISMFRONT_BOT_WAIT_SECONDS must be between 0 and 3600.");

    // Run under the queue lock. A human, cancellation or disconnect that already
    // removed the entry always wins. Bots never enter either public queue.
    private void TickBots(long now)
    {
        if (BotWaitSeconds == 0) return;
        foreach (var (match, seat) in _bots.ToArray()) seat.Tick(match, now);
        if (now < _retryBotAt) return;
        foreach (var entry in _waiting.ToArray())
        {
            if (now - entry.QueuedAt <= BotWaitSeconds * 1000L) continue;
            // Reuse the lowest free identity. A concurrent match needs its own
            // rating row until Settle has committed, including during reconnects.
            int index = 1;
            while (_bots.Values.Any(bot => bot.Index == index)) index++;
            string name = $"{RankedProtocol.BotPrefix}棱镜{index}";
            try
            {
                ladder.EnsureBot(name);
                var deck = entry.Draft ? null : Lineups.Pick(Random.Shared);
                var opponent = new Entry(new Player(name), deck?.Cards, deck?.TowerSkill ?? GameMatch.DefaultTowerSkill);
                Start(entry, opponent, bot: new BotSeat(index, _workers, log));
            }
            catch (SqliteException error)
            {
                // Keep the entry eligible for a human. The hosted match clock
                // must survive a failed attempt to open a new bot's rating row.
                _retryBotAt = now + 5000;
                log.LogError(error, "Failed to load ranked bot standings");
                return;
            }
            _waiting.Remove(entry);
            log.LogInformation("Ranked bot {Index} joined {Format}", index, entry.Draft ? "draft" : "constructed");
        }
    }

    private sealed class BotSeat(int index, SemaphoreSlim workers, ILogger log)
    {
        public int Index => index;
        private sealed record Turn(int Sequence, long Due, JsonObject Fallback,
            CancellationTokenSource Stop, Task<JsonObject?> Decision);
        private Turn? _turn;

        public void Observe(JsonObject packet, long now)
        {
            // A pause, final snapshot or newer projection invalidates old work.
            // A private human confirmation does not emit a bot snapshot.
            Cancel();
            if ((bool?)packet["paused"] == true || packet["view"] is not JsonObject view ||
                packet["legal"] is not JsonObject legal) return;
            bool responding = (int?)view["pendingInput"]?["player"] == 1;
            if (!responding && (bool?)legal["pass"]?["legal"] != true &&
                legal["draft"] is not JsonArray { Count: > 0 } && legal["draftSetup"] == null &&
                legal["deploy"]?["heroes"] is not JsonArray { Count: > 0 }) return;

            int animation = (int)view["battleClock"]!["delayMs"]!;
            long due = now + animation + (responding ? 200 : 850);
            var stop = new CancellationTokenSource();
            _turn = new((int)view["seq"]!, due, MatchBot.Fallback(view, legal), stop,
                Think(view, legal, stop.Token));
        }

        // Never run search or wait for a worker while holding the lobby lock.
        private async Task<JsonObject?> Think(JsonObject view, JsonObject legal, CancellationToken token)
        {
            try
            {
                await workers.WaitAsync(token);
                try
                {
                    return await Task.Run(() => new RankedBot(Random.Shared.Next()).Choose(view, legal, token), token);
                }
                finally { workers.Release(); }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error) { log.LogError(error, "Ranked bot decision failed"); }
            return null;
        }

        private void Cancel()
        {
            if (_turn == null) return;
            _turn.Stop.Cancel();
            _turn.Stop.Dispose();
            _turn = null;
        }

        public void Tick(MatchAuthority match, long now)
        {
            if (_turn is not { } turn || now < turn.Due) return;
            if (!turn.Decision.IsCompleted && now < turn.Due + 2000) return;
            var move = turn.Decision.IsCompletedSuccessfully ? turn.Decision.Result : null;
            Cancel();
            // Use the seat's last delivered seq, not Game.Seq: the human may
            // already have confirmed a simultaneous, still hidden choice.
            void Send(JsonObject intent) =>
                match.Receive(1, new() { ["seq"] = turn.Sequence, ["intent"] = intent });
            int before = match.Game.Seq;
            if (move != null) Send(move);
            if (match.Game.Seq == before && _turn == null)
            {
                log.LogWarning("Using fallback for ranked bot {Index} at seq {Seq}", Index, turn.Sequence);
                Send(turn.Fallback);
            }
        }
    }
}
