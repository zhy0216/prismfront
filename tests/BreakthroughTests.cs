using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void Breakthrough()
    {
        var deck = GameMatch.Presets.GetProperty("breakthrough").EnumerateArray().Select(c => c.GetString()!).ToArray();
        var expansion = GameMatch.Cards.EnumerateObject().Where(c => c.Value.GetProperty("set").ValueEquals("breakthrough")
            && c.Value.GetProperty("data").GetProperty("collectible").GetBoolean()).Select(c => c.Name).ToHashSet();
        Check(expansion.Count == 15 && expansion.IsSubsetOf(deck) && deck.Distinct().Count() == 21,
            "breakthrough includes every new card");
        ArmorAndPiercing();
        QuickRetainsPriority();
        DiagonalNeedsDefender();
        TauntAndOverflow();
        BreachRoar();
        HeroAssault();
        TauntOnlyAffectsCurrentAttackers();
        ReplacingDirectionOrders();
        TauntExpiresAfterCombat();
        PackDeployment();
        BeforeAndAfterCombat();
        DividedTides();
        Lesson();
    }

    private static void Lesson()
    {
        for (int seat = 0; seat < 2; seat++)
        {
            var frames = Recording.Breakthrough(seat).Frames;
            Check(frames.All(f => !string.IsNullOrEmpty(f.Caption) && (int)f.Legal["player"]! == seat),
                "every lesson step is explained and projected for the viewer");
            var battles = frames.Where(f => f.Events.Any(e => (string?)e!["name"] == "combat_began")).ToList();
            var roar = frames.Single(f => f.Events.Any(e => (string?)e!["cardId"] == "PF1_R13" &&
                (string?)e["name"] == "card_played"));
            var targets = roar.View["slots"]![0]!.AsArray().OfType<JsonValue>().ToArray();
            Check(targets.Length == 3 && targets.All(id =>
                (bool?)roar.View["entities"]![id.ToString()]!["flags"]!["feeble"] == true),
                "the roar weakens both heroes and the herald");
            Check(battles.Count == 4 && (int)battles[0].View["entities"]!["1"]!["damage"]! == 9 &&
                (int)battles[0].View["entities"]!["2"]!["damage"]! == 9, "each side takes eight direct and one overflow");
            Check((int?)battles[0].View["initiative"] == 1 && (int?)battles[1].View["initiative"] == 0,
                "the first of the two closing passes determines next round's initiative");
            var focus = GameMatch.Predict(frames[frames.IndexOf(battles[1]) - 1].View)!;
            Check(focus.Attacks.Where(a => a.Seat == 0 && a.Slot + a.Direction == 4)
                .Select(a => a.Overflow).SequenceEqual([0, 3, 3]), "three attackers overflow twice onto the base");
            var casts = frames.Where(f => f.Events.Any(e => (string?)e!["name"] == "skill_used")).ToArray();
            int copy = (int)casts[0].View["slots"]![0]![2]!;
            Check(casts.Length == 2 && casts[0].View["entities"]![copy.ToString()]!["heroCopy"] != null &&
                (int)casts[0].View["slots"]![0]![5]! == 64, "mirror and copy occupy different lanes");
            var pack = GameMatch.Predict(frames[frames.IndexOf(battles[^1]) - 1].View)!;
            Check(pack.Attacks.Any(a => a is { Seat: 1, Slot: 0, Open: true, Amount: 3 }) &&
                !pack.BeforeCombat.Any(e => (bool?)e["piercing"] == true), "the adept only attacks on its first turn");
            Check((int?)frames[^1].View["slots"]![1]![4] == 68, "the wolf caller survives the mirror and keeps its aura");
            var reveal = frames[^1].Events;
            Check(reveal.Select(e => (string)e!["name"]!).SequenceEqual(
                ["hero_deployed", "hero_deployed", "pre_round", "unit_summoned", "damaged", "unit_died"]) &&
                (string?)reveal[3]!["cardId"] == "PF1_WOLF" && (int)reveal[3]!["armor"]! == 1 &&
                (int)reveal[4]!["source"]! == (int)frames[^1].View["slots"]![1]![0]! &&
                (int)reveal[4]!["amount"]! == 2 && (bool?)reveal[4]!["piercing"] == true &&
                (int)reveal[3]!["target"]! == (int)reveal[5]!["target"]!,
                "after deployment the first player's wolf arrives with moon armor before the adept pierces it");
        }
    }

    private static JsonArray Step(GameMatch game, int seat, JsonObject intent)
    {
        var result = game.Submit(seat, intent);
        Check(result.Ok, $"{intent} · {result.Reason}");
        return result.Events;
    }

    // Mirrored heroes leave the interior seven slots free for the effect under test.
    private static GameMatch Field(int first = 0, bool green = false)
    {
        var game = new GameMatch("breakthrough", firstPlayer: first, deck: green ?
            GameMatch.BuildDeck("PF1_HERO_BREACH", "PF1_HERO_MOON", "PF1_HERO_MIRROR") : null,
            settings: MatchSettings.Standard with { Slots = 9 });
        for (int side = 0; side < 2; side++)
        {
            var heroes = game.Zones[$"p{side}:fountain"];
            Step(game, side, new()
            {
                ["t"] = "deploy", ["picks"] = new JsonArray(
                    new JsonObject { ["hero"] = heroes[0], ["slot"] = 0 },
                    new JsonObject { ["hero"] = heroes[1], ["slot"] = 8 })
            });
        }
        return game;
    }

    private static JsonArray Play(GameMatch game, string code, int slot = 0) =>
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = game.Create(0, $"PF1_{code}", "hand").Id, ["slot"] = slot });

    private static JsonArray Pass(GameMatch game) => Step(game, game.Priority, new() { ["t"] = "pass" });

    private static void ArmorAndPiercing()
    {
        var game = new GameMatch();
        var guard = Place(game, "G05", 1, 3);
        Cast(game, "B61", guard.Id);
        Check(guard.ArmorLeft == 0 && guard.Damage == 1, "first hit uses the two points of armor");
        game.Move(guard.Id, "board", 4);
        game.Effects.RefreshStats();
        Cast(game, "B40", guard.Id);
        Check(guard.Damage == 2 && guard.ArmorLeft == 0, "moving and refreshing never refill armor");
        Place(game, "G15", 1, 3);
        Check(guard.ArmorLeft == 1 && guard.Armor == 3, "new armor granted on top of spent armor");
        var snapshot = game.View(0);
        Check((int)snapshot["entities"]![guard.Id.ToString()]!["armorLeft"]! == 1 &&
            new GameMatch(snapshot).Entities[guard.Id].ArmorLeft == 1, "remaining armor projected exactly");
        Cast(game, "B03", guard.Id);
        Check(guard.Armor == 2 && guard.ArmorLeft == 0 && !guard.HasTaunt,
            "silence removes effects and grants but keeps spent printed armor");

        var tortoise = Place(game, "G13", 1, 5);
        Cast(game, "B38", tortoise.Id);
        Cast(game, "B38", tortoise.Id);
        Check(tortoise.ArmorLeft == 3 && tortoise.Damage == 4, "piercing bypasses but does not spend armor");
        Cast(game, "B14", tortoise.Id);
        Check(tortoise.Slot == null && tortoise.IsStunned && tortoise.ArmorLeft == 3,
            "tidal prison stuns and pierces");
        var ward = Place(game, "G07", 1, 5);
        Place(game, "G15", 1, 6);
        Cast(game, "B14", ward.Id);
        Check(ward.ArmorLeft == 1 && ward.Damage == 0 && !ward.HasDivineShield
            && ward.IsStunned, "shield intercepts even piercing damage, not the stun");
        Cast(game, "B05", ward.Id);
        Check(ward.Slot == null && ward.ArmorLeft == 1, "destroy ignores armor");

        var ally = Place(game, "G07", 0, 2);
        Cast(game, "G16", ally.Id);
        var pierce = game.Create(1, "PF1_B38", "graveyard");
        game.Effects.Play(pierce.Id);
        game.Effects.Respond(ally.Id);
        Check(ally.ArmorLeft == 3 && ally.HasTaunt && !ally.HasDivineShield,
            "shield breaks before armor");
        var pup = Place(game, "WOLF", 1, 2);
        Cast(game, "B13", pup.Id);
        var publicBoard = new GameMatch(game.View(0));
        publicBoard.Effects.Expire("end_of_combat");
        publicBoard.Effects.Expire("end_of_round");
        Check(!publicBoard.Entities[ally.Id].HasTaunt && publicBoard.Entities[pup.Id].IsFeeble,
            "public copy distinguishes temporary grants from printed flags, even if they overlap");
        game.Effects.Expire("end_of_combat");
        game.Effects.Expire("end_of_round");
        Check(ally.ArmorLeft == 0 && !ally.HasTaunt, "temporary taunt and armor both expire");
    }

    private static void QuickRetainsPriority()
    {
        var game = Field(first: 1);
        Pass(game);
        int count = game.Zones["p0:hand"].Count;
        var batch = Play(game, "B11", 6);
        Check(game.Priority == 0 && game.FirstPasser == 1 && game.ConsecutivePasses == 0 &&
            game.Zones["p0:hand"].Count == count + 1 && game.Players[0].Crystals == 3, "quick draw clears pass streak");
        var draw = game.ProjectEvents(1, batch).Single(e => (string?)e!["name"] == "card_drawn")!;
        Check(draw["cardId"] == null && (int)draw["target"]! < 0, "quick draw stays hidden");
        Play(game, "B13");
        int enemy = game.Slots[1][8]!.Value;
        Check(game.Priority == 0 && Options(game).Contains(enemy) && !Options(game).Contains(game.Slots[0][8]!.Value)
            && game.Submit(0, new() { ["t"] = "pass" }).Reason == "awaiting_input", "targeted quick still requires a choice");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = enemy });
        Check(game.Entities[enemy].IsFeeble && game.Priority == 0, "quick after a prompt");
        Play(game, "R12", 5);
        Check(game.Priority == 0 && game.Players[0].Crystals == 0 && (bool)game.Legal(0)["pass"]!["legal"]!,
            "zero crystals after quick still leaves the player in control");
        Pass(game);
        Check(game.Phase == "actions" && game.Priority == 1, "first new pass does not start combat");
        Pass(game);
        Check(game.Initiative == 0 && game.Priority == 0 && !game.Entities[enemy].IsFeeble,
            "after the opponent follows the caster's pass, the caster opens the next round");
    }

    private static AttackLine ForecastAttack(GameMatch game, int side, int slot) =>
        GameMatch.Predict(game.View(side))!.Attacks.Single(a => a.Seat == side && a.Slot == slot);

    private static void DiagonalNeedsDefender()
    {
        var game = new GameMatch();
        var blocker = Place(game, "G03", 1, 6);
        var edge = Place(game, "G03", 0, 6, direction: 1);
        var open = Place(game, "G03", 0, 2, direction: 1);
        Check(ForecastAttack(game, 0, 6) is { Direction: 0, Open: false } &&
            ForecastAttack(game, 0, 2) is { Direction: 0, Open: true },
            "an off-board or empty diagonal falls back to the opposite slot");
        game.ResolveRound();
        Check(blocker.Damage == edge.Attack && game.Entities[game.Players[1].BaseId].Damage == open.Attack,
            "only the unblocked lane strikes the base");

        game = Field(first: 1);
        Place(game, "G03", 1, 3);
        blocker = Place(game, "G03", 1, 4);
        var flank = Place(game, "G03", 1, 5);
        var flanker = Place(game, "G03", 0, 4, direction: 1);
        Check(ForecastAttack(game, 0, 4) is { Direction: 1, Open: false }, "a real flanking target can be chosen");
        var preview = GameMatch.Predict(game.View(1), flank.Id, 6)!;
        Check(preview.Attacks.Any(a => a is { Seat: 0, Slot: 4, Direction: 0, Open: false }),
            "the defender sees the attack return to center before committing the shift");
        Step(game, 1, new() { ["t"] = "shift", ["unit"] = flank.Id, ["slot"] = 6 });
        var substitute = Place(game, "G03", 1, 5);
        Check(ForecastAttack(game, 0, 4) is { Direction: 0, Open: false },
            "filling the vacated diagonal does not restore the old order");
        Pass(game);
        Pass(game);
        Check(blocker.Damage == flanker.Attack && substitute.Damage == 0 && game.Entities[game.Players[1].BaseId].Damage == 0,
            "the attack hits the opposite defender even when both flanks are occupied");
    }

    private static void TauntAndOverflow()
    {
        var game = Field();
        Place(game, "R14", 0, 3);
        Place(game, "R12", 0, 4);
        Place(game, "R12", 0, 5);
        var guard = Place(game, "G50", 1, 4);
        game.EventLog.Clear();
        Play(game, "B13");
        var prediction = GameMatch.Predict(game.View(0), choice: guard.Id)!;
        var attackers = prediction.Attacks.Where(a => a.Seat == 0 && a.Slot is >= 3 and <= 5).ToArray();
        Check(attackers.Select(a => a.Direction).SequenceEqual([1, 0, -1]) &&
            attackers.Select(a => a.Overflow).SequenceEqual([0, 0, 3]), "all three arrows share defender's armor and life");
        Check(prediction.BaseDamage.SequenceEqual([1, 3]) && prediction.Fallen.Contains(guard.Id),
            "the defender returns one overflow damage, neither rhino causes overflow");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = guard.Id });
        Check(GameMatch.Predict(game.View(1))!.Attacks.SequenceEqual(prediction.Attacks), "taunt forecast from both seats");
        game.Entities[1].Damage = game.Rules.BaseHp - 1;
        game.Entities[2].Damage = game.Rules.BaseHp - 3;
        Pass(game);
        var hits = Pass(game).Where(e => e!["overflowFrom"] != null).ToArray();
        Check(game.Winner is "draw" && hits.Length == 2 && guard.Damage == guard.BaseStats.Health, "simultaneous overflow lethal");
        Check(hits.Where(e => (int)e!["overflowFrom"]! == guard.Id).Sum(e => (int)e!["amount"]!) == 3,
            "overflow is reported exactly once per attacker");

        game = new GameMatch();
        var enemy = Place(game, "G01", 1, 1);
        Place(game, "R14", 0, 1);
        Check(enemy.IsFeeble, "breach herald marks its opposite");
        Cast(game, "B09");
        Check(enemy.Slot == null && game.Entities[2].Damage == 0, "spell overkill never spills");
        var pup = Place(game, "WOLF", 1, 2);
        var duelist = Place(game, "R12", 0, 3);
        Place(game, "G05", 1, 3);
        Cast(game, "G11", duelist.Id, pup.Id);
        Check(game.Entities[2].Damage == 1 && pup.Slot == null, "duel bypasses taunt and still overflows");
    }

    private static void BreachRoar()
    {
        var game = SkillField("BREACH", "RED");
        Place(game, "G03", 0, 0);
        var scout = Place(game, "R01", 1, 0);
        Place(game, "G03", 0, 2);
        var blocker = Place(game, "G03", 1, 2);
        var roar = game.Create(0, "PF1_R13", "hand");
        var preview = GameMatch.Predict(game.View(0), roar.Id)!;
        Check(preview.BaseDamage.SequenceEqual([0, 2]) && !scout.IsFeeble,
            "the roar previews overflow outside the rhino's lane without changing the board");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = roar.Id });
        Check(game.Players[0].Crystals == 3 && game.Priority == 1 && game.PendingInput == null,
            "the two-mana roar needs no target and passes priority");
        Check(game.Zones["p1:board"].All(id => game.Entities[id].IsFeeble) &&
            game.Zones["p0:board"].All(id => !game.Entities[id].IsFeeble),
            "the roar weakens all enemy heroes and minions, never allies");
        Check(!Place(game, "G03", 1, 6).IsFeeble, "reinforcements arriving after the roar are unaffected");
        Pass(game);
        var events = Pass(game);
        Check(events.Any(e => (int?)e!["overflowFrom"] == scout.Id && (int?)e["amount"] == 2) &&
            game.Entities[game.Players[1].BaseId].Damage == 2, "the scout's excess damage reaches the base");
        Check(blocker.Slot == 2 && !blocker.IsFeeble && game.Entities[67].Slot == 8 &&
            !game.Entities[67].IsFeeble && game.Entities[66].IsFeeble,
            "the roar expires for surviving minions and heroes while the frontal aura remains");
    }

    private static void HeroAssault()
    {
        var game = SkillField("BREACH", "MIRROR", 3);
        game.Players[0].Crystals = game.Players[0].CrystalCap = 8;
        var copy = game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(3, 4, 0, 0)));
        game.Move(copy.Id, "board", 5);
        Place(game, "G15", 1, 3); // One armor on the six-health defender.
        Place(game, "HERO_RED", 0, 0); // Open lane.
        Place(game, "G03", 0, 8); // A minion facing a hero.
        Use(game, 66);
        Pass(game);
        var card = game.Create(0, "PF1_R32", "hand");
        var preview = GameMatch.Predict(game.View(0), card.Id)!;
        var events = Step(game, 0, new() { ["t"] = "play_card", ["card"] = card.Id });
        var strikes = events.Where(e => (string?)e!["name"] == "struck").ToArray();
        Check(game.Players[0].Crystals == 0 && game.Priority == 1 && game.PendingInput == null &&
            strikes.Length == 3 && strikes.All(e => (int)e!["target"]! == 66) &&
            strikes.Select(e => (int)e!["source"]!).ToHashSet().SetEquals([63, 64, copy.Id]),
            "seven mana sends only the encircling heroes, including a copy, at their current target");
        Check(events.Where(e => (int?)e!["overflowFrom"] == 66).Select(e => (int)e!["amount"]!).SequenceEqual([1, 3]) &&
            game.Entities[2].Damage == 4 && game.Entities[66].Slot == null,
            "the last strike still overflows after lethal and the open lane never hits the base");
        var remaining = GameMatch.Predict(game.View(1))!;
        Check(preview.GroupTargets.ToHashSet().SetEquals([63, 64, copy.Id]) &&
            preview.Fallen.Contains(66) && preview.Attacks.SequenceEqual(remaining.Attacks) &&
            preview.BaseDamage[1] == remaining.BaseDamage[1] + 4,
            "the forecast includes immediate overflow and the subsequent combat");

        game = SkillField("BREACH", "RED", 0);
        game.Players[0].Crystals = game.Players[0].CrystalCap = 8;
        game.Move(66, "board", 3);
        Place(game, "G03", 0, 3);
        var briar = Place(game, "HERO_BRIAR", 1, 4);
        briar.Damage = 2;
        var weak = game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(0, 4, 0, 0)));
        game.Move(weak.Id, "board", 8);
        game.Entities[63].BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        card = game.Create(0, "PF1_R32", "hand");
        var before = game.View(0);
        var cast = new JsonObject { ["t"] = "play_card", ["card"] = card.Id };
        Check(GameMatch.Predict(before, card.Id) == null && game.Submit(0, cast).Reason == "no_target" &&
            JsonNode.DeepEquals(before, game.View(0)),
            "open lanes, minions, stunned heroes and zero attack cannot enable the assault");

        game.Entities[63].BaseFlags.Remove(UnitFlag.Stunned);
        game.Entities[64].BaseFlags.Add(UnitFlag.Quickstrike);
        game.Move(64, "board", 5);
        game.Effects.RefreshStats();
        Use(game, briar.Id);
        Pass(game);
        var quick = Step(game, 0, cast).Single(e => (string?)e!["name"] == "struck")!;
        Check((int)quick["source"]! == 64 && (bool?)quick["quickstrike"] == true && briar.Slot == null &&
            game.Entities[64].Damage == 2 && game.Entities[2].Damage == 0,
            "a lethal quickstrike triggers thorns and cancels the slower attack on the fallen defender");
    }

    private static void TauntOnlyAffectsCurrentAttackers()
    {
        var game = new GameMatch();
        var blocker = Place(game, "G03", 1, 3);
        var original = Place(game, "G03", 0, 3);
        var guard = Place(game, "G05", 1, 4);
        Check(ForecastAttack(game, 0, 3).Direction == 1, "taunt redirects an existing attacker");
        Cast(game, "B16", original.Id);
        var replacement = Place(game, "G03", 0, 3);
        var late = Place(game, "G03", 0, 5);
        Check(ForecastAttack(game, 0, 3) is { Direction: 0, Open: false } &&
            ForecastAttack(game, 0, 5) is { Direction: 0, Open: true },
            "neither a replacement nor a later arrival inherits taunt");
        game.ResolveRound();
        Check(blocker.Damage == replacement.Attack && guard.ArmorLeft == guard.Armor &&
            game.Entities[game.Players[1].BaseId].Damage == late.Attack,
            "the replacement hits its blocker and the late arrival hits the base");

        game = new GameMatch();
        Place(game, "G03", 1, 4);
        Place(game, "G05", 0, 3);
        Check(ForecastAttack(game, 1, 4).Direction == -1, "taunt also redirects the other seat");
        guard = Place(game, "G05", 0, 5);
        var other = Place(game, "G03", 0, 6);
        Check(ForecastAttack(game, 1, 4).Direction == 1, "a later taunt replaces the earlier order");
        Cast(game, "B01", guard.Id, other.Id);
        Check(ForecastAttack(game, 1, 4) is { Direction: 0, Open: true },
            "swapping the taunter away clears aim despite a replacement and a previous taunt");

        game = new GameMatch();
        var attacker = Place(game, "G03", 0, 1);
        Place(game, "B12", 0, 0);
        blocker = Place(game, "G03", 1, 1);
        guard = Place(game, "G05", 1, 0);
        guard.Damage = guard.MaxHealth - 2;
        Place(game, "G14", 1, 4);
        var forecast = GameMatch.Predict(game.View(0))!;
        Check(attacker.Direction == -1 && forecast.Summons.Count == 0 &&
            forecast.Attacks.Any(a => a is { Seat: 0, Slot: 1, Direction: -1, Open: false }),
            "combat previews do not bring forward the adept's next piercing hit");
        game.Effects.TriggerEvent("pre_round");
        Check(guard.Slot == null && game.Entities[game.Slots[1][0]!.Value].CardId == "PF1_WOLF" &&
            ForecastAttack(game, 0, 1) is { Direction: 0, Open: false },
            "pre-round piercing clears taunt even when the matriarch immediately replaces the guard");
        game.ResolveRound();
        Check(blocker.Damage == attacker.Attack && game.Slots[1][0] == null, "the attacker hits its frontal blocker");
    }

    private static void TauntExpiresAfterCombat()
    {
        var game = new GameMatch();
        var attacker = Place(game, "G02", 1, 4);
        var guard = Place(game, "G05", 0, 3);
        game.ResolveRound();
        Check(guard.Damage == attacker.Attack - guard.Armor && !guard.HasTaunt &&
            ForecastAttack(game, 1, 4) is { Direction: 0, Open: true },
            "a surviving printed taunter does not redirect a second combat");
        Cast(game, "G22", guard.Id);
        Check(ForecastAttack(game, 1, 4).Direction == -1, "granting taunt again redirects once more");
        game.ResolveRound();
        Check(guard.Slot == 3 && !guard.HasTaunt && guard.Armor == guard.BaseStats.Armor + 1 &&
            ForecastAttack(game, 1, 4) is { Direction: 0, Open: true },
            "the permanent armor survives the granted taunt");

        var unused = game.Create(0, "PF1_G05", "hand");
        var returned = Place(game, "G05", 0, 5);
        Cast(game, "B16", returned.Id);
        Check(returned.HasTaunt, "bounce keeps the current taunt");
        game.ResolveRound();
        Check(!returned.HasTaunt && unused.HasTaunt,
            "combat expires a bounced taunt without spending one still waiting for its first play");
    }

    private static void ReplacingDirectionOrders()
    {
        var game = SkillField("RIDER");
        var flanker = Place(game, "G03", 0, 3, direction: 1);
        Check(flanker.Direction == 1, "printed diagonal has a target");
        Place(game, "G05", 1, 3);
        Check(flanker.Direction == 0 && ForecastAttack(game, 0, 3).Direction == 0,
            "a frontal taunt overrides the printed diagonal");
    }

    private static void PackDeployment()
    {
        var game = Field(green: true);
        Place(game, "G09", 0, 2);
        var spell = game.Create(0, "PF1_G17", "hand");
        game.EventLog.Clear();
        var preview = GameMatch.Predict(game.View(0), spell.Id, 0)!;
        var batch = Step(game, 0, new() { ["t"] = "play_card", ["card"] = spell.Id, ["slot"] = 0 });
        int[] pups = batch.Where(e => (string?)e!["cardId"] == "PF1_WOLF").Select(e => (int)e!["target"]!).ToArray();
        Check(preview.Summons.Keys.SequenceEqual(pups) && pups.Length == 2 &&
            pups.Select(id => game.Entities[id].Slot).SequenceEqual([1, 3]), "sparse public copy predicts exact summon IDs and slots");
        Check(pups.All(id => preview.Summons[id].Attack == 3 && game.Entities[id].Attack == 3 &&
            game.Entities[id].IsFeeble),
            "summoned wolves gain the adjacent aura and printed feeble");
        var hero = game.Entities[63];
        var partner = game.Entities[64];
        Pass(game);
        game.Players[0].Crystals = 3;
        Play(game, "R16");
        Check(Options(game).ToHashSet().SetEquals([hero.Id, partner.Id]), "the anthem targets only friendly heroes");
        var anthem = GameMatch.Predict(game.View(0), choice: hero.Id)!;
        Check(anthem.Attacks.Any(a => a is { Seat: 0, Slot: 0, Amount: 9, Overflow: 3 }),
            "the boosted rhino breaks through one armor and five health");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = hero.Id });
        Check(game.Players[0].Crystals == 0 && hero.Attack == hero.BaseStats.Attack + 4 &&
            hero.ArmorLeft == hero.BaseStats.Armor + 2 && partner.Attack == partner.BaseStats.Attack &&
            partner.ArmorLeft == partner.BaseStats.Armor && pups.All(id => game.Entities[id].Attack == 3),
            "three mana boosts only the chosen hero and leaves the wolves unchanged");
        game.Effects.Expire("end_of_round");
        Check(hero.Attack == hero.BaseStats.Attack && hero.ArmorLeft == hero.BaseStats.Armor, "the anthem expires");
        Cast(game, "G25");
        Check(pups.All(id => game.Entities[id].Attack == preview.Summons[id].Attack + 2) && hero.Attack == hero.BaseStats.Attack,
            "the green group spell grows both tokens and spares the hero");

        game = Field(green: true);
        foreach (int i in Enumerable.Range(1, 6)) Place(game, "G13", 0, i);
        var pack = Play(game, "G17");
        Check(pack.Count(e => (string?)e!["cardId"] == "PF1_WOLF") == 1 && !game.Slots[0].Contains(null),
            "only summon as many as fit");
        Pass(game);
        game.Players[0].Crystals = 5;
        var full = game.Create(0, "PF1_G17", "hand");
        var offer = game.Legal(0)["playCard"]!.AsArray().Single(p => (int)p!["card"]! == full.Id)!;
        Check(!(bool)offer["legal"]! && game.Submit(0, offer["intent"]!.AsObject()).Reason == "no_target" &&
            game.Players[0].Crystals == 5 && full.Zone == "p0:hand", "full row cannot pay for a pure summon spell");
        game.Move(game.Slots[1][0]!.Value, "board", 2);
        Check(game.ConsecutivePasses == 1, "failed summon leaves the earlier pass intact");
        Pass(game);
        var optional = game.Legal(0)["deploy"]!;
        Check(!game.Deployed[0] && (int)optional["required"]! == 0 &&
            JsonNode.DeepEquals(optional["heroes"], new JsonArray(65)) &&
            JsonNode.DeepEquals(optional["slots"], new JsonArray(0, 8)),
            "a full board offers only hero replacements");
        Step(game, 0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        Check(game.Deployed[0] && !game.Deployed[1], "timeout defers the last hero without forcing a bounce");
        Step(game, 1, MatchBot.Fallback(game.View(1), game.Legal(1)));
        game.Move(game.Slots[0][7]!.Value, "graveyard");
        Pass(game);
        Pass(game);
        var deploy = game.Legal(0)["deploy"]!;
        Check(!game.Deployed[0] && (int)deploy["required"]! == 1 && (int)deploy["heroes"]![0]! == 65,
            "deferred hero can deploy next round");
        Step(game, 0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        Check(game.Deployed[0], "deferred hero accepted");
    }

    private static void BeforeAndAfterCombat()
    {
        var game = Field(green: true);
        var mother = Place(game, "G14", 0, 4);
        var tiger = Place(game, "R36", 1, 1);
        game.Players[0].Crystals = game.Players[0].CrystalCap = 7;
        var keeper = game.Create(0, "PF1_G60", "hand");
        game.EventLog.Clear();
        var preview = GameMatch.Predict(game.View(0), keeper.Id, 6)!;
        var entry = Step(game, 0, new() { ["t"] = "play_card", ["card"] = keeper.Id, ["slot"] = 6 });
        int bud = game.Slots[0][1]!.Value;
        var summons = entry.Where(e => (string?)e!["name"] == "unit_summoned").ToArray();
        Check(summons.Select(e => (int)e!["target"]!).SequenceEqual([keeper.Id, bud]) &&
            (int?)summons[1]!["source"] == keeper.Id && game.Players[0].Crystals == 0,
            "the keeper lands before summoning one bud in the leftmost vacancy");
        Check(preview.Summons.Single().Key == bud && preview.Summons[bud] is { Slot: 1, Card: "PF1_BUD" } &&
            preview.Fallen.Contains(bud) && preview.Fallen.Contains(tiger.Id),
            "the entry bud fights the tiger this round in the preview");
        Check(GameMatch.Predict(game.View(0))!.Summons.Count == 0, "combat does not repeat the entry summon");
        Pass(game);
        Check(Pass(game).All(e => (string?)e!["name"] != "unit_summoned") && game.Phase == "deploy" &&
            game.Entities[bud].Slot == null && tiger.Slot == null, "the trade leaves both slots open until deployment");
        Step(game, 1, MatchBot.Fallback(game.View(1), game.Legal(1)));
        var reveal = Step(game, 0, MatchBot.Fallback(game.View(0), game.Legal(0)));
        var spawned = reveal.Where(e => (string?)e!["name"] == "unit_summoned").ToArray();
        int wolf = (int)spawned[0]!["target"]!;
        Check(spawned.Select(e => (int)e!["source"]!).SequenceEqual([mother.Id, keeper.Id]) &&
            game.Slots[0][1] == 65 && game.Slots[0][2] == wolf && game.Entities[wolf].ArmorLeft == 1 &&
            game.Entities[game.Slots[0][3]!.Value].CardId == "PF1_BUD",
            "deployment takes the first vacancy, then summons take the next two in play order");

        var mage = Place(game, "B12", 1, 2);
        var tortoise = Place(game, "G13", 0, 5);
        Place(game, "HERO_RED", 1, 5);
        game.EventLog.Clear();
        var prediction = GameMatch.Predict(game.View(0))!;
        Check(prediction.Summons.Count == 0 && prediction.Fallen.Contains(wolf) &&
            prediction.Attacks.Any(a => a is { Seat: 1, Slot: 2, Open: false }),
            "the newly played adept must fight the existing wolf");
        Pass(game);
        var events = Pass(game);
        Check(game.Entities[wolf].Slot == null &&
            events.Any(e => (string?)e!["name"] == "struck" && (int)e["source"]! == wolf), "wolf strikes back");
        Check(!events.Any(e => (bool?)e!["piercing"] == true && (int)e["source"]! == mage.Id) &&
            tortoise.Damage == 0 && tortoise.ArmorLeft == 3, "battle heal and next round armor refresh");
        Check(events.Any(e => (string?)e!["name"] == "armor_absorbed" && (int)e["amount"]! == 3) &&
            events.Any(e => (string?)e!["name"] == "healed" && (int)e["amount"]! == 2), "absorption and healing cues");
        game = Field(first: 1);
        var slower = Place(game, "B12", 0, 3);
        var faster = Place(game, "B12", 1, 3);
        var early = GameMatch.Predict(game.View(0))!;
        Pass(game);
        events = Pass(game);
        Check(!early.Fallen.Contains(slower.Id) && !early.Fallen.Contains(faster.Id) &&
            slower.CurrentHealth == 2 && faster.CurrentHealth == 2 && !events.Any(e => (bool?)e!["piercing"] == true),
            "both adepts survive their first combat while deployment is pending");
        Step(game, 0, RulesTests.Deploy((65, 1)));
        reveal = Step(game, 1, RulesTests.Deploy((68, 1)));
        Check(slower.Slot == null && faster.CurrentHealth == 2 && game.Phase == "actions" &&
            reveal.Any(e => (bool?)e!["piercing"] == true && (int)e["source"]! == faster.Id) &&
            !reveal.Any(e => (int?)e!["source"] == slower.Id),
            "initiative decides pre-round piercing order and a fallen adept cannot fire");
    }

    private static void DividedTides()
    {
        var absent = SkillField("BLUE");
        var unavailable = absent.Create(0, "PF1_B15", "hand");
        Check(absent.Submit(0, new() { ["t"] = "play_card", ["card"] = unavailable.Id }).Reason == "no_target",
            "other blue heroes cannot stand in for the envoy");
        var solo = Field();
        var envoy = solo.Entities[64];
        var tide = solo.Create(0, "PF1_B15", "hand");
        var plan = GameMatch.Predict(solo.View(0), tide.Id, choice: envoy.Id)!;
        Step(solo, 0, new() { ["t"] = "play_card", ["card"] = tide.Id });
        Check(Options(solo).SequenceEqual([envoy.Id]) &&
            solo.Submit(0, new() { ["t"] = "respond", ["chosen"] = 67 }).Reason == "invalid_choice",
            "the original alone enables the spell, the opposing envoy is excluded");
        var wave = Answer(solo, envoy.Id);
        Check(envoy.Zone == "p0:graveyard" && envoy.RespawnAt == null && !solo.HasHeroColor(0, "blue") &&
            !plan.Fallen.Contains(envoy.Id) && JsonNode.DeepEquals(wave[0], plan.BeforeCombat.Single(e =>
                (string?)e["name"] == "unit_removed")) &&
            !wave.Any(e => (string?)e!["name"] is "hero_died" or "unit_bounced") &&
            wave.Count(e => (bool?)e!["piercing"] == true && (int?)e["amount"] == 3) == 2,
            "removing the last blue hero still resolves the piercing wave without a return");

        var game = Field();
        var spell = game.Create(0, "PF1_B15", "hand");
        var cast = new JsonObject { ["t"] = "play_card", ["card"] = spell.Id };
        var one = game.Create(0, "PF1_HERO_MIRROR", "hand", new(1, new(3, 4, 0, 0)));
        var two = game.Create(0, "PF1_HERO_MIRROR", "hand", new(2, new(3, 4, 0, 0)));
        game.Move(one.Id, "board", 1);
        game.Move(two.Id, "board", 2);
        var blocker = Place(game, "R01", 1, 3);
        var shield = Place(game, "G07", 1, 4);
        int hand = game.Zones["p0:hand"].Count;
        var before = game.View(0);
        var forecast = GameMatch.Predict(before, spell.Id, choice: one.Id)!;
        Step(game, 0, cast);
        Check(Options(game).SequenceEqual([one.Id, two.Id, 64]) &&
            game.Submit(0, new() { ["t"] = "respond", ["chosen"] = 63 }).Reason == "invalid_choice",
            "choose one friendly copy or the original, excluding other friendly heroes");
        var preview = GameMatch.Predict(game.View(0), choice: one.Id)!;
        var result = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = one.Id });
        Check(one.Zone == "p0:graveyard" && one.RespawnAt == null && two.Slot == 2 &&
            game.Zones["p0:hand"].Count == hand - 1 && result[0]!["name"]!.ToString() == "unit_removed" &&
            !result.Any(e => (string?)e!["name"] == "hero_died"), "one removal, no death, return or draw");
        Check(blocker.Slot == null && shield.Damage == 0 && !shield.HasDivineShield &&
            game.Entities[66].Damage == 3 && game.Entities[66].ArmorLeft == 1 && game.Entities[67].Damage == 3 &&
            game.Entities[63].Damage == 0 && game.Entities[2].Damage == 0, "pierce all enemies but respect shields");
        var remaining = GameMatch.Predict(game.View(0))!;
        Check(preview.Fallen.Contains(blocker.Id) && !preview.Fallen.Contains(one.Id) &&
            preview.Fallen.Where(id => id != blocker.Id).ToHashSet().SetEquals(remaining.Fallen) &&
            preview.Attacks.SequenceEqual(remaining.Attacks) && preview.Attacks.SequenceEqual(forecast.Attacks),
            "planned and pending casts predict both spell and combat casualties");
    }
}
