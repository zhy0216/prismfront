using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public sealed record Attached(string Ench, int Source, string Duration);
public sealed record Strike(int Attacker, int Target, int Amount);
public sealed record SubmitResult(bool Ok, string Reason, JsonArray Events);

public sealed class Entity(int id, string cardId, int owner, string zone, Dictionary<string, int> tags)
{
    public int Id { get; } = id;
    public int Owner { get; } = owner;
    public string CardId { get; } = cardId;
    public string Zone { get; set; } = zone;
    public int? Slot { get; set; }
    public int PlayOrder { get; set; }
    public int? RespawnAt { get; set; }
    public int SkillCooldown { get; set; }
    // A partial cooldown reduction can leave a skill used this round on 1.
    public bool SkillUsed { get; internal set; }
    public int Damage { get; set; }
    // Spending armor survives Refresh(), including movement and changes to buffs.
    public int ArmorSpent { get; set; }
    public int ArmorLeft => Math.Max(0, Tags["armor"] - ArmorSpent);
    public Dictionary<string, int> Base { get; set; } = tags;
    public Dictionary<string, int> Tags { get; set; } = new(tags);
    public HashSet<string> BaseFlags { get; set; } = [];
    public HashSet<string> Flags { get; set; } = [];
    public List<Attached> Enchantments { get; set; } = [];
    public bool IsDead => Damage >= Tags["health"];
    internal bool CanStrike => Tags["atk"] > 0 && !Flags.Contains("stunned");
}

public sealed class Player(int baseId)
{
    public int BaseId { get; } = baseId;
    public int Crystals { get; set; }
    public int CrystalCap { get; set; }
    public int Fatigue { get; set; }
    public bool Shifted { get; set; }
}

public sealed partial class GameMatch
{
    private static JsonElement LoadData(string name)
    {
#if GODOT
        return JsonSerializer.Deserialize<JsonElement>(Godot.FileAccess.GetFileAsString($"res://data/{name}.json"));
#else
        using var stream = typeof(GameMatch).Assembly.GetManifestResourceStream($"data/{name}.json")!;
        return JsonSerializer.Deserialize<JsonElement>(stream);
#endif
    }

    private static readonly JsonElement Bundle = LoadData("cards");
    public static JsonElement Cards { get; } = Bundle.GetProperty("cards");
    public static JsonElement Enchantments { get; } = Bundle.GetProperty("enchantments");
    public static JsonElement Presets { get; } = LoadData("presets");
    internal static readonly string[] MixedPresets = ["concentrated", "spread", "mixed", "breakthrough", "frostfire"];
    internal static readonly string[] ColorPresets = ["red", "green", "blue"];
    public static string BundleId { get; } = Bundle.GetProperty("bundleId").GetString()!;
    public const int RulesVersion = 4;
    public const int HeroesPerColor = 5, HeroesPerDeck = 3, KindsPerHero = 7, MaxCopies = 3;
    public const int CardsPerHero = 10, DeckSize = HeroesPerDeck * CardsPerHero;
    internal static readonly IReadOnlyDictionary<string, string> HeroColors = Cards.EnumerateObject()
        .Where(c => c.Value.GetProperty("data").GetProperty("kind").ValueEquals("hero"))
        .ToDictionary(c => c.Name, c => c.Value.GetProperty("data").GetProperty("colors")[0].GetString()!);
    internal static readonly IReadOnlyDictionary<string, JsonElement> ActiveSkills = HeroColors.Keys
        .ToDictionary(id => id, id => Cards.GetProperty(id).GetProperty("script").GetProperty("active"));
    internal static readonly IReadOnlyDictionary<string, string> SignatureCards = HeroColors.Keys
        .ToDictionary(id => id, id => Cards.GetProperty(id).GetProperty("data").GetProperty("signature").GetString()!);
    private static readonly Dictionary<string, string> CardOwners = Cards.EnumerateObject()
        .Where(c => c.Value.GetProperty("data").GetProperty("collectible").GetBoolean())
        .ToDictionary(c => c.Name, c => c.Value.GetProperty("data").GetProperty("hero").GetString()!);
    // The editor, gallery and default deck all use the same left-to-right order.
    private static readonly Dictionary<string, string[]> HeroPools = CardOwners.GroupBy(p => p.Value)
        .ToDictionary(g => g.Key, g => g.Select(p => p.Key)
            .OrderBy(id => Cards.GetProperty(id).GetProperty("data").GetProperty("cost").GetInt32())
            .ThenBy(id => id, StringComparer.Ordinal).ToArray());
    private static readonly string[] ZoneTypes = ["board", "hand", "deck", "graveyard", "secret", "weapon", "base", "fountain"];

