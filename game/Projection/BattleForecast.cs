using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

internal record AttackLine(int Seat, int Slot, int Direction, int Amount, bool Open, int Overflow = 0);
internal record Reinforcement(int Seat, int Slot, string Card, int Attack, int Armor, int? Health)
{
    internal static Reinforcement FromSpawn(int owner, JsonObject spawn) => new(owner, (int)spawn["slot"]!,
        (string)spawn["cardId"]!, (int)spawn["attack"]!, (int)spawn["armor"]!, (int?)spawn["health"]);
}
internal readonly record struct ResourcePreview(int Drawn, int Restored, int Crystals);
internal record Forecast(List<AttackLine> Attacks, int[] BaseDamage, HashSet<int> Fallen, int? Landing,
    JsonObject[] BeforeCombat, Dictionary<int, Reinforcement> Summons, ResourcePreview[] Resources,
    Dictionary<int, JsonObject> PreviewUnits, int[] GroupTargets,
    Dictionary<int, int> SurvivorHealth, JsonObject[] CombatEffects);

public sealed partial class GameMatch
{
    internal int[]? ProjectedDeckCounts { get; }
    internal (int Source, HashSet<int> Units)? ProjectedGroup { get; private set; }

    private void TrackGroup(Entity card)
    {
        if (card.Definition is { Kind: "spell", Play.SelectsTarget: false }) ProjectedGroup = (card.Id, []);
    }

    // Rebuild just the public board in play order. No deck, opponent hand,
    // seed from the match or hidden picks. Tokens get the same IDs as in play:
    // every existing entity is counted in exactly one zone, including hidden ones.
    internal GameMatch(JsonObject view)
    {
        // Reconstruct the same board and bases, including custom room rules.
        var standard = MatchSettings.Standard;
        int hp = (int?)view["rules"]?["baseHp"] ?? standard.BaseHp;
        int slots = view["slots"]![0]!.AsArray().Count;
        Rules = new(settings: hp == standard.BaseHp && slots == standard.Slots
            ? standard : standard with { BaseHp = hp, Slots = slots });
        Effects = new(this);
        _rng = new(0);
        Round = (int)view["round"]!;
        Initiative = (int)view["initiative"]!;
        Priority = (int)view["priority"]!;
        ConsecutivePasses = (int?)view["consecutivePasses"] ?? 0;
        _stars = view["stars"]?.Deserialize<List<StarMark>>(JsonSerializerOptions.Web);
        Phase = "actions";
        var counts = view["zoneCounts"]!.AsObject();
        _nextId = 1 + counts.Sum(pair => (int)pair.Value!);
        ProjectedDeckCounts = new int[2];
        for (int side = 0; side < 2; side++)
        {
            ProjectedDeckCounts[side] = (int)counts[$"p{side}:deck"]!;
            Slots[side] = new int?[Rules.Board.Slots];
            foreach (string zone in ZoneTypes) Zones[$"p{side}:{zone}"] = [];
            int nexus = (int)view["players"]![side]!["baseId"]!;
            var player = view["players"]![side]!;
            Players[side] = new(nexus, (string?)player["towerSkill"] ?? DefaultTowerSkill)
            {
                Crystals = (int)player["crystals"]!, CrystalCap = (int)player["crystalCap"]!,
                TowerUses = (int?)player["towerUses"] ?? 0,
                QuickReady = (bool?)player["quickReady"] == true,
                RoundBuffs = player["roundBuffs"]?.Deserialize<List<RoundBuff>>(JsonSerializerOptions.Web)
            };
            CopyVisible(view, nexus);
            foreach (var id in view["zones"]![$"p{side}:board"]!.AsArray())
                CopyVisible(view, (int)id!);
        }
        Effects.RefreshStats();
    }

