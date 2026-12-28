using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Prismfront;

internal sealed record StoryLine(string Speaker, string Text, string? Scene = null);

internal record PuzzleLevel(string Title, string Scene, StoryPuzzle Puzzle, string[] Hints, string? Tip = null)
{
    internal static PuzzleLevel[] LoadPuzzles()
    {
        static T[] Load<T>(string name) => JsonSerializer.Deserialize<T[]>(
            Godot.FileAccess.GetFileAsString($"res://data/{name}.json"), JsonSerializerOptions.Web)
            ?? throw new InvalidDataException($"找不到谜题 · {name}");
        return [.. Load<PuzzleLevel>("puzzles"), .. Load<HeroPuzzle>("hero-puzzles")];
    }

    internal string[] Heroes { get; } = Puzzle.Allies.Select(a => a.Card)
        .Where(id => GameMatch.Definitions[id].Kind == "hero").ToArray();
}

internal sealed record StoryChapter(string Title, string Place, string Scene, string Lead,
    StoryLine[] Intro, StoryLine[] Outro, StoryPuzzle Puzzle, string[] Hints, string? Tip = null)
    : PuzzleLevel(Title, Scene, Puzzle, Hints, Tip)
{
    internal static StoryChapter[] Load() =>
        JsonSerializer.Deserialize<StoryChapter[]>(Godot.FileAccess.GetFileAsString("res://data/story.json"),
            JsonSerializerOptions.Web) ?? throw new InvalidDataException("找不到灰路故事");
}

// Lanes in the script use the numbers printed on the board, starting at one.
internal sealed record StoryUnit(string Card, int Lane, int Damage = 0, int Cooldown = 0, bool Stunned = false);

[JsonConverter(typeof(JsonStringEnumConverter<StoryGoal>))]
internal enum StoryGoal { Defend, Letter, Clear, Rescue, Escort, Siege, Sweep, Rally, Breakthrough, Triumph, Hold, Occupy }

internal sealed record StoryPuzzle(StoryGoal Goal, int Mana, StoryUnit[] Allies, StoryUnit[] Enemies,
    string[] Hand, int Health = 1, int TargetHealth = 40, string[]? Deck = null, string Tower = "shift")
{
    private const string PreserveHeroes = "守住基地，结算时初始英雄都在场";

    internal (string Main, string Condition) Targets => Goal switch
    {
        StoryGoal.Defend => ("守住桥灯", "我方基地不能被击破"),
        StoryGoal.Letter => ("让星纸鸢受到攻击", "守住我方基地"),
        StoryGoal.Clear => ("清空敌方战线", "守住我方基地"),
        StoryGoal.Rescue => ("清空敌方战线", PreserveHeroes),
        StoryGoal.Escort => ("让渡口驮龟存活", "守住我方基地"),
        StoryGoal.Siege => ($"击破敌方基地（{TargetHealth} 血）", "守住我方基地"),
        StoryGoal.Sweep => ($"击破敌方基地（{TargetHealth} 血）", "清空敌军并守住我方基地"),
        StoryGoal.Rally => ("清空敌军并守住基地", "我方场上至少留下 3 名小兵"),
        StoryGoal.Breakthrough => ($"击破敌方基地（{TargetHealth} 血）", PreserveHeroes),
        StoryGoal.Triumph => ($"清空敌军，击破 {TargetHealth} 血基地", PreserveHeroes),
        StoryGoal.Hold => ("清空敌军并守住基地", "结算时我方七格都要有单位"),
        StoryGoal.Occupy => ($"清空敌军，击破 {TargetHealth} 血基地", "守住基地，结算时我方站满七格"),
        _ => throw new InvalidDataException("未知关卡目标")
    };

    internal string Objective => $"{Targets.Main}，{Targets.Condition}";

    internal string? Failure(GameMatch game, JsonArray events)
    {
        var home = game.Entities[game.Players[0].BaseId];
        var away = game.Entities[game.Players[1].BaseId];
        if (home.IsDead)
        {
            if (away.IsDead) return "双方基地同时熄灭了。还要留一盏灯照亮归路。";
            var lanes = events.OfType<JsonObject>()
                .Where(e => (string?)e["name"] == "struck" && (int?)e["target"] == home.Id)
                .Select(e => game.Entities[(int)e["source"]!].Slot + 1).OfType<int>().Distinct().Order().ToArray();
            return lanes.Length == 0 ? "我方基地失守了。留意预判中的基地伤害。" :
                $"我方基地失守了。第 {string.Join("、", lanes)} 格的敌人发动了直攻。";
        }
        int remaining = game.Zones["p1:board"].Count;
        var allies = game.Zones["p0:board"].Select(id => game.Entities[id]);
        return Goal switch
        {
            StoryGoal.Letter when !events.Any(e => (string?)e!["name"] == "struck" &&
                game.Entities[(int)e["target"]!].CardId == "PF1_B17") => "纸鸢没有挨到那一下，回信还夹在翅膀里。",
            StoryGoal.Rescue or StoryGoal.Breakthrough or StoryGoal.Triumph when game.Entities.Values.Any(u =>
                u.Owner == 0 && u.IsHero && u.Copy == null && u.Slot == null) => "有英雄离开了战场。结算时，初始英雄都要在场。",
            StoryGoal.Clear or StoryGoal.Rescue or StoryGoal.Sweep or StoryGoal.Rally or StoryGoal.Triumph
                or StoryGoal.Hold or StoryGoal.Occupy when remaining > 0 =>
                $"敌方战线上还有 {remaining} 名守军。",
            StoryGoal.Hold or StoryGoal.Occupy when game.Zones["p0:board"].Count < 7 =>
                $"我方还空着 {7 - game.Zones["p0:board"].Count} 格。结算时七格都要有单位。",
            StoryGoal.Rally when allies.Count(u => !u.IsHero) < 3 => "敌军已清空，但留下的友方小兵不足 3 名。",
            StoryGoal.Escort when !allies.Any(u => u.CardId == "PF1_G77") => "渡口驮龟倒下了。给它留些护甲和生命。",
            StoryGoal.Siege or StoryGoal.Sweep or StoryGoal.Breakthrough or StoryGoal.Triumph or StoryGoal.Occupy when !away.IsDead =>
                $"敌方基地还剩 {away.CurrentHealth} 点生命。",
            _ => null
        };
    }
}