    public JsonObject Rules { get; } = DefaultRules();

    internal static JsonObject DefaultRules() => JsonNode.Parse($$"""
        {
          "board": {"slots": 9},
          "crystals": {"initial": 5, "growth": 1, "capMax": 10},
          "pass": {"combatAfterConsecutivePasses": 2},
          "initiative": "first_passer",
          "baseHp": 36,
          "deck": {"size": {{DeckSize}}, "maxCopies": {{MaxCopies}}, "startingHand": 3, "drawPerRound": 2, "fatigue": true},
          "playerActions": ["play_card", "shift", "use_skill"],
          "actionSeconds": 30,
          "reconnectSeconds": 90,
          "heroes": {
            "perDeck": {{HeroesPerDeck}}, "deploySchedule": [2, 1], "respawnDelay": 1,
            "allowDuplicates": false, "cardsPerHero": {{CardsPerHero}}, "kindsPerHero": {{KindsPerHero}}
          }
        }
        """)!.AsObject();

    private readonly MatchRandom _rng;
    private int _nextId = 1;
    private int _nextOrder = 3; // The two bases have play orders 1 and 2.
    public Effects Effects { get; } = new();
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

    // A saved deck's card IDs are the single source of truth for its roster.
    // First appearance (before the shuffle) fixes entity order for replays.
    internal static string[] DeckHeroes(IReadOnlyList<string> deck) =>
        CardValidator.ValidateDeck(deck, CardOwners.GetValueOrDefault, "牌组");

    public static void ValidateDeck(IReadOnlyList<string> deck) => DeckHeroes(deck);

    internal static IReadOnlyList<string> ExclusiveCards(string hero) => HeroPools[hero];

    // Start with all seven options, three signatures and a second copy of
    // the cheapest other card. None of the copies are mandatory in a save.
    internal static IEnumerable<string> DefaultHeroCards(string hero)
    {
        var pool = ExclusiveCards(hero);
        string signature = SignatureCards[hero];
        string extra = pool.First(id => id != signature);
        return pool.SelectMany(id => Enumerable.Repeat(id, id == signature ? MaxCopies : id == extra ? 2 : 1));
    }

    public static string[] BuildDeck(params string[] heroes)
    {
        if (heroes == null || heroes.Length != HeroesPerDeck || heroes.Distinct().Count() != HeroesPerDeck ||
            heroes.Any(id => string.IsNullOrWhiteSpace(id) || !HeroColors.ContainsKey(id)))
            throw new InvalidDataException($"请选择 {HeroesPerDeck} 名不同的英雄");
        var deck = heroes.SelectMany(DefaultHeroCards).ToArray();
        ValidateDeck(deck);
        return deck;
    }

