using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>One rules instance with authoritative clocks and per-seat sequence numbers.
/// The caller binds seats to connections and routes only the supplied projections.</summary>
internal sealed class MatchAuthority(GameMatch game, string mode, Bot.RankedBot? bot = null, Func<long>? milliseconds = null)
{
    // Earlier clients cannot show the time bank or warn about a time forfeit.
    // Recorded actions still use the same GameMatch.RulesVersion.
    public const int ProtocolVersion = 27;
    public event Action<int, JsonObject>? Output;
    // Record each validated action before the final snapshots, so a ranked result
    // can be committed and included in both terminal projections.
    public event Action<JsonObject, string?>? Accepted;
    public event Action? Finished;
    public GameMatch Game => game;
    public int BotDelayMs { get; set; } = 850;
    // A null reply leaves Tick to run the local strategy after the usual delay.
    internal Func<JsonObject, JsonObject, Task<JsonObject?>>? BotWorker { get; set; }
    private bool Timed => mode is "server" or "host";
    private readonly int[] _lastSeq = [-1, -1];
    private readonly Dictionary<int, long> _missing = [];
    private BattleClock _clock = BattleClock.Start(game);
    private long _clockAt, _botDue;
    private CancellationTokenSource? _thinking;
    private Task<JsonObject?>? _decision;
    private string? _endReason;
    private int _localSeat;
    private bool _active;
    private long Now => milliseconds?.Invoke() ?? Environment.TickCount64;
    private BattleClock ClockAt(long now) => _active ? _clock.Elapse(now - _clockAt) : _clock;

    public void Begin()
    {
        if (_missing.Count != 0 || game.Winner != null) return;
        if (!_active) _clockAt = Now;
        _active = true;
        Broadcast([]);
    }

    public void Lost(int seat)
    {
        if (game.Winner != null || _missing.ContainsKey(seat)) return;
        long now = Now;
        if (_active && Timed)
        {
            Expire(now);
            if (game.Winner != null) return;
            _clock = ClockAt(now);
        }
        _active = false;
        int seconds = game.Rules.ReconnectSeconds;
        _missing[seat] = now + seconds * 1000;
        Notify(1 - seat, $"对手掉线，等待重连（{seconds} 秒）");
    }

    public void Resumed(int seat)
    {
        if (_missing.Count != 0) Tick(Now);
        _missing.Remove(seat);
        if (_missing.Count == 0 || game.Winner != null) return;
        SendSnapshot(seat, []);
        Notify(seat, "对手掉线，等待重连…");
    }

    public void Receive(int seat, JsonObject message)
    {
        long now = Now;
        if (!_active) Notify(seat, "对局尚未开始、已暂停或已结束");
        // A message arriving between the deadline and the next periodic tick
        // cannot save an expired clock or act on behalf of the next turn.
        else if (Timed && Expire(now)) return;
        else if (!IsInt(message["seq"], _lastSeq[seat]))
        {
            Notify(seat, "局面已变化，请重新选择");
            SendSnapshot(seat, []);
        }
        else if (message["intent"] is JsonObject intent) Apply(seat, intent, now);
        else Notify(seat, "无效操作");
    }

    private void Notify(int seat, string text) =>
        Output?.Invoke(seat, new() { ["status"] = text, ["paused"] = !_active });

    private static bool IsInt(JsonNode? node, int? expected = null) =>
        node is JsonValue v && v.TryGetValue<int>(out int n) && (expected == null || n == expected);

    // Validate the shape here. GameMatch matches the complete choice against
    // the current board before charging mana or committing it to a replay.
    private static bool SkillChoice(JsonNode choice) => choice switch
    {
        JsonObject { Count: 1 } pick => IsInt(pick["slot"]),
        JsonObject { Count: 2 } pick => IsInt(pick["target"]) &&
            (IsInt(pick["second"]) || IsInt(pick["direction"], -1) || IsInt(pick["direction"], 1)),
        JsonValue value => IsInt(value) || value.GetValueKind() == JsonValueKind.String,
        _ => false
    };