    internal Entity CopyVisible(JsonObject view, int id)
    {
        var visible = view["entities"]![id.ToString()]!;
        string card = (string)visible["cardId"]!;
        string zone = (string)visible["zone"]!;
        var copy = visible["heroCopy"]?.Deserialize<HeroCopy>(JsonSerializerOptions.Web);
        var unit = new Entity(id, card, (int)visible["owner"]!, zone, Rules.BaseHp, copy)
        {
            CopiesCreated = (int?)visible["copiesCreated"] ?? 0,
            Damage = (int)visible["damage"]!,
            ArmorSpent = (int?)visible["personalArmorSpent"] ??
                (int)visible["tags"]!["armor"]! - (int)visible["armorLeft"]!,
            SpentAuraArmor = visible["spentAuraArmor"]?.Deserialize<Dictionary<int, int>>(JsonSerializerOptions.Web),
            SkillCooldown = (int?)visible["skillCooldown"] ?? 0,
            SkillUsed = (bool?)visible["skillUsed"] ?? false,
            PassiveCooldown = (int?)visible["passiveCooldown"] ?? 0,
            PassiveUses = (int?)visible["passiveUses"] ?? 0,
            Charges = (int?)visible["charges"] ?? 0,
            DeploymentBuff = (string?)visible["deploymentBuff"],
            Slot = (int?)visible["slot"],
            PlayOrder = _nextOrder++
        };
        int direction = (int)visible["tags"]!["direction"]!;
        unit.BaseStats = unit.BaseStats with { Direction = (int?)visible["baseDirection"] ?? direction };
        if ((string?)visible["directionUntil"] is string until)
            unit.Order = new(direction, until, (bool?)visible["forcedDirection"] == true);
        // Public flags may exclude printed abilities removed by silence.
        unit.BaseFlags.Clear();
        if (visible["baseFlags"] is JsonArray innate)
            foreach (var flag in innate) unit.BaseFlags.Add(UnitFlags.Parse((string)flag!));
        else
            foreach (var flag in visible["flags"]!.AsObject()) unit.BaseFlags.Add(UnitFlags.Parse(flag.Key));
        if (visible["enchants"] is JsonArray enchants)
            foreach (var key in enchants)
                unit.Enchantments.Add(new(Enchantment.FromSnapshot(key!), id));
        Entities.Add(id, unit);
        Zones[zone].Add(id);
        if (unit.Slot is int slot) Slots[unit.Owner][slot] = id;
        else unit.RestorePersonalStats();
        return unit;
    }

    // A quick refill can put a spell or skill within reach. Test the known
    // hand against the new board, without inventing any cards just drawn.
    internal bool UnlocksAction(JsonObject view, int seat)
    {
        int before = (int)view["players"]![seat]!["crystals"]!;
        if (Priority != seat || Players[seat].Crystals <= before || Winner != null) return false;
        foreach (int id in Zones[$"p{seat}:board"])
        {
            var hero = Entities[id];
            if (hero.Definition?.Active is { } skill && skill.Cost > before
                && SkillError(seat, hero, out _) == null) return true;
        }
        int slot = MinionSlots(seat).FirstOrDefault();
        string hand = $"p{seat}:hand";
        foreach (var node in view["zones"]![hand]!.AsArray())
        {
            int id = (int)node!;
            if ((int)view["entities"]![id.ToString()]!["tags"]!["cost"]! <= before) continue;
            var card = Entities.GetValueOrDefault(id) ?? CopyVisible(view, id);
            if (card.Zone == hand && CardError(card, slot, out _) == null) return true;
        }
        return false;
    }

    // Start a candidate move or reconstruct an unfinished choice. Only the
    // selected hand card is copied, and its cost/entry effect happens once.
    internal static GameMatch? Trial(JsonObject view, int mover = 0, int slot = -1, int skill = 0, JsonNode? choice = null,
        JsonObject? tower = null)
    {
        var copy = new GameMatch(view);
        if (tower == null && skill == 0 && mover != 0 && copy.Entities.ContainsKey(mover))
            tower = new JsonObject { ["t"] = "shift", ["unit"] = mover, ["slot"] = slot };
        if (tower != null)
        {
            if ((string?)view["phase"] != "actions" || view["pendingInput"] != null) return null;
            // Only the selected visible hero is needed. Never reconstruct future debuts.
            if ((string?)tower["skill"] == "recall" && Number(tower["unit"]) is int id &&
                (string?)view["entities"]![id.ToString()]?["zone"] == $"p{copy.Priority}:fountain")
                copy.CopyVisible(view, id);
            if (copy.UseTowerSkill(copy.Priority, tower) != null) return null;
        }
        else if (skill != 0)
        {
            if ((string?)view["phase"] != "actions" || view["pendingInput"] != null ||
                !copy.Entities.TryGetValue(skill, out var hero) ||
                copy.UseSkill(copy.Priority, hero, choice) != null) return null;
        }
        else if (mover != 0)
        {
            var card = copy.CopyVisible(view, mover);
            if (copy.CardError(card, slot, out _) != null) return null;
            copy.TrackGroup(card);
            copy.Play(card, slot);
        }
        else if (view["pendingInput"] is { } prompt)
        {
            int id = (int)prompt["source"]!;
            if (!copy.Entities.ContainsKey(id)) copy.CopyVisible(view, id);
            copy.TrackGroup(copy.Entities[id]);
            copy.Effects.Play(id);
            if (prompt["firstTarget"] is { } first) copy.Effects.Respond(first);
        }
        return copy;
    }