    public GameMatch(string preset = "concentrated", long seedValue = 7001, string opponentPreset = "",
        string initiativeMode = "first_passer", int firstPlayer = 0, string[]? deck = null, string[]? opponentDeck = null)
    {
        _rng = new(seedValue);
        Initiative = firstPlayer is 0 or 1 ? firstPlayer : _rng.Next(2);
        Rules["initiative"] = initiativeMode;
        deck ??= (Presets.TryGetProperty(preset, out var found) ? found : Presets.GetProperty("concentrated"))
            .Deserialize<string[]>()!;
        var opponent = opponentDeck ?? (Presets.TryGetProperty(opponentPreset, out var other)
            ? other.Deserialize<string[]>()! : deck);
        var roster = DeckHeroes(deck);
        var rivals = opponent == deck ? roster : DeckHeroes(opponent);

        // Seed consumption and ID allocation order are part of the replay format.
        for (int seat = 0; seat < 2; seat++)
        {
            Slots[seat] = new int?[(int)Rules["board"]!["slots"]!];
            foreach (var zone in ZoneTypes) Zones[$"p{seat}:{zone}"] = [];
            var nexus = Create(seat, "__base", "base");
            nexus.PlayOrder = nexus.Id;
            Players[seat] = new(nexus.Id);
        }
        for (int seat = 0; seat < 2; seat++)
        {
            foreach (var card in seat == 0 ? deck : opponent)
                Create(seat, card, "deck");
            _rng.Shuffle(Zones[$"p{seat}:deck"]);
        }
        // First appearances and revivals both wait in the fountain until their
        // scheduled round. Allocate all IDs up front to keep seeded draws stable.
        var arrivals = Rules["heroes"]!["deploySchedule"]!.AsArray()
            .SelectMany((count, index) => Enumerable.Repeat(index + 1, (int)count!)).ToArray();
        for (int seat = 0; seat < 2; seat++)
        {
            var lineup = seat == 0 ? roster : rivals;
            for (int i = 0; i < lineup.Length; i++)
                Create(seat, lineup[i], "fountain").RespawnAt = arrivals[i];
            for (int i = 0; i < (int)Rules["deck"]!["startingHand"]!; i++) Draw(seat);
        }
        BeginRound();
        EventLog.Clear();
    }

    private static JsonElement Data(Entity unit) => Cards.GetProperty(unit.CardId).GetProperty("data");
    private static string Kind(Entity unit) => Data(unit).GetProperty("kind").GetString()!;

    private Dictionary<string, int> Tags(string key)
    {
        var tags = new Dictionary<string, int>
        {
            ["atk"] = 0,
            ["health"] = 0,
            ["armor"] = 0,
            ["direction"] = 0,
            ["cost"] = 0
        };
        if (key == "__base")
        {
            tags["health"] = (int)Rules["baseHp"]!;
            return tags;
        }
        var data = Cards.GetProperty(key).GetProperty("data");
        if (data.TryGetProperty("cost", out var cost)) tags["cost"] = cost.GetInt32();
        if (data.TryGetProperty("tags", out var stats))
            foreach (var stat in stats.EnumerateObject()) tags[stat.Name] = stat.Value.GetInt32();
        return tags;
    }

    internal Entity Create(int seat, string key, string zone)
    {
        var unit = new Entity(_nextId++, key, seat, $"p{seat}:{zone}", Tags(key));
        if (key != "__base" && Data(unit).TryGetProperty("flags", out var flags))
        {
            foreach (var flag in flags.EnumerateArray()) unit.BaseFlags.Add(flag.GetString()!);
            unit.Flags.UnionWith(unit.BaseFlags);
        }
        Entities.Add(unit.Id, unit);
        Zones[unit.Zone].Add(unit.Id);
        return unit;
    }