// Only the client compiles this partial class. No matchmaking, draws at the
// start of a new round, or changes to the rules of a competitive game.
public sealed partial class GameMatch
{
    internal GameMatch(StoryPuzzle puzzle)
    {
        Rules = new();
        Effects = new(this);
        _rng = new(0);
        CreatePlayers(puzzle.Tower, DefaultTowerSkill);
        Round = Math.Max(1, puzzle.Mana - Rules.Crystals.Initial + 1);
        Phase = "actions";
        Deployed[0] = Deployed[1] = true;
        Players[0].Crystals = puzzle.Mana;
        Players[0].CrystalCap = Rules.Crystals.Capacity(Round);
        Entities[Players[0].BaseId].Damage = Rules.BaseHp - puzzle.Health;
        Entities[Players[1].BaseId].Damage = Rules.BaseHp - puzzle.TargetHealth;

        void Place(int side, StoryUnit entry)
        {
            var unit = Create(side, entry.Card, "hand");
            if (unit.Definition?.Kind is not ("hero" or "minion") || !Move(unit.Id, "board", entry.Lane - 1))
                throw new InvalidDataException($"关卡配置 · {entry.Card} 无法进入第 {entry.Lane} 格");
            unit.Damage = entry.Damage;
            unit.SkillCooldown = entry.Cooldown;
            if (entry.Stunned) unit.BaseFlags.Add(UnitFlag.Stunned);
        }
        foreach (var entry in puzzle.Allies) Place(0, entry);
        foreach (var entry in puzzle.Enemies) Place(1, entry);
        foreach (string card in puzzle.Hand) Create(0, card, "hand");
        foreach (string card in puzzle.Deck ?? []) Create(0, card, "deck");
        Effects.RefreshStats();
        // Begin after the other side passed. A quick cast cancels that pass,
        // which matters for the drummer's combat-start trigger.
        Priority = 1;
        Pass(1);
        EventLog.Clear();
    }

    internal SubmitResult PlayStory(StoryPuzzle puzzle, JsonObject intent, out string? failure)
    {
        failure = null;
        JsonArray events;
        if (intent["t"] is not JsonValue type || !type.TryGetValue<string>(out var action) ||
            action is not ("pass" or "play_card" or "use_skill" or "shift" or "tower_skill" or "respond"))
            return new(false, "unknown_intent", []);
        if (action == "pass")
        {
            if (ActionError(0) is string error) return new(false, error, []);
            // Same entry point and closing player as the combat forecast.
            // Stop before the next round can deal fatigue or refill armor.
            ResolveRound();
            Seq++;
            events = EventLog;
            EventLog = [];
        }
        else
        {
            var result = Submit(0, intent);
            if (!result.Ok) return result;
            if (Winner == null)
            {
                if (Priority == 1 && PendingInput == null)
                {
                    Pass(1);
                    EventLog.Clear();
                }
                return result;
            }
            events = result.Events;
        }
        failure = puzzle.Failure(this, events);
        Finish(failure == null ? 0 : 1);
        return new(true, "", events);
    }
}

// Replaying a handful of deterministic moves also restores the deck, cooldowns,
// queued stars and generated tokens. A spell and all its choices are one undo.
internal sealed class StoryRun(StoryPuzzle puzzle)
{
    private readonly List<JsonObject> _moves = [];
    internal GameMatch Game { get; private set; } = new(puzzle);
    internal string? Failure { get; private set; }
    internal int ActionCount => _moves.Count(m => (string?)m["t"] != "respond");
    internal bool CanUndo => _moves.Count > 0;

    internal SubmitResult Submit(JsonObject intent)
    {
        var result = Game.PlayStory(puzzle, intent, out string? failure);
        if (result.Ok)
        {
            _moves.Add(intent.DeepClone().AsObject());
            Failure = failure;
        }
        return result;
    }

    internal void Undo()
    {
        if (!CanUndo) return;
        int from = _moves.FindLastIndex(m => (string?)m["t"] != "respond");
        _moves.RemoveRange(from, _moves.Count - from);
        Game = new(puzzle);
        Failure = null;
        foreach (var move in _moves)
        {
            var result = Game.PlayStory(puzzle, move, out _);
            if (!result.Ok) throw new InvalidDataException(result.Reason);
        }
    }
}