    // Bind identity to the connection. Reject malformed picks as a whole.
    private static JsonObject? Bind(int seat, JsonObject intent)
    {
        if (intent["t"] is not JsonValue type || !type.TryGetValue<string>(out var kind)) return null;
        JsonObject action = new() { ["t"] = kind, ["player"] = seat };
        switch (kind)
        {
            case "pass" or "concede": break;
            case "draft" when intent["hero"] is JsonValue pickId && pickId.TryGetValue<string>(out var hero):
                action["hero"] = hero;
                break;
            case "draft_setup" when intent["heroes"] is JsonArray { Count: GameMatch.HeroesPerDeck } order
                && order.All(id => id is JsonValue v && v.TryGetValue<string>(out _))
                && intent["towerSkill"] is JsonValue tower && tower.TryGetValue<string>(out var towerSkill):
                action["heroes"] = order.DeepClone();
                action["towerSkill"] = towerSkill;
                break;
            case "shift" when IsInt(intent["unit"]) && IsInt(intent["slot"]):
                action["unit"] = intent["unit"]!.DeepClone();
                action["slot"] = intent["slot"]!.DeepClone();
                break;
            case "tower_skill" when intent["skill"] is JsonValue key && key.TryGetValue<string>(out var skill):
                action["skill"] = skill;
                foreach (string field in new[] { "unit", "slot" })
                {
                    if (!intent.TryGetPropertyValue(field, out var target)) continue;
                    if (!IsInt(target)) return null;
                    action[field] = target!.DeepClone();
                }
                break;
            case "play_card" when IsInt(intent["card"]) && IsInt(intent["slot"]):
                action["card"] = intent["card"]!.DeepClone();
                action["slot"] = intent["slot"]!.DeepClone();
                break;
            case "use_skill" when IsInt(intent["hero"]):
                action["hero"] = intent["hero"]!.DeepClone();
                if (intent["chosen"] is { } option)
                {
                    if (!SkillChoice(option)) return null;
                    action["chosen"] = option.DeepClone();
                }
                break;
            case "deploy" when intent["picks"] is JsonArray picks:
                var sanitized = new JsonArray();
                foreach (var pick in picks)
                {
                    if (pick is not JsonObject || !IsInt(pick["hero"]) || !IsInt(pick["slot"])) return null;
                    sanitized.Add(new JsonObject
                    {
                        ["hero"] = pick["hero"]!.DeepClone(),
                        ["slot"] = pick["slot"]!.DeepClone()
                    });
                }
                action["picks"] = sanitized;
                break;
            case "respond" when intent.TryGetPropertyValue("chosen", out var chosen)
                && (chosen == null || IsInt(chosen) || chosen.GetValueKind() == JsonValueKind.String):
                action["chosen"] = chosen?.DeepClone();
                break;
            default: return null;
        }
        return action;
    }

    private bool Apply(int seat, JsonObject intent, long now, string? reason = null)
    {
        var action = Bind(seat, intent);
        if (action == null)
        {
            Notify(seat, "无效操作");
            return false;
        }
        int previousRound = game.Round;
        int caster = (int?)game.PendingInput?["source"] ?? 0;
        var result = game.Submit(seat, action);
        if (!result.Ok)
        {
            Notify(seat, "操作无效 · " + result.Reason);
            return false;
        }
        bool finished = game.Winner != null;
        // A private confirmation must not reset the other player's choices or clock.
        bool privateChoice = Timed && game.Phase is "deploy" or "draft_setup" && (string?)action["t"] == game.Phase;
        if (Timed && !privateChoice)
        {
            int delay = finished ? 0 : BattleTimeline.Plan(result.Events, caster).DurationMs;
            _clock = ClockAt(now).AfterMove(game, previousRound, reason == "timeout", delay);
            _clockAt = Now;
        }
        if (finished)
        {
            _active = false;
            reason ??= action["t"]!.ToString() == "concede" ? "concede" : "base_destroyed";
            _endReason = reason;
        }
        Accepted?.Invoke(action, reason);
        if (privateChoice) SendSnapshot(seat, []);
        else Broadcast(result.Events);
        if (finished) Finished?.Invoke();
        return true;
    }