    // Assume both sides pass. Resolve combat-start effects before locking arrows,
    // then include combat-end effects, before round-end cleanup or next-round fatigue.
    internal static Forecast? Predict(JsonObject view, int mover = 0, int slot = -1, JsonNode? choice = null, int skill = 0,
        JsonNode? firstTarget = null, JsonObject? tower = null)
    {
        var copy = Trial(view, mover, slot, skill, choice, tower);
        if (copy == null) return null;
        if (firstTarget != null && copy.PendingInput != null) copy.Effects.Respond(firstTarget);
        if (choice != null && copy.PendingInput != null) copy.Effects.Respond(choice);
        if (copy.PendingInput != null) return null;

        if (tower?["slot"] != null) mover = (int)tower["unit"]!;
        int? landing = mover == 0 ? null : copy.Entities[mover].Slot;
        // Only count this action's draws and refills. Combat triggers still
        // depend on the opponent passing, and no drawn cards are revealed.
        var resources = new ResourcePreview[2];
        for (int side = 0; side < resources.Length; side++)
        {
            var player = copy.Players[side];
            int drawn = (int)view["zoneCounts"]![$"p{side}:deck"]! - copy.ProjectedDeckCounts![side];
            int restored = copy.EventLog.Where(e => (string?)e!["name"] == "crystal_gained" &&
                (int?)e["player"] == player.BaseId).Sum(e => (int)e!["amount"]!);
            resources[side] = new(drawn, restored, player.Crystals);
        }
        // Capture the paid action before combat can injure or remove the units.
        // Both halves of a swap can lose auras and attack orders independently.
        var previewUnits = new Dictionary<int, JsonObject>();
        foreach (var effect in copy.EventLog.OfType<JsonObject>())
            if ((string?)effect["name"] is "unit_moved" or "unit_recruited" or "purified" or "hero_deployed" ||
                (string?)effect["name"] == "unit_summoned" && effect["source"] == null)
            {
                int id = (int)effect["target"]!;
                previewUnits[id] = VisibleEntity(copy.Entities[id]);
            }
        var strikes = copy.Winner == null ? copy.BeginCombat() : [];
        var beforeCombat = copy.EventLog.OfType<JsonObject>().ToArray();
        var summons = new Dictionary<int, Reinforcement>();
        foreach (var e in beforeCombat)
            if ((string?)e["name"] == "unit_summoned" && e["source"] != null)
            {
                int id = (int)e["target"]!;
                summons[id] = Reinforcement.FromSpawn(copy.Entities[id].Owner, e);
            }
        Dictionary<int, AttackLine> planned = [];
        foreach (var hit in strikes)
        {
            var source = copy.Entities[hit.Attacker];
            int origin = source.Slot!.Value;
            int? dest = copy.Entities[hit.Target].Slot;
            planned[hit.Attacker] = new(source.Owner, origin, dest - origin ?? 0, hit.Amount, dest == null);
        }
        if (copy.Winner == null) strikes = copy.Effects.ResolveStrikes(strikes);
        if (copy.Winner == null) copy.EndCombat();
        var combatEffects = copy.EventLog.Skip(beforeCombat.Length).OfType<JsonObject>().ToArray();
        var survivors = copy.Slots.SelectMany(row => row).OfType<int>()
            .ToDictionary(id => id, id => copy.Entities[id].CurrentHealth);
        var lines = strikes.Select(s => planned[s.Attacker]).ToList();
        foreach (var hit in combatEffects)
            if (hit["overflowFrom"] != null)
            {
                int i = strikes.FindIndex(s => s.Attacker == (int)hit["source"]!);
                lines[i] = lines[i] with { Overflow = (int)hit["amount"]! };
            }
        int[] loss = copy.Players.Select(p => copy.Entities[p.BaseId].Damage -
            (int)view["entities"]![p.BaseId.ToString()]!["damage"]!).ToArray();
        var dead = copy.EventLog.OfType<JsonObject>().Where(e => (string?)e["name"] is "unit_died" or "hero_died")
            .Select(e => (int)e["target"]!).ToHashSet();
        return new(lines, loss, dead, landing, beforeCombat, summons, resources, previewUnits,
            copy.ProjectedGroup?.Units.ToArray() ?? [], survivors, combatEffects);
    }
}
