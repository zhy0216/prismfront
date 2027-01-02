using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class RulesTests
{
    public static void Run()
    {
        LegacyRandomStream();
        DeckConstruction();
        HeroDraft();
        OpeningCooldown();
        HeroRosters();
        SharedColorUnlocks();
        StunLocksHandColors();
        MinionReplacement();
        StarterHands();
        EightCrystalCards();
        HiddenInformation();
        DeckTracker();
        DeploymentAndGates();
        DeploymentBounce();
        OptionalDeployments();
        PreRound();
        TowerSkills();
        SpellsAndFullRows();
        TriggerCombatAndRevive();
        OneSidedRevival();
        RespondAndConcede();
        RoundActionOrder();
        InitiativeAndFatigue();
        LethalTrade();
        ReplayArchive();
        ReplayMatch();
        BotTests.Run();
        ForecastTests.Run();
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException($"PF1 rules failure: {name}");
    }

    internal static JsonObject Deploy(params (int Hero, int Slot)[] choices)
    {
        var picks = new JsonArray();
        foreach (var (hero, slot) in choices)
            picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = slot });
        return new() { ["t"] = "deploy", ["picks"] = picks };
    }

    private static JsonObject Play(int id, int slot = 0) => new() { ["t"] = "play_card", ["card"] = id, ["slot"] = slot };
    private static JsonObject Respond(JsonNode choice) => new() { ["t"] = "respond", ["chosen"] = choice };

    private static JsonArray Apply(GameMatch game, int seat, JsonObject action)
    {
        var seq = game.Seq;
        var result = game.Submit(seat, action);
        Check(result.Ok && game.Seq == seq + 1 && game.EventLog.Count == 0, $"apply {action} {result.Reason}");
        return result.Events;
    }

    private static void Reject(GameMatch game, int seat, JsonObject action, string reason)
    {
        var before = game.View(0);
        var result = game.Submit(seat, action);
        Check(!result.Ok && result.Reason == reason && result.Events.Count == 0
            && JsonNode.DeepEquals(before, game.View(0)), $"reject {action}: expected {reason} got {result.Reason}");
    }

    private static JsonArray Pass(GameMatch game) => Apply(game, game.Priority, new() { ["t"] = "pass" });

    private static void Start(GameMatch game)
    {
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 0), (67, 1)));
    }

    private static void OpeningCooldown()
    {
        var game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_HERBALIST", "PF1_HERO_BULL", "PF1_HERO_STAR"));
        Check(game.Entities.Values.Where(e => e.IsHero).All(hero =>
            hero.SkillCooldown == hero.Definition!.Active!.Cooldown - 1 && !hero.SkillUsed && hero.PassiveCooldown == 0),
            "round one ticks active cooldowns for both teams including reserves before deployment");
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 6), (67, 5)));
        JsonObject bull = new() { ["t"] = "use_skill", ["hero"] = 64 };
        Reject(game, 0, bull, "skill_cooldown");
        var skills = game.Legal(0)["useSkill"]!.AsArray().ToDictionary(row => (int)row!["hero"]!);
        Check(GameMatch.Predict(game.View(0), skill: 64) == null && (string?)skills[64]!["reason"] == "skill_cooldown" &&
            (bool)skills[63]!["legal"]! && GameMatch.Predict(game.View(0), skill: 63, choice: 63) != null,
            "only the one-round skill is ready to preview and cast on round one");
        Apply(game, 0, new() { ["t"] = "use_skill", ["hero"] = 63, ["chosen"] = 63 });
        Check(game.Entities[63].SkillCooldown == 1 && game.Entities[63].SkillUsed,
            "casting on round one restarts the full cooldown");
        Pass(game);
        Pass(game);
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 4)));
        Check(game.Entities[63].SkillCooldown == 0 && game.Entities[64].SkillCooldown == 0 &&
            game.Entities[65].SkillCooldown == 1, "debut and starting heroes all tick from the same round");
        Pass(game);
        Apply(game, 0, bull);
        Check(game.Round == 2 && game.Entities[64].SkillUsed && game.Entities[64].SkillCooldown == 2,
            "casting restarts the full cooldown");
        Pass(game);
        Pass(game);
        Check(game.Round == 3 && game.Entities[64].SkillCooldown == 1 && game.Entities[65].SkillCooldown == 0,
            "the three-round skill is ready while the recast timer has ticked once");
    }

    private static void LegacyRandomStream()
    {
        var rng = new MatchRandom(0x9f1);
        uint[] expected = [2098657400, 378417152, 4144009662, 3321073112, 3826915839, 4253612502, 1482203263, 45050088];
        foreach (var word in expected) Check(rng.NextWord() == word, "xoroshiro64** golden vector");
        var game = new GameMatch();
        Check(game.Zones["p0:hand"].SequenceEqual([27, 31, 21, 4, 30])
            && game.Zones["p1:hand"].SequenceEqual([36, 51, 62, 58, 34]), "legacy seed 7001 starting hands");
        Check(game.Zones["p0:deck"].Count == 25 && game.Round == 1 && game.Phase == "deploy", "round 1 draw");
        Check(game.Players.All(p => p.Crystals == 5 && p.CrystalCap == 5), "opening crystals");
        Check(game.Rules.Board.Slots == 7 && game.Slots.All(row => row.Length == 7) &&
            (int)game.View(0)["rules"]!["board"]!["slots"]! == 7, "standard matches use seven lanes per side");
        Check(game.Players.All(p => game.Entities[p.BaseId].CurrentHealth == 40), "both bases start at 40 health");
    }

    private static void DeckConstruction()
    {
        foreach (var preset in GameMatch.Presets.EnumerateObject())
        {
            var cards = preset.Value.EnumerateArray().Select(v => v.GetString()!).ToArray();
            var roster = GameMatch.DeckHeroes(cards);
            Check(cards.ToHashSet().SetEquals(roster.SelectMany(GameMatch.ExclusiveCards)),
                $"{preset.Name} includes every exclusive card");
        }

        var deck = GameMatch.BuildDeck("PF1_HERO_FROST", "PF1_HERO_GREEN", "PF1_HERO_RED").Reverse().ToArray();
        var game = new GameMatch(deck: deck);
        for (int seat = 0; seat < 2; seat++)
        {
            var ids = game.Zones[$"p{seat}:deck"].Concat(game.Zones[$"p{seat}:hand"]).Order();
            Check(ids.Select(id => game.Entities[id].CardId).SequenceEqual(deck), "custom deck order for both seats");
        }

        static void InvalidDeck(string[] invalid)
        {
            try { _ = new GameMatch(deck: invalid); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("accepted invalid deck");
        }
        InvalidDeck(deck[..^1]);
        InvalidDeck([.. deck, "PF1_R54"]);
        foreach (var id in new[] { null, "", "UNKNOWN", "PF1_HERO_RED", "PF1_B01", "PF1_BUD", "PF1_G01" })
        {
            deck[9] = id!;
            InvalidDeck(deck);
        }
        deck[9] = "PF1_R12";
        InvalidDeck(deck); // Same color, but a fourth owner.
        deck[9] = "PF1_G18";
        InvalidDeck(deck); // All card counts are legal, but two heroes now have 9 and 11.
        deck[8] = deck[9] = "PF1_R07";
        InvalidDeck(deck); // Four copies, still ten cards per hero.
    }

    private static void HeroRosters()
    {
        var heroes = GameMatch.Cards.EnumerateObject().Where(c => c.Value.GetProperty("data")
            .GetProperty("kind").ValueEquals("hero")).Select(c => c.Name).ToArray();
        var presets = GameMatch.Presets.EnumerateObject().Select(p =>
            p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray()).ToArray();
        var mixed = GameMatch.MixedPresets.Select(name => GameMatch.Presets.GetProperty(name)
            .EnumerateArray().Select(v => v.GetString()!).ToArray()).ToArray();
        Check(heroes.Length == 26 && mixed.SelectMany(GameMatch.DeckHeroes).ToHashSet().SetEquals(heroes),
            "the mixed starter decks feature every hero");
        Check(mixed.SelectMany(d => d).ToHashSet().SetEquals(heroes.SelectMany(GameMatch.ExclusiveCards)),
            "all exclusive cards are in the starter decks");
        static int Attack(string id) => GameMatch.Cards.GetProperty(id).GetProperty("data").GetProperty("tags").GetProperty("atk").GetInt32();
        static bool IsSpell(string id) => GameMatch.Cards.GetProperty(id).GetProperty("data").GetProperty("kind").ValueEquals("spell");
        var attackers = heroes.Where(h => GameMatch.HeroColors[h] == "red");
        int otherMax = heroes.Except(attackers).Max(Attack);
        Check(attackers.Min(Attack) >= otherMax && attackers.Max(Attack) > otherMax, "red heroes lead on printed attack");
        foreach (var color in GameMatch.ColorPresets)
        {
            var costs = heroes.Where(h => GameMatch.HeroColors[h] == color)
                .SelectMany(GameMatch.ExclusiveCards).Select(id => GameMatch.Definitions[id].Cost!.Value);
            int[] expectedCosts = color switch
            {
                "red" => [1, 2, 3, 4, 5, 6, 7],
                "green" => [1, 2, 3, 4, 5, 6, 7, 8],
                "blue" => [1, 2, 3, 4, 5, 6, 7],
                _ => throw new InvalidOperationException(color)
            };
            Check(costs.ToHashSet().SetEquals(expectedCosts), $"{color} exclusive card costs");
            var deck = GameMatch.Presets.GetProperty(color).EnumerateArray().Select(v => v.GetString()!).ToArray();
            Check(GameMatch.DeckHeroes(deck).All(h => GameMatch.HeroColors[h] == color), $"{color} single-color lineup");
            if (color == "red") continue;
            bool CoreCard(string id) => IsSpell(id) == (color == "blue");
            Check(deck.Count(CoreCard) > deck.Length / 2, $"{color} deck composition");
            foreach (string hero in heroes.Where(h => GameMatch.HeroColors[h] == color))
                Check(GameMatch.ExclusiveCards(hero).Count(CoreCard) >= 4,
                    $"{hero} follows its color even outside the starter deck");
        }
        Check(presets.All(d => new DeckDraft(d).Build().SequenceEqual(d)), "editing preserves curated preset order");
        int tested = 0;
        for (int a = 0; a < heroes.Length; a++)
        for (int b = a + 1; b < heroes.Length; b++)
        for (int c = b + 1; c < heroes.Length; c++)
        {
            string[] roster = [heroes[a], heroes[b], heroes[c]];
            var deck = GameMatch.BuildDeck(roster);
            var match = new GameMatch(deck: deck, seedValue: tested++, opponentPreset: "frostfire");
            string[] Fountain(int seat) => match.Zones[$"p{seat}:fountain"].Select(id => match.Entities[id].CardId).ToArray();
            Check(Fountain(0).SequenceEqual(roster) &&
                Fountain(1).SequenceEqual(["PF1_HERO_TIGER", "PF1_HERO_FROST", "PF1_HERO_SPRING"]),
                "each seat deploys only its own heroes");
            foreach (var hero in roster)
            {
                var counts = GameMatch.ExclusiveCards(hero).Select(id => deck.Count(c => c == id)).ToArray();
                Check(counts.Length == 8 ? counts.SequenceEqual([2, 2, 1, 1, 1, 1, 1, 1])
                    : counts.SequenceEqual([2, 2, 2, 1, 1, 1, 1]), "defaults double the cheapest cards up to ten");
            }
        }
        Check(tested == 2600, "every possible roster");
        foreach (string[] invalid in new string[][] { [heroes[0], heroes[1]], [heroes[0], heroes[0], heroes[1]],
            [heroes[0], heroes[1], "UNKNOWN"], [heroes[0], heroes[1], "PF1_G01"] })
        {
            try { GameMatch.BuildDeck(invalid); }
            catch (InvalidDataException) { continue; }
            throw new InvalidOperationException("accepted invalid heroes");
        }
    }

    // The guide supplies a seed for trying each lineup with the relevant cards in hand.
    private static void StarterHands()
    {
        static GameMatch Open(string preset, int seed, params string[] cards)
        {
            var game = new GameMatch(preset, seed);
            var hand = game.Zones["p0:hand"].Select(id => game.Entities[id].CardId).ToList();
            Check(cards.All(code => hand.Remove("PF1_" + code)), $"{preset} example starting hand");
            return game;
        }
        Open("concentrated", 1377, "R01", "R01", "G04", "R17");
        Open("spread", 23, "R43", "B21", "B20", "R47");
        Open("mixed", 359, "R54", "B18", "B10");
        Open("mixed", 142, "R53", "G03", "G11");
        Open("breakthrough", 55, "G17", "R16", "B13");
        Open("concentrated", 1791, "R26", "G27", "G26", "B27");
        Open("spread", 1457, "G30", "R44", "R46", "B30");
        Open("mixed", 849, "G29", "G28", "B28");
        Open("breakthrough", 84, "B33", "R12", "R33");
        Open("frostfire", 27, "B35", "R40", "R36");
        Open("scars", 2, "R40", "B36", "B38");
        Open("gale", 47, "G14", "G17", "G32", "B01", "B01");
        Open("bastion", 5, "R53", "G53");
        Open("thunder", 5, "G61", "G63", "B57");
        Open("dawn", 14, "R67", "R69", "R64");
        var game = Open("frostfire", 61, "R42", "B25", "G24");
        Apply(game, 0, Deploy((63, 0), (64, 6)));
        Apply(game, 1, Deploy((66, 0), (67, 6)));
        int Held(string code) => game.Zones["p0:hand"].Single(id => game.Entities[id].CardId == "PF1_" + code);
        Apply(game, 0, Play(Held("B25")));
        Apply(game, 0, Respond(66));
        Check(game.Priority == 0 && game.Entities[66].IsStunned && game.Players[0].Crystals == 5,
            "quick frost refunds the cost");
        Apply(game, 0, Play(Held("R42")));
        Apply(game, 0, Respond(66));
        Check(game.Priority == 1 && game.Entities[66].IsFeeble && game.Entities[66].Damage == 1,
            "blue support adds piercing damage to the weakened target");

        game = Open("red", 30, "R17", "R50", "R02");
        Start(game);
        Apply(game, 0, Play(Held("R17")));
        Apply(game, 0, Respond(63));
        Pass(game);
        Reject(game, 0, new() { ["t"] = "use_skill", ["hero"] = 63, ["chosen"] = 63 }, "skill_cooldown");
        Apply(game, 0, Play(Held("R02"), 2));
        Pass(game);
        Pass(game);
        Check(game.Entities[66].Slot == null && game.Entities[63].Attack == 8 &&
            game.Entities[63].SkillCooldown == 1, "the khan grows in combat while his active cools down");

        Open("green", 310, "G71", "G72", "G73");
        game = Open("green", 35, "G06", "G25", "G21");
        Apply(game, 0, Deploy((63, 0), (64, 2)));
        Apply(game, 1, Deploy((66, 1), (67, 2)));
        int guard = Held("G06");
        Apply(game, 0, Play(guard, 1));
        Pass(game);
        Apply(game, 0, Play(Held("G25")));
        Check(game.Entities[guard].MaxHealth == 6 && game.Entities[guard].Attack == 4 &&
            game.Players[0].Crystals == 0, "green uses all five crystals to strengthen the guard");
        Pass(game);
        var battle = Pass(game);
        Check(battle.Any(e => (string?)e!["name"] == "struck" && (int?)e["target"] == guard) &&
            game.Entities[guard].Slot == 1 && game.Entities[guard].Damage == 1 &&
            game.Entities[guard].Attack == 4, "the adjacent keeper heals the strengthened guard after combat");

        game = Open("blue", 34, "B25", "B10", "B09");
        Start(game);
        Apply(game, 0, Play(Held("B25")));
        Apply(game, 0, Respond(66));
        Check(game.Players[0].Crystals == 5, "first spell already unlocks the sweep");
        int reserve = Held("B10");
        Apply(game, 0, Play(Held("B09")));
        Check(game.Players[0].Crystals == 0 && game.Priority == 1 && game.Entities[66].Damage == 3 &&
            game.Entities[66].IsStunned && game.Entities[67].Damage == 3 && game.Entities[63].Damage == 0 &&
            game.Entities[reserve].Zone == "p0:hand", "the storm hits both enemies equally and leaves the refill in hand");
    }

    private static void EightCrystalCards()
    {
        var game = new GameMatch("mixed", seedValue: 6);
        int tree = game.Zones["p0:hand"].Single(id => game.Entities[id].CardId == "PF1_G05");
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 4), (67, 5)));
        Pass(game);
        Pass(game);
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 6)));
        Pass(game);
        Pass(game);
        Check(game.Round == 3 && game.Players[0].Crystals == 7, "third round budget");
        Reject(game, 0, Play(tree, 4), "not_enough_crystals");
        Check(GameMatch.Predict(game.View(0), tree, 4) == null, "cannot preview an unaffordable eight-drop");
        Pass(game);
        Pass(game);
        Check(game.Round == 4 && game.Players[0].Crystals == 8 &&
            GameMatch.Predict(game.View(0), tree, 4)?.Resources[0].Crystals == 0,
            "the fourth round funds an eight-crystal card");
        Apply(game, 0, Play(tree, 4));
        Check(game.Players[0].Crystals == 0 && game.Slots[0][4] == tree && game.Entities[tree].HasTaunt,
            "spending all eight crystals resolves the minion's entry effect");
    }

    private static void SharedColorUnlocks()
    {
        var game = new GameMatch(deck: GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_STAR", "PF1_HERO_BREACH"));
        Apply(game, 0, Deploy((63, 0), (64, 6)));
        Apply(game, 1, Deploy((66, 0), (67, 6)));
        // The rhino is still in the fountain. The Khan unlocks all red cards.
        var pioneer = game.Create(0, "PF1_R12", "hand");
        Apply(game, 0, Play(pioneer.Id, 2));
        Pass(game);
        Pass(game);
        Check(game.Entities[63].RespawnAt == 3, "khan defeated");
        Apply(game, 0, Deploy((65, 3)));
        Apply(game, 1, Deploy((68, 3)));
        Check(game.Entities[65].ArmorLeft == 1, "rhino deploys with printed armor");
        Apply(game, 0, Play(game.Create(0, "PF1_R01", "hand").Id, 5));
        Pass(game);
        game.Entities[65].Damage = game.Entities[65].MaxHealth;
        game.ResolveDeaths();
        Reject(game, 0, Play(game.Create(0, "PF1_R01", "hand").Id, 4), "color_locked");
    }

    private static void StunLocksHandColors()
    {
        static GameMatch StunKhan(string partner, bool solo = false)
        {
            var game = new GameMatch("blue", opponentDeck: GameMatch.BuildDeck(
                "PF1_HERO_RED", "PF1_HERO_" + partner, "PF1_HERO_STAR"));
            Apply(game, 0, Deploy((63, 0), (64, 1)));
            Apply(game, 1, Deploy((66, 4), (67, 5)));
            if (solo)
            {
                game.Entities[67].Damage = game.Entities[67].MaxHealth;
                game.ResolveDeaths();
            }
            Apply(game, 0, Play(game.Create(0, "PF1_B22", "hand").Id, 4));
            Check(game.Entities[66].IsStunned, "mist acolyte stuns the khan on entry");
            return game;
        }

        var game = StunKhan("GREEN", solo: true);
        var minion = game.Create(1, "PF1_R01", "hand");
        var spell = game.Create(1, "PF1_R07", "hand");
        var legal = game.Legal(1);
        Check(legal["playCard"]!.AsArray().All(row => (string?)row!["reason"] == "color_locked") &&
            (bool)legal["pass"]!["legal"]!, "a lone stunned hero unlocks no hand cards but can pass");
        var offer = legal["playCard"]!.AsArray().Single(row => (int)row!["card"]! == minion.Id)!;
        Check((string?)offer["missingColors"]![0] == "red" && GameMatch.Predict(game.View(1), minion.Id, 2) == null,
            "stun locks the color in legal choices and previews");
        Reject(game, 1, Play(minion.Id, 2), "color_locked");
        Reject(game, 1, Play(spell.Id), "color_locked");
        Pass(game);
        Pass(game);
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 6)));
        Check(!game.Entities[66].IsStunned, "combat clears stun");
        Apply(game, 1, Play(minion.Id, 2));

        game = StunKhan("GREEN");
        Reject(game, 1, Play(game.Create(1, "PF1_R01", "hand").Id, 2), "color_locked");
        Apply(game, 1, Play(game.Create(1, "PF1_G02", "hand").Id, 2));

        game = StunKhan("BREACH");
        game.Entities[67].BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        Apply(game, 1, Play(game.Create(1, "PF1_R01", "hand").Id, 2));

        game = StunKhan("MIRROR");
        Reject(game, 1, Play(game.Create(1, "PF1_R01", "hand").Id, 2), "color_locked");
        Apply(game, 1, Play(game.Create(1, "PF1_B11", "hand").Id, 2));
    }

    private static void HiddenInformation()
    {
        var game = new GameMatch(initiativeMode: "alternate");
        var view = game.View(0);
        Check(!view.ContainsKey("rng") && view["zones"]!["p0:deck"]!.AsArray().Count == 0
            && (int)view["zoneCounts"]!["p1:deck"]! == 25, "hidden decks");
        foreach (var id in game.Zones["p1:hand"].Concat(game.Zones["p0:deck"]).Concat(game.Zones["p1:deck"]))
            Check(view["entities"]![id.ToString()] == null, "no raw IDs from private zones");
        foreach (var id in view["zones"]!["p1:hand"]!.AsArray())
            Check((int)id! < 0 && view["entities"]![id!.ToString()]!["cardId"] == null, "opaque hand tokens");
        int baseHp = (int)view["rules"]!["baseHp"]!;
        view["slots"]![0]![0] = 42;
        view["rules"]!["baseHp"] = 1;
        Check(game.Slots[0][0] == null && game.Rules.BaseHp == baseHp, "projection detached");

        Start(game);
        Pass(game);
        var batch = Pass(game);
        var draws = game.ProjectEvents(0, batch).Where(e => (string?)e!["name"] == "card_drawn").ToArray();
        Check(draws.Length == 4 && draws[0]!["cardId"] == null && (int)draws[0]!["target"]! < 0
            && draws[1]!["cardId"] == null && draws[2]!["cardId"] != null && draws[3]!["cardId"] != null, "draw redaction in initiative order");
        Check(batch.Where(e => (string?)e!["name"] == "card_drawn").All(e => e!["cardId"] != null),
            "event redaction does not mutate authority");
    }

    private static void DeckTracker()
    {
        var custom = GameMatch.BuildDeck("PF1_HERO_GREEN", "PF1_HERO_RED", "PF1_HERO_BLUE");
        custom[9] = custom[0]; // Remove one kind and take three copies of another.
        var preset = GameMatch.Presets.GetProperty("dawn").EnumerateArray().Select(v => v.GetString()!).ToArray();
        var game = new GameMatch("dawn", opponentDeck: custom);
        var decks = new[] { preset, custom };
        for (int seat = 0; seat < 2; seat++)
        {
            var expected = decks[seat].GroupBy(key => key).OrderBy(g => GameMatch.Definitions[g.Key].Cost)
                .ThenBy(g => g.Key, StringComparer.Ordinal).ToArray();
            var own = game.View(seat)["deckLists"]![seat]!["cards"]!.AsObject();
            var publicList = game.View(1 - seat)["deckLists"]![seat]!;
            var other = publicList["cards"]!.AsObject();
            Check(publicList["heroes"]!.AsArray().Select(id => (string)id!).SequenceEqual(GameMatch.DeckHeroes(decks[seat])),
                "the public roster keeps the original deployment order");
            Check(own.Select(p => p.Key).SequenceEqual(expected.Select(g => g.Key)) &&
                other.Select(p => p.Key).SequenceEqual(expected.Select(g => g.Key)), "stable deck list independent of draw order");
            foreach (var group in expected)
            {
                int held = game.Zones[$"p{seat}:hand"].Count(id => game.Entities[id].CardId == group.Key);
                Check((int)own[group.Key]!["inHand"]! == held &&
                    (int)own[group.Key]!["remaining"]! - held == game.Zones[$"p{seat}:deck"].Count(id => game.Entities[id].CardId == group.Key),
                    "owner can distinguish opening hand and draw pile");
                Check(JsonNode.DeepEquals(other[group.Key], new JsonObject { ["total"] = group.Count(), ["remaining"] = group.Count() }),
                    "opponent sees original quantities only");
            }
            while (game.Draw(seat)) { }
            Check(JsonNode.DeepEquals(other, game.View(1 - seat)["deckLists"]![seat]!["cards"]) &&
                game.View(seat)["deckLists"]![seat]!["cards"]!.AsObject().All(p => (int)p.Value!["inHand"]! == (int)p.Value["total"]!),
                "emptying the draw pile changes only the owner's per-card breakdown");
        }

        game = new GameMatch();
        Start(game);
        Apply(game, 0, Play(4, 2));
        int Scouts(int seat) => (int)game.View(1 - seat)["deckLists"]![seat]!["cards"]!["PF1_R01"]!["remaining"]!;
        Check(Scouts(0) == 1 && Scouts(1) == 2, "a public play changes only the original deck");
        var sacrifice = game.Create(1, "PF1_R01", "hand");
        game.Move(sacrifice.Id, "board", 2);
        game.Recruit(game.Entities[67], sacrifice, game.Entities[4]);
        game.Bounce(67, game.Entities[4]);
        Check(game.Entities[4].Zone == "p1:hand" && Scouts(0) == 1 && Scouts(1) == 2,
            "generated and stolen cards never change the recipient's deck list");
    }

    private static void DeploymentAndGates()
    {
        var game = new GameMatch();
        var opening = game.Legal(0)["deploy"]!;
        Check((int)opening["required"]! == 2 && JsonNode.DeepEquals(opening["heroes"], new JsonArray(63, 64)),
            "offer only the first two heroes in deck order");
        foreach (int seat in new[] { 0, 1 })
        {
            var view = game.View(seat);
            Check(JsonNode.DeepEquals(view["zones"]!["p0:fountain"], new JsonArray(63, 64)) &&
                JsonNode.DeepEquals(view["zones"]!["p1:fountain"], new JsonArray(66, 67)) &&
                view["entities"]!["65"] == null && view["entities"]!["68"] == null,
                "a known future hero has no interactive entity before debut");
        }
        Reject(game, 0, Deploy((63, 0), (65, 1)), "wrong_zone");
        Reject(game, 0, Deploy((63, 0)), "invalid_choice");
        Reject(game, 0, Deploy((63, -1), (64, 1)), "invalid_slot");
        Reject(game, 0, Deploy((63, 0), (63, 1)), "slot_occupied");
        Reject(game, 0, Deploy((63, 0), (64, 0)), "slot_occupied");
        Reject(game, 0, Deploy((66, 0), (64, 1)), "wrong_zone");
        var plan = Deploy((66, 0), (67, 1));
        Check(Apply(game, 1, plan).Count == 0 && game.Deployed[1], "secret commitment");
        plan["picks"]![0]!["slot"] = 6;
        Check(game.View(0)["slots"]![1]!.AsArray().All(id => id == null), "no early reveal");
        Reject(game, 1, plan, "invalid_choice");
        var reveal = Apply(game, 0, Deploy((64, 1), (63, 0)));
        Check(reveal.Take(4).Select(e => (int)e!["target"]!).SequenceEqual([63, 64, 66, 67]) &&
            reveal.Count == 5 && (string?)reveal[4]!["name"] == "pre_round" && (int)reveal[4]!["round"]! == 1 &&
            game.Slots[1][0] == 66, "atomic, deterministic reveal before the first pre-round");
        Reject(game, 1, Play(36, 6), "wrong_player");
        Reject(game, 0, Play(36, 6), "wrong_zone");
        Reject(game, 0, Play(4, -1), "invalid_slot");
        Reject(game, 0, Play(4, 7), "invalid_slot");
        Reject(game, 0, Play(27, 6), "color_locked");
        var legal = game.Legal(0)["playCard"]!.AsArray()[0]!;
        Check((string?)legal["missingColors"]![0] == "blue", "legal moves report missing colors");
        var big = game.Create(0, "PF1_G05", "hand");
        Reject(game, 0, Play(big.Id, 2), "not_enough_crystals");
        Apply(game, 0, Play(4, 2));
        Check(game.Players[0].Crystals == 4 && game.Priority == 1 && game.Slots[0][2] == 4, "minion play");
        Pass(game);
        Apply(game, 0, Play(21, 3));
        Check(game.ConsecutivePasses == 0 && game.FirstPasser == 1, "play resets pass streak");
    }

    private static void DeploymentBounce()
    {
        var game = new GameMatch();
        var actions = new JsonArray();
        JsonArray Step(int seat, JsonObject intent)
        {
            intent["player"] = seat;
            actions.Add(intent);
            return Apply(game, seat, intent);
        }
        Step(0, Deploy((63, 0), (64, 1)));
        Step(1, Deploy((66, 6), (67, 5)));
        Step(0, Play(4, 2));
        Step(1, new() { ["t"] = "pass" });
        Step(0, new() { ["t"] = "pass" });
        var slots = game.Legal(0)["deploy"]!["slots"]!.AsArray();
        Check(slots.Any(s => (int)s! == 0) && slots.All(s => (int)s! != 2),
            "heroes can replace heroes but not minions");
        Reject(game, 0, Deploy((65, 2)), "slot_occupied");
        Check(Step(1, Deploy((68, 6))).Count == 0 && game.Slots[1][6] == 66 && game.Entities[66].RespawnAt == null,
            "a committed replacement does not reveal or bounce its target");
        var reveal = Step(0, Deploy((65, 1)));
        int revealFrame = game.Seq;
        Check(reveal.Select(e => (string)e!["name"]!).SequenceEqual(
            ["unit_bounced", "hero_deployed", "unit_bounced", "hero_deployed", "pre_round"]) &&
            reveal.Take(4).Select(e => (int)e!["target"]!).SequenceEqual([64, 65, 66, 68]) &&
            (int)reveal[0]!["source"]! == 65 && (int)reveal[0]!["slot"]! == 1 &&
            game.Entities[64].RespawnAt == 3 && game.Entities[66].RespawnAt == 3 &&
            game.Slots[0][1] == 65 && game.Slots[1][6] == 68 &&
            !game.HasHeroColor(0, "green") && game.HasHeroColor(0, "blue"),
            "both replacements reveal in seat order and immediately switch colors");
        Step(1, new() { ["t"] = "pass" });
        Step(0, Play(31));
        Step(0, Respond(4));
        int recallFrame = game.Seq;
        Step(0, Play(4, 2));
        Check(game.Entities[65].Attack == game.Entities[65].BaseStats.Attack + 2,
            "the returned scout replays its entry effect beside the new hero");
        Step(1, new() { ["t"] = "pass" });
        Step(0, new() { ["t"] = "pass" });
        Check(JsonNode.DeepEquals(game.Legal(0)["deploy"]!["heroes"], new JsonArray(64)),
            "the replaced hero can deploy next round");
        Step(0, new() { ["t"] = "concede" });
        var record = new JsonObject
        {
            ["bundleId"] = GameMatch.BundleId, ["rulesVersion"] = GameMatch.RulesVersion,
            ["preset"] = "concentrated", ["seed"] = 7001, ["intents"] = actions,
            ["winner"] = 1, ["seq"] = game.Seq, ["round"] = game.Round
        };
        var replay = Recording.FromMatch(record, 1);
        int Remaining(int frame, string id) => (int)replay.Frames[frame].View["deckLists"]![0]!["cards"]![id]!["remaining"]!;
        Check(Remaining(recallFrame - 1, "PF1_R01") == 1 && Remaining(recallFrame, "PF1_R01") == 2 &&
            Remaining(recallFrame + 1, "PF1_R01") == 1 && Remaining(recallFrame, "PF1_B16") == 0,
            "replay tracks spell, bounce and replay of the same copy without double counting");
        Check(JsonNode.DeepEquals(replay.Frames[revealFrame].Events, reveal) &&
            replay.Frames[recallFrame].View["entities"]!["4"] == null &&
            (string?)replay.Frames[recallFrame].Events[0]!["destination"] == "hand" &&
            JsonNode.DeepEquals(replay.Frames[^1].View, game.View(1)), "replay preserves bounce events and queue");
    }

    private static void OptionalDeployments()
    {
        var game = new GameMatch();
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 4), (67, 5)));
        for (int slot = 2; slot < game.Slots[0].Length; slot++) game.Move(game.Create(0, "PF1_G13", "hand").Id, "board", slot);
        game.EventLog.Clear();
        Pass(game);
        Pass(game);
        Check((int)game.Legal(0)["deploy"]!["required"]! == 0, "full row permits deferral");
        Apply(game, 0, Deploy((65, 0)));
        Apply(game, 1, Deploy((68, 6)));
        Check(game.Slots[0][0] == 65 && game.Entities[63].RespawnAt == 3, "full row also permits a replacement");

        Apply(game, 0, Play(31));
        Apply(game, 0, Respond(64));
        Pass(game);
        Pass(game);
        var offer = game.Legal(0)["deploy"]!;
        Check((int)offer["required"]! == 1 && JsonNode.DeepEquals(offer["heroes"], new JsonArray(63, 64)),
            "one empty slot and one hero offer two arrivals with only the first mandatory");
        Reject(game, 0, Deploy((64, 0)), "wrong_zone");
        var picks = MatchBot.CompleteDeployment(game.View(0), game.Legal(0), new Dictionary<int, int> { [1] = 64 });
        Apply(game, 0, new() { ["t"] = "deploy", ["picks"] = picks.DeepClone() });
        Check(game.Slots[0][0] == 63 && game.Slots[0][1] == 64 && game.Entities[65].RespawnAt == 4,
            "auto-fill respects a later pick and fills the gap with a replacement");

        game = new GameMatch(firstPlayer: 1);
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 3), (67, 6)));
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < game.Slots[0].Length; slot++)
            {
                if (game.Slots[side][slot] != null) continue;
                string card = slot switch { 4 => "PF1_G14", 5 => "PF1_G39", _ => "PF1_G13" };
                game.Move(game.Create(side, card, "hand").Id, "board", slot);
            }
        Pass(game);
        Pass(game);
        Check(Apply(game, 1, Deploy()).Count == 0 && game.Phase == "deploy", "a deferral stays private");
        var deferred = Apply(game, 0, Deploy());
        Check(game.Phase == "actions" && (string?)deferred[0]!["name"] == "pre_round" &&
            deferred.Skip(1).All(e => (string?)e!["name"] == "buffed") &&
            deferred.Skip(1).Select(e => (int?)e!["source"]).Distinct().SequenceEqual([game.Slots[1][5], game.Slots[0][5]]),
            "after two deferrals the does grant armor in initiative order and full rows prevent summons");
    }

    private static void PreRound()
    {
        var game = new GameMatch(firstPlayer: 1, settings: MatchSettings.Standard with { Slots = 9 });
        Apply(game, 0, Deploy((63, 2), (64, 8)));
        Apply(game, 1, Deploy((66, 5), (67, 7)));
        var matriarch = game.Create(0, "PF1_G14", "hand");
        var doe = game.Create(0, "PF1_G39", "hand");
        var scholar = game.Create(0, "PF1_B37", "hand");
        game.Move(matriarch.Id, "board", 3);
        game.Move(doe.Id, "board", 6);
        game.Move(scholar.Id, "board", 7);
        game.EventLog.Clear();

        var preview = GameMatch.Predict(game.View(0))!;
        Check(!preview.BeforeCombat.Any(e => (int?)e["source"] == matriarch.Id || (int?)e["source"] == doe.Id),
            "combat previews never repeat pre-round effects");
        Pass(game);
        var battle = Pass(game);
        int cards = game.Zones["p0:hand"].Count;
        Check(game.Phase == "deploy" && cards == 7 && game.Slots[0][0] == null &&
            scholar.Damage > 0 && scholar.Armor == 0 && battle.All(e => (string?)e!["name"] != "pre_round"),
            "ordinary draw and combat do not fire pre-round effects while deployment is pending");
        Check(Apply(game, 0, Deploy((65, 0))).Count == 0 && game.Slots[0][0] == null,
            "no summon or bonus draw on a private pick");
        var reveal = Apply(game, 1, Deploy((68, 2)));
        Check(reveal.Select(e => (string)e!["name"]!).SequenceEqual(
            ["hero_deployed", "hero_deployed", "pre_round", "unit_summoned", "buffed", "card_drawn"]) &&
            game.Phase == "actions" && game.Priority == 1 && game.ConsecutivePasses == 0,
            "both heroes enter before pre-round, then initiative gets the first action");
        Check(game.Slots[0][0] == 65 && game.Entities[game.Slots[0][1]!.Value].CardId == "PF1_WOLF" &&
            scholar.ArmorLeft == 1 && doe.ArmorLeft == 0 && game.Zones["p0:hand"].Count == cards + 1,
            "the wolf skips the newly deployed hero, the doe and scholar see wounds");
        var hidden = game.ProjectEvents(1, reveal)[^1]!;
        Check(hidden["cardId"] == null && (int)hidden["target"]! < 0, "the scholar's draw stays private");

        Pass(game);
        var next = Pass(game);
        Check(game.Round == 3 && game.Phase == "actions" && game.Entities[game.Slots[0][4]!.Value].CardId == "PF1_WOLF" &&
            next.Count(e => (string?)e!["name"] == "pre_round") == 1 &&
            next.TakeWhile(e => (string?)e!["name"] != "pre_round").Count(e => (string?)e!["name"] == "card_drawn") == 4,
            "an empty deployment runs pre-round once after both regular draws");
        Check(scholar.Armor == 1 && game.Zones["p0:hand"].Count == cards + 3,
            "last round's armor expired and a vacant opposing lane grants no draw");
    }

    private static void TriggerCombatAndRevive()
    {
        var game = new GameMatch(initiativeMode: "alternate");
        Start(game);
        Pass(game);
        var combat = Pass(game);
        Check(combat.Count(e => (string?)e!["name"] == "struck") == 4 && game.Round == 2, "both sides strike");
        Check(game.Entities[63].RespawnAt == 3 && game.Entities[66].RespawnAt == 3
            && game.Entities[64].Damage == 3, "simultaneous deaths and surviving damage");
        Check(game.Priority == 1 && game.Players[0].Crystals == 6, "round two initiative and refill");
        Check(JsonNode.DeepEquals(game.Legal(0)["deploy"]!["heroes"], new JsonArray(65)) &&
            JsonNode.DeepEquals(game.View(0)["zones"]!["p0:fountain"], new JsonArray(65, 63)),
            "third hero debuts while a fallen hero rests");
        Apply(game, 0, Deploy((65, 2)));
        Reject(game, 1, Deploy((66, 2)), "wrong_zone");
        Apply(game, 1, Deploy((68, 2)));
        Reject(game, 1, Play(36, 0), "color_locked");
        Pass(game);
        Pass(game);
        Check((int)game.Legal(0)["deploy"]!["required"]! == 1, "respawns after schedule ends");
        Apply(game, 0, Deploy((63, 3)));
        Apply(game, 1, Deploy((66, 5)));
        Check(game.Entities[63].Damage == 0 && game.Entities[63].RespawnAt == null, "respawn reset");
        Pass(game);
        Pass(game);
        Check(game.Entities[1].Damage == 5 && game.Entities[2].Damage == 5, "empty lanes hit bases");
    }

    private static void MinionReplacement()
    {
        var game = new GameMatch();
        Start(game);
        Apply(game, 0, Play(21));
        Apply(game, 0, Respond(2));
        int bud = game.Slots[0][2]!.Value;
        var offer = game.Legal(0)["playCard"]!.AsArray().Single(p => (int)p!["card"]! == 4)!;
        Check((bool)offer["legal"]! && (int)offer["intent"]!["slot"]! == 3 &&
            JsonNode.DeepEquals(offer["slots"], new JsonArray(3, 4, 5, 6, 2, 0, 1)),
            "offer open lanes first, then friendly minions and finally heroes");
        Reject(game, 0, Play(27, 2), "color_locked");
        Reject(game, 0, Play(game.Create(0, "PF1_G05", "hand").Id, 2), "not_enough_crystals");
        Check(!game.Move(4, "board", 2) && game.Slots[0][2] == bud, "ordinary movement cannot replace a minion");
        Check(!game.Move(4, "board", 1) && game.Slots[0][1] == 64, "ordinary movement cannot replace a hero");

        var before = game.View(0);
        var preview = GameMatch.Predict(before, 4, 2)!;
        Check(preview.Landing == 2 && preview.Fallen.Contains(bud) && !preview.Fallen.Contains(4) &&
            JsonNode.DeepEquals(before, game.View(0)), "replacement previews only the outgoing minion's death");
        int attack = game.Entities[64].Attack;
        var events = Apply(game, 0, Play(4, 2));
        Check(events.Select(e => (string?)e!["name"]).SequenceEqual(
            ["action_taken", "card_played", "destroyed", "unit_died", "unit_summoned", "buffed"]) &&
            (int)events[2]!["source"]! == 4 && (int)events[2]!["target"]! == bud &&
            (string?)events[2]!["reason"] == "replace" && (int)events[3]!["slot"]! == 2 &&
            game.Entities[bud] is { Zone: "p0:graveyard", Slot: null, IsDead: true } &&
            game.Slots[0][2] == 4 && game.Entities[4].Attack == game.Entities[4].BaseStats.Attack &&
            game.Entities[64].Attack == attack + 2 && game.Players[0].Crystals == 2 && game.Priority == 1,
            "one payment, token destruction before entry and one scout effect");

        game = new GameMatch();
        Start(game);
        var hero = game.Entities[63];
        hero.Damage = 2;
        before = game.View(0);
        preview = GameMatch.Predict(before, 4, 0)!;
        Check(preview.Landing == 0 && !preview.Fallen.Contains(hero.Id) && JsonNode.DeepEquals(before, game.View(0)),
            "playing over the only red hero is legal before its color leaves the board");
        events = Apply(game, 0, Play(4, 0));
        Check(events.Select(e => (string?)e!["name"]).SequenceEqual(
            ["action_taken", "card_played", "unit_bounced", "unit_summoned", "buffed"]) &&
            JsonNode.DeepEquals(events[2], preview.BeforeCombat.Single(e => (string?)e["name"] == "unit_bounced")) &&
            (int?)events[2]!["source"] == 4 && (int?)events[2]!["target"] == hero.Id &&
            hero is { Zone: "p0:fountain", Slot: null, RespawnAt: 2, Damage: 2 } && !game.HasHeroColor(0, "red") &&
            game.Slots[0][0] == 4 && game.Players[0].Crystals == 4 && game.Priority == 1,
            "the hero bounces before the scout enters and buffs its new neighbor");
    }

    private static void SpellsAndFullRows()
    {
        var deck = GameMatch.BuildDeck("PF1_HERO_RED", "PF1_HERO_STAR", "PF1_HERO_BULL");
        var game = new GameMatch(deck: deck);
        Start(game);
        for (int i = 2; i < game.Slots[0].Length; i++)
            game.Move(game.Create(0, "PF1_G01", "hand").Id, "board", i);
        game.EventLog.Clear();
        var spell = game.Create(0, "PF1_R54", "hand");
        var legal = game.Legal(0)["playCard"]!.AsArray();
        var row = legal.Single(a => (int)a!["card"]! == spell.Id)!;
        Check((bool)row["legal"]! && row["slots"]!.AsArray().Count == 0, "spells need no vacancy");
        var minion = legal.Single(a => (int)a!["card"]! == 4)!;
        Check((bool)minion["legal"]! && (int)minion["intent"]!["slot"]! == 2 &&
            JsonNode.DeepEquals(minion["slots"], new JsonArray(2, 3, 4, 5, 6, 0, 1)),
            "a full row still offers every slot, keeping minions ahead of heroes");
        Apply(game, 0, row["intent"]!.AsObject());
        Check(game.PendingInput != null && spell.Zone == "p0:graveyard", "spell asks for target after payment");
        Reject(game, 0, Respond(-1), "invalid_choice");
        Reject(game, 0, Respond("2"), "invalid_choice");
        Reject(game, 0, Respond(2), "invalid_choice");
        Apply(game, 0, JsonNode.Parse("""{"t":"respond","chosen":63}""")!.AsObject());
        Reject(game, 0, Respond(2), "invalid_choice");
        Apply(game, 0, Respond(66));
        Check(game.Entities[66].Slot == null && game.Entities[63].Damage == 3 && game.Entities[2].Damage == 0 &&
            game.Players[0].Crystals == 5 - spell.Cost && game.Priority == 1,
            "two network targets, armored hero duel and single cost payment");

        game = new GameMatch(deck: deck);
        Start(game);
        game.Move(66, "graveyard");
        game.Move(67, "graveyard");
        Reject(game, 0, Play(game.Create(0, "PF1_R54", "hand").Id), "no_target");
    }

    private static void OneSidedRevival()
    {
        var game = new GameMatch(opponentDeck: GameMatch.BuildDeck("PF1_HERO_GREEN", "PF1_HERO_BLUE", "PF1_HERO_RED"));
        Start(game);
        game.Entities[63].Damage = 2;
        Pass(game);
        Pass(game);
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 2)));
        Pass(game);
        Pass(game);
        Check(game.Phase == "deploy" && game.Deployed.SequenceEqual([false, true]), "automatic empty deployment");
        var reveal = Apply(game, 0, Deploy((63, 5)));
        Check(game.Phase == "actions" && game.Slots[0][5] == 63 && (string?)reveal[^1]!["name"] == "pre_round",
            "one-sided deployment starts pre-round immediately after the one required pick");
    }

    private static void RespondAndConcede()
    {
        var game = new GameMatch("breakthrough");
        Start(game);
        var spell = game.Create(0, "PF1_B53", "hand");
        Apply(game, 0, Play(spell.Id));
        Reject(game, 1, new() { ["t"] = "pass" }, "awaiting_input");
        Reject(game, 1, Respond("pages"), "wrong_player");
        Reject(game, 0, Respond("unknown"), "invalid_choice");
        Check(game.View(1)["pendingInput"]!["options"]!.AsArray().All(o => o == null), "private branch options");
        int before = game.Zones["p0:hand"].Count;
        Apply(game, 0, Respond("pages"));
        Check(game.Zones["p0:hand"].Count == before + 2, "the chosen branch resolves");
        Pass(game);
        Pass(game);
        Apply(game, 0, new() { ["t"] = "concede" });
        Check(game.Winner is 1 && game.Phase == "over", "concession during deployment");
        Reject(game, 0, new() { ["t"] = "pass" }, "game_over");
    }

    private static void RoundActionOrder()
    {
        foreach (int first in new[] { 0, 1 })
        foreach (bool followUp in new[] { false, true })
        {
            int other = 1 - first;
            var game = new GameMatch(firstPlayer: first);
            Start(game);
            void Minion(int seat, string id, int slot) =>
                Apply(game, seat, Play(game.Create(seat, id, "hand").Id, slot));
            Minion(first, "PF1_R01", 2);
            Pass(game); // The opponent passes before the quickcast.
            Minion(first, "PF1_R12", 3);
            Check(game.Priority == first && game.ConsecutivePasses == 0 && (bool)game.Legal(first)["pass"]!["legal"]!,
                "a quickcast breaks the pass streak and the caster chooses what to do next");
            Reject(game, other, new() { ["t"] = "pass" }, "wrong_player");
            if (followUp) Minion(first, "PF1_R01", 4);
            int next = followUp ? other : first;
            Check(game.Priority == next && game.Initiative == first, "only a normal follow-up hands over priority");
            Pass(game);
            Check(game.Round == 1 && game.Priority == 1 - next, "the other player can still respond");
            Pass(game);
            Check(game.Round == 2 && game.Initiative == next && game.Priority == next,
                "the player after the final passer opens the next round");
            Apply(game, 0, Deploy((65, 5)));
            Apply(game, 1, Deploy((68, 5)));
            Check(game.Priority == next && (bool)game.Legal(next)["pass"]!["legal"]!,
                "deployment preserves the action order");
        }
    }

    private static void InitiativeAndFatigue()
    {
        var game = new GameMatch(initiativeMode: "first_passer");
        Start(game);
        foreach (var hero in game.Entities.Values.Where(e => e.Slot != null).ToArray())
            game.Move(hero.Id, "graveyard");
        foreach (var id in game.Zones["p0:deck"].ToArray()) game.Move(id, "graveyard");
        Pass(game);
        Pass(game);
        Check(game.Priority == 0 && game.Players[0].Fatigue == 2 && game.Entities[1].Damage == 3,
            "first passer and first fatigue");
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 2)));
        game.Move(65, "graveyard");
        game.Move(68, "graveyard");
        while (game.Winner == null && game.Round < 5)
        {
            Pass(game);
            Pass(game);
        }
        Check(game.Winner == null && game.Entities[1].CurrentHealth == 4 && game.Players[0].Crystals == 9,
            "eight missed draws deal 36 damage");
        Pass(game);
        var lethal = Pass(game);
        Check(game.Winner is 1 && game.Entities[1].CurrentHealth == 0 && game.Players[0].Crystals == 10 &&
            lethal.All(e => (string?)e!["name"] != "pre_round"),
            "lethal fatigue deals only the remaining four damage and ends the match before pre-round");

        game = new GameMatch();
        Start(game);
        while (game.Round < 8)
        {
            if (game.Phase == "deploy")
                foreach (int seat in new[] { 0, 1 })
                    if (!game.Deployed[seat]) Apply(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
            Pass(game);
            Pass(game);
        }
        Check(game.Players.All(p => p is { Crystals: 12, CrystalCap: 12 }), "mana keeps growing past ten");
        game.Players[0].Crystals = 9;
        game.RestoreCrystals(0, 5);
        Check(game.Players[0].Crystals == 12 && (int)game.EventLog[^1]!["amount"]! == 3,
            "refills still respect this round's capacity above ten");
    }

    private static void LethalTrade()
    {
        var game = new GameMatch();
        Apply(game, 0, Deploy((63, 0), (64, 1)));
        Apply(game, 1, Deploy((66, 2), (67, 3)));
        game.Entities[1].Damage = game.Entities[2].Damage = game.Rules.BaseHp - 1;
        Pass(game);
        var batch = Pass(game);
        Check(game.Winner is "draw" && game.Phase == "over" && batch.All(e => (string?)e!["name"] != "combat_ended"),
            "both bases down atomically, no further phase");
    }

    private static void ReplayArchive()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            var archive = Recording.Load(seat);
            Check(archive.Count == 8, "all golden recordings are bundled");
            foreach (var recording in archive)
            {
                var source = JsonNode.Parse(Godot.FileAccess.GetFileAsString($"res://replays/golden/{recording.Name}.json"))!;
                int i = 0;
                foreach (var frame in recording.Frames)
                {
                    Check((int)frame.View["seq"]! == i++ && (int)frame.Legal["player"]! == seat,
                        $"timeline for {recording.Name}");
                    Check(frame.View["deployed"]!.AsArray().Count == 2, "archive seat status");
                    foreach (var (_, unit) in frame.View["entities"]!.AsObject())
                        Check(unit!["cardId"] == null || unit["flags"] is JsonObject, "normalized flags");
                }
                var events = recording.Frames.SelectMany(f => f.Events).OfType<JsonObject>().ToArray();
                foreach (var (type, amount) in source["expectedEventCounts"]!.AsObject())
                    Check(events.Count(e => (string?)e["name"] == type) == (int)amount!, $"{recording.Name} {type}");
                int cursor = 0;
                foreach (var expected in source["expectedEventSequence"]!.AsArray().OfType<JsonObject>())
                {
                    int found = Array.FindIndex(events, cursor, e => expected.All(pair => JsonNode.DeepEquals(e[pair.Key], pair.Value)));
                    Check(found >= 0, $"{recording.Name} missing {expected}");
                    cursor = found + 1;
                }
            }
        }
    }

    private static void ReplayMatch()
    {
        var record = new JsonObject
        {
            ["bundleId"] = GameMatch.BundleId,
            ["rulesVersion"] = GameMatch.RulesVersion,
            ["preset"] = "spread",
            ["seed"] = 678,
            ["intents"] = new JsonArray(new JsonObject { ["t"] = "concede", ["player"] = 0 }),
            ["winner"] = 1,
            ["seq"] = 1,
            ["round"] = 1
        };
        var recording = Recording.FromMatch(record, 1);
        Check(recording.Frames.Count == 2 && recording.Frames[0].View["winner"] == null
            && (int)recording.Frames[1].View["winner"]! == 1, "PF1 replay frames");
        record["winner"] = 0;
        try
        {
            Recording.Replay(record);
            throw new InvalidOperationException("replay accepted a mismatching result");
        }
        catch (InvalidDataException) { }

        record["winner"] = 1;
        record.Remove("rulesVersion");
        try
        {
            Recording.Replay(record);
            throw new InvalidOperationException("replay accepted a recording with obsolete deployment rules");
        }
        catch (InvalidDataException) { }
    }
}