    private void Broadcast(JsonArray events)
    {
        if (Timed)
        {
            var clock = ClockAt(Now);
            SendSnapshot(1, events, clock);
            SendSnapshot(0, events, clock);
            return;
        }
        int actor = MatchBot.Actor(game);
        CancelBot();
        if (bot != null && actor == 1)
        {
            _botDue = Now + BotDelayMs;
            // Only detached seat snapshots cross threads. Start thinking during
            // the presentation delay, but keep zero-delay simulations inline.
            if (BotDelayMs > 0 && BotWorker != null)
                _decision = BotWorker(game.View(1), game.Legal(1));
            else if (BotDelayMs > 0 && !OperatingSystem.IsBrowser())
            {
                var view = game.View(1);
                var legal = game.Legal(1);
                _thinking = new();
                var token = _thinking.Token;
                _decision = Task.Run<JsonObject?>(() => bot.Choose(view, legal, token), token);
            }
        }
        if (mode == "hotseat" && actor >= 0) _localSeat = actor;
        SendSnapshot(_localSeat, events);
    }

    internal void CancelBot()
    {
        _botDue = 0;
        _thinking?.Cancel();
        _thinking?.Dispose();
        _thinking = null;
        _decision = null;
    }

    private void SendSnapshot(int seat, JsonArray events, BattleClock? snapshot = null)
    {
        var view = game.View(seat);
        if (Timed)
        {
            var clock = snapshot ?? ClockAt(Now);
            view["actionSecondsLeft"] = clock.SecondsLeft();
            view["battleClock"] = JsonSerializer.SerializeToNode(clock, JsonSerializerOptions.Web);
            if (_endReason != null) view["endReason"] = _endReason;
        }
        _lastSeq[seat] = game.Seq;
        Output?.Invoke(seat, new()
        {
            ["seat"] = seat, ["view"] = view, ["legal"] = game.Legal(seat),
            ["events"] = game.ProjectEvents(seat, events), ["paused"] = !_active
        });
    }

    public void Tick(long now)
    {
        if (game.Winner != null) return;
        foreach (var (seat, deadline) in _missing)
            if (now >= deadline)
            {
                Apply(seat, new() { ["t"] = "concede" }, now, "disconnect_timeout");
                return;
            }
        if (!_active) return;
        if (Timed) Expire(now);
        else if (bot != null && _botDue != 0 && now >= _botDue && _decision is not { IsCompleted: false })
        {
            var move = _decision?.GetAwaiter().GetResult();
            if (_decision != null && move == null) BotWorker = null;
            Apply(1, move ?? bot.Choose(game.View(1), game.Legal(1)), now);
        }
    }

    private bool Expire(long now)
    {
        if (now - _clockAt < _clock.DelayMs + _clock.RemainingMs()) return false;
        var clock = ClockAt(now);
        // Losing on time takes precedence over a simultaneous automatic pass.
        if (clock.Actor >= 0 && clock.Bank(clock.Actor).Millis == 0)
        {
            Apply(clock.Actor, new() { ["t"] = "concede" }, now, "clock_timeout");
            return true;
        }
        bool Timeout()
        {
            int actor = MatchBot.Actor(game);
            return Apply(actor, MatchBot.Fallback(game.View(actor), game.Legal(actor)), now, "timeout");
        }
        // Setup and deployment each have one shared deadline for both players.
        string phase = game.Phase;
        if (!Timeout()) return true;
        if (phase is "deploy" or "draft_setup" && game.Phase == phase) Timeout();
        // Auto-complete every remaining target of the same committed play.
        while (game.PendingInput != null && MatchBot.Actor(game) == clock.Actor)
            if (!Timeout()) break;
        return true;
    }
}
