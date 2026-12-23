using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed partial class GameMatch
{
    private static readonly string[] ZoneTypes = ["board", "hand", "deck", "graveyard", "secret", "weapon", "base", "fountain"];

    public MatchRules Rules { get; }

    private readonly MatchRandom _rng;
    private int _nextId = 1;
    private int _nextOrder = 3; // The two bases have play orders 1 and 2.
    public EffectExecutor Effects { get; }
    public Player[] Players { get; } = new Player[2];
    public Dictionary<int, Entity> Entities { get; } = [];
    public Dictionary<string, List<int>> Zones { get; } = [];
    public int?[][] Slots { get; } = new int?[2][];
    public JsonArray EventLog { get; private set; } = [];
    public int Seq { get; private set; }
    public int Round { get; private set; }
    public string Phase { get; private set; } = "round_start";
    public int Priority { get; private set; }
    public int Initiative { get; private set; }
    public int? FirstPasser { get; private set; }
    public int ConsecutivePasses { get; private set; }
    public bool[] Deployed { get; } = new bool[2];
    public JsonObject? PendingInput { get; set; }
    public object? Winner { get; private set; }
    private readonly List<(int Hero, int Slot)>[] _picks = [[], []];
    private sealed record StartingDeck(string[] Heroes, IGrouping<string, Entity>[] Cards);
    private readonly List<StartingDeck> _startingDecks = [];

    public GameMatch(string preset = "concentrated", long seedValue = 7001, string opponentPreset = "",
        string initiativeMode = MatchRules.ActionOrder, int firstPlayer = 0, string[]? deck = null, string[]? opponentDeck = null,
        string towerSkill = DefaultTowerSkill, string? opponentTowerSkill = null, bool draft = false,
        MatchSettings? settings = null)
    {
        Effects = new(this);
        _rng = new(seedValue);
        Initiative = firstPlayer is 0 or 1 ? firstPlayer : _rng.Next(2);
        Rules = new(initiativeMode, settings);
        if (draft)
        {
            CreatePlayers(DefaultTowerSkill, DefaultTowerSkill);
            Phase = "draft";
            Priority = Initiative;
            _draft = new(_rng);
            return;
        }

        deck ??= (Presets.TryGetProperty(preset, out var found) ? found : Presets.GetProperty("concentrated"))
            .Deserialize<string[]>()!;
        if (opponentDeck == null && Presets.TryGetProperty(opponentPreset, out var other))
            opponentDeck = other.Deserialize<string[]>()!;
        // A shared deck (including LAN) shares its skill. A separately chosen deck has its own default.
        opponentTowerSkill ??= opponentDeck == null ? towerSkill : DefaultTowerSkill;
        CreatePlayers(towerSkill, opponentTowerSkill);
        DealDecks(deck, opponentDeck ?? deck);
    }

    private void CreatePlayers(string towerSkill, string opponentTowerSkill)
    {
        // Seed consumption and ID allocation order are part of the replay format.
        for (int seat = 0; seat < 2; seat++)
        {
            Slots[seat] = new int?[Rules.Board.Slots];
            foreach (var zone in ZoneTypes) Zones[$"p{seat}:{zone}"] = [];
            var nexus = Create(seat, "__base", "base");
            nexus.PlayOrder = nexus.Id;
            Players[seat] = new(nexus.Id, seat == 0 ? towerSkill : opponentTowerSkill);
        }
    }

    private void DealDecks(string[] deck, string[] opponent)
    {
        var roster = DeckHeroes(deck);
        var rivals = opponent == deck ? roster : DeckHeroes(opponent);
        for (int seat = 0; seat < 2; seat++)
        {
            foreach (var card in seat == 0 ? deck : opponent)
                Create(seat, card, "deck");
            var pile = Zones[$"p{seat}:deck"];
            // Keep the original copies together even after recruitment. The public
            // list order depends on neither the submitted order nor the shuffle.
            var groups = pile.Select(id => Entities[id]).GroupBy(card => card.CardId)
                .OrderBy(group => group.First().Cost).ThenBy(group => group.Key, StringComparer.Ordinal).ToArray();
            var heroes = seat == 0 ? roster : rivals;
            if (_draft?.Setups?[seat] is { } setup)
            {
                heroes = setup.Heroes;
                Players[seat].TowerSkill = setup.TowerSkill;
            }
            _startingDecks.Add(new(heroes, groups));
            _rng.Shuffle(pile);
        }
        // First appearances and revivals both wait in the fountain until their
        // scheduled round. Allocate all IDs up front to keep seeded draws stable.
        var arrivals = Rules.Heroes.DeploySchedule
            .SelectMany((count, index) => Enumerable.Repeat(index + 1, count)).ToArray();
        for (int seat = 0; seat < 2; seat++)
        {
            var lineup = _startingDecks[seat].Heroes;
            for (int i = 0; i < lineup.Length; i++)
                Create(seat, lineup[i], "fountain").RespawnAt = arrivals[i];
            for (int i = 0; i < Rules.Deck.StartingHand; i++) Draw(seat);
        }
        BeginRound();
        EventLog.Clear();
    }
}