    internal bool Move(int id, string zone, int slot = -1, int? source = null)
    {
        var unit = Entities[id];
        int seat = unit.Owner;
        if (zone == "board" && SlotError(seat, slot) != null) return false;
        int? previous = unit.Slot;
        if (previous.HasValue) Slots[seat][previous.Value] = null;
        string destination = $"p{seat}:{zone}";
        if (unit.Zone != destination)
        {
            Zones[unit.Zone].Remove(id);
            Zones[destination].Add(id);
            unit.Zone = destination;
        }
        unit.Slot = null;
        if (zone != "board") return true;

        unit.Slot = slot;
        Slots[seat][slot] = id;
        if (previous.HasValue)
        {
            Moved(unit, previous.Value);
            return true;
        }
        unit.PlayOrder = _nextOrder++;
        bool hero = Kind(unit) == "hero";
        var entry = new JsonObject
        {
            ["name"] = hero ? "hero_deployed" : "unit_summoned",
            ["player"] = Players[seat].BaseId,
            ["target"] = id,
            ["cardId"] = unit.CardId,
            ["slot"] = slot
        };
        if (!hero) entry["source"] = source;
        if (source != null)
        {
            // A token may die and lose its auras before the next visible frame.
            Effects.Refresh(this);
            entry["attack"] = unit.Tags["atk"];
            entry["armor"] = unit.ArmorLeft;
        }
        EventLog.Add(entry);
        return true;
    }

    internal void Moved(Entity unit, int from)
    {
        EventLog.Add(new JsonObject
        {
            ["name"] = "unit_moved", ["target"] = unit.Id, ["fromSlot"] = from, ["toSlot"] = unit.Slot
        });
        Effects.Event(this, "unit_moved", unit.Id);
    }

    internal bool Draw(int seat)
    {
        // Public planning copies can count potential draws, never see their faces.
        if (ProjectedDeckCounts != null)
        {
            if (ProjectedDeckCounts[seat] == 0) return false;
            ProjectedDeckCounts[seat]--;
            return true;
        }
        var deck = Zones[$"p{seat}:deck"];
        if (deck.Count == 0) return false;
        int id = deck[0];
        Move(id, "hand");
        EventLog.Add(new JsonObject
        {
            ["name"] = "card_drawn",
            ["player"] = Players[seat].BaseId,
            ["target"] = id,
            ["cardId"] = Entities[id].CardId
        });
        return true;
    }

    internal int Damage(int source, int target, int amount, bool piercing = false, int? overflowFrom = null)
    {
        var unit = Entities[target];
        if (unit.CardId == "__base") amount = Math.Min(amount, unit.Tags["health"] - unit.Damage);
        if (amount <= 0) return 0;
        unit.Damage += amount;
        var entry = new JsonObject
        {
            ["name"] = "damaged",
            ["source"] = source == 0 ? null : source,
            ["target"] = target,
            ["amount"] = amount
        };
        if (piercing) entry["piercing"] = true;
        if (overflowFrom != null) entry["overflowFrom"] = overflowFrom;
        EventLog.Add(entry);
        return amount;
    }

    internal void Deaths()
    {
        if (Winner != null) return;
        // A lost aura can cause additional deaths. Remove one complete wave at a time.
        while (true)
        {
            Effects.Refresh(this);
            var wave = Entities.Values.Where(e => e.Slot.HasValue && e.IsDead).OrderBy(e => e.PlayOrder).ToArray();
            if (wave.Length == 0) break;
            foreach (var unit in wave)
            {
                var entry = new JsonObject { ["name"] = "unit_died", ["target"] = unit.Id, ["slot"] = unit.Slot };
                if (Kind(unit) == "hero")
                {
                    Move(unit.Id, "fountain");
                    unit.RespawnAt = Round + 1 + (int)Rules["heroes"]!["respawnDelay"]!;
                    entry["name"] = "hero_died";
                    entry["respawnAt"] = unit.RespawnAt;
                }
                else Move(unit.Id, "graveyard");
                EventLog.Add(entry);
            }
        }
        bool down0 = Entities[Players[0].BaseId].IsDead;
        bool down1 = Entities[Players[1].BaseId].IsDead;
        if (down0 || down1) Finish(down0 && down1 ? "draw" : down0 ? 1 : 0);
    }

    private void Finish(object result)
    {
        Winner = result;
        Phase = "over";
        PendingInput = null;
        foreach (var picks in _picks) picks.Clear();
    }
}
