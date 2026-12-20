using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>One rules instance and its private per-seat clocks and sequence numbers.
/// The caller binds seats to connections and routes only the supplied projections.</summary>
internal sealed class MatchAuthority(GameMatch game, string mode, MatchBot? bot = null)
{
    public event Action<int, JsonObject>? Output;
    // Record each validated action before the final snapshots, so a ranked result
    // can be committed and included in both terminal projections.
    public event Action<JsonObject, string?>? Accepted;
    public event Action? Finished;
    public GameMatch Game => game;
    public int BotDelayMs { get; set; } = 850;
    private bool Timed => mode is "server" or "host";
    private readonly int[] _lastSeq = [-1, -1];
    private readonly Dictionary<int, long> _missing = [];
    private long _due, _remaining;
    private int _localSeat;
    private bool _active;
    private static long Now => Environment.TickCount64;

    public void Begin()
    {
        if (_missing.Count != 0) return;
        _active = game.Winner == null;
        Broadcast([]);
    }

    public void Lost(int seat)
    {
        if (game.Winner != null || _missing.ContainsKey(seat)) return;
        if (_active) _remaining = Math.Max(1, _due - Now);
        _active = false;
        int seconds = game.Rules.ReconnectSeconds;
        _missing[seat] = Now + seconds * 1000;
        Notify(1 - seat, $"对手掉线，等待重连（{seconds} 秒）");
    }

    public void Resumed(int seat)
    {
        _missing.Remove(seat);
        if (_missing.Count == 0 || game.Winner != null) return;
        SendSnapshot(seat, []);
        Notify(seat, "对手掉线，等待重连…");
    }

    public void Receive(int seat, JsonObject message)
    {
        if (!_active) Notify(seat, "对局尚未开始、已暂停或已结束");
        else if (!IsInt(message["seq"], _lastSeq[seat]))
        {
            Notify(seat, "局面已变化，请重新选择");
            SendSnapshot(seat, []);
        }
        else if (message["intent"] is JsonObject intent) Apply(seat, intent);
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

    private void Apply(int seat, JsonObject intent, string? reason = null)
    {
        var action = Bind(seat, intent);
        if (action == null)
        {
            Notify(seat, "无效操作");
            return;
        }
        var result = game.Submit(seat, action);
        if (!result.Ok)
        {
            Notify(seat, "操作无效 · " + result.Reason);
            return;
        }
        bool finished = game.Winner != null;
        if (finished)
        {
            _active = false;
            reason ??= action["t"]!.ToString() == "concede" ? "concede" : "base_destroyed";
        }
        Accepted?.Invoke(action, reason);
        // A private confirmation must not reset the other player's choices or clock.
        if (Timed && game.Phase is "deploy" or "draft_setup" && (string?)action["t"] == game.Phase)
            SendSnapshot(seat, []);
        else Broadcast(result.Events);
        if (finished) Finished?.Invoke();
    }

    private void Broadcast(JsonArray events)
    {
        _due = 0;
        if (Timed)
        {
            if (_active) _due = Now + (_remaining > 0 ? _remaining : game.Rules.ActionSeconds * 1000);
            _remaining = 0;
            SendSnapshot(1, events);
            SendSnapshot(0, events);
            return;
        }
        int actor = MatchBot.Actor(game);
        if (bot != null && actor == 1) _due = Now + BotDelayMs;
        if (mode == "hotseat" && actor >= 0) _localSeat = actor;
        SendSnapshot(_localSeat, events);
    }

    private void SendSnapshot(int seat, JsonArray events)
    {
        var view = game.View(seat);
        if (Timed) view["actionSecondsLeft"] = (int)Math.Max(0, (_due - Now + 999) / 1000);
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
                Apply(seat, new() { ["t"] = "concede" }, "disconnect_timeout");
                return;
            }
        if (!_active || _due == 0 || now < _due) return;
        _due = 0;
        if (bot != null)
        {
            Apply(1, bot.Choose(game.View(1), game.Legal(1)));
            return;
        }
        void Timeout()
        {
            int actor = MatchBot.Actor(game);
            Apply(actor, MatchBot.Fallback(game.View(actor), game.Legal(actor)), "timeout");
        }
        // Setup and deployment each have one shared deadline for both players.
        string phase = game.Phase;
        Timeout();
        if (phase is "deploy" or "draft_setup" && game.Phase == phase) Timeout();
    }
}
