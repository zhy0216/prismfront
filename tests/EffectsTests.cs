using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>PF1 script regression cases. Played cards come from the production bundle.</summary>
public static partial class EffectsTests
{
    public static void Run()
    {
        MatchesKeepChoicesAndStatsSeparate();
        SwapUsesTwoDistinctTargets();
        SpellsUseTheirActualTargetDomains();
        ShieldIsConsumedOncePerHit();
        PlacementEffectsResolveOnce();
        ReplaceOnFullRow();
        DamageAndDisplacementRespectPosition();
        AurasAndEnchantmentsAreRecomputed();
        StrikesUseOneCombatSnapshot();
        DrawAndGrowthUseTheirDeclaredTiming();
        SurvivingCombatants();
        DiagonalAttackCanBeSilenced();
        Breakthrough();
        HeroCards();
        HeroSkills();
        Alliance();
        Rising();
        HuntAndInitiative();
        MirrorAndRecruitment();
        MirrorCopies();
        Synergy();
        RapidDeployment();
        Roots();
        CompoundSkillChoices();
        TempestLightning();
        GreyRoad();
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException($"PF1 script failure: {reason}");
    }

    private static Entity Place(GameMatch game, string code, int side, int index, int? direction = null)
    {
        var unit = game.Create(side, $"PF1_{code}", "hand");
        if (direction is int aim) unit.BaseStats = unit.BaseStats with { Direction = aim };
        Check(game.Move(unit.Id, "board", index), $"fixture {code} at {side}/{index}");
        game.Effects.RefreshStats();
        game.Effects.Play(unit.Id);
        return unit;
    }

    private static int[] Options(GameMatch game) =>
        game.PendingInput!["options"]!.AsArray().Select(n => n!.GetValue<int>()).ToArray();

    private static void Cast(GameMatch game, string code, params int[] choices)
    {
        var spell = game.Create(0, $"PF1_{code}", "graveyard");
        Check(game.Effects.HasTargets(spell.Id), $"{code} should have legal targets");
        game.Effects.Play(spell.Id);
        foreach (var choice in choices)
        {
            Check(game.PendingInput != null && Options(game).Contains(choice), $"invalid {code} target {choice}");
            game.Effects.Respond(choice);
        }
        Check(game.PendingInput == null, $"unresolved {code}");
    }

    private static void MatchesKeepChoicesAndStatsSeparate()
    {
        // The same script can be waiting for different choices in two matches.
        var first = new GameMatch();
        var second = new GameMatch();
        Place(first, "G03", 1, 0);
        Place(second, "G03", 1, 2);
        first.Effects.Play(first.Create(0, "PF1_B53", "graveyard").Id);
        second.Effects.Play(second.Create(0, "PF1_B53", "graveyard").Id);
        first.Effects.Respond("pages");
        Check(second.PendingInput != null && second.Zones["p0:hand"].Count == 5, "choice belongs to its own match");
        second.Players[0].Crystals = 0;
        second.Effects.Respond("time");
        Check(first.Zones["p0:hand"].Count == 7 && second.Zones["p0:hand"].Count == 5 &&
            second.Players[0].Crystals == 4, "branches resolve independently");

        // An innate flag removed by silence must stay gone in public planning copies.
        var guard = Place(first, "G01", 1, 2);
        Cast(first, "B03", guard.Id);
        var preview = new GameMatch(first.View(0));
        var copy = preview.Entities[guard.Id];
        Check(copy.IsSilenced && !copy.HasTaunt, "a preview preserves silence over printed taunt");
        Check(Place(second, "G01", 1, 0).HasTaunt, "silence cannot mutate another copy of the card");
    }

    private static void SwapUsesTwoDistinctTargets()
    {
        var game = new GameMatch();
        var a = Place(game, "G01", 0, 0);
        var spell = game.Create(0, "PF1_B01", "graveyard");
        Check(!game.Effects.HasTargets(spell.Id), "swap needs two allies");
        var b = Place(game, "HERO_BLUE", 0, 4);
        var order = b.PlayOrder;
        Place(game, "G02", 1, 1);
        game.EventLog.Clear();

        game.Effects.Play(spell.Id);
        Check(Options(game).SequenceEqual([a.Id, b.Id]), "swap friendly targets");
        game.Effects.Respond(a.Id);
        Check(Options(game).SequenceEqual([b.Id]) && game.EventLog.Count == 0, "swap suspends");
        game.Effects.Respond(b.Id);
        Check(a.Slot == 4 && b.Slot == 0 && b.PlayOrder == order, "swap preserves play order");
        Check(game.Slots[0][4] == a.Id && game.Slots[0][0] == b.Id, "swap updates both slots");
        Check(game.EventLog.Count(e => (string?)e?["name"] == "unit_moved") == 2 &&
            b.PassiveCooldown == 0 && game.Slots[0].Count(s => s != null) == 2,
            "a swap fills both slots and does not spend the afterimage trigger");
    }

    private static void SpellsUseTheirActualTargetDomains()
    {
        var game = new GameMatch();
        var spell = game.Create(0, "PF1_R07", "graveyard");
        var ally = Place(game, "G04", 0, 1);
        var enemy = Place(game, "HERO_GREEN", 1, 3);
        Check(!game.Effects.HasTargets(spell.Id), "hero training cannot be used on a minion or enemy hero");
        var hero = Place(game, "HERO_RED", 0, 4);
        game.Effects.Play(spell.Id);
        Check(Options(game).SequenceEqual([hero.Id]), "R07 only offers friendly heroes");
        game.Effects.Respond(hero.Id);
        Check(hero.Attack == hero.BaseStats.Attack + 2 && hero.ArmorLeft == 1, "stance grants temporary attack and armor");
        game.Effects.Expire("end_of_round");
        Check(hero.Attack == hero.BaseStats.Attack && hero.ArmorLeft == 0, "stance expires");
        Cast(game, "R17", hero.Id);
        Cast(game, "R54", hero.Id, enemy.Id);
        Check(enemy.Slot == null && hero.Damage == 1 && hero.Attack == hero.BaseStats.Attack + 3,
            "an empowered hero absorbs two damage in a duel and earns growth");
        var fragile = Place(game, "R01", 1, 2);
        var rival = Place(game, "HERO_BLUE", 1, 3);
        var stag = Place(game, "G04", 1, 6);
        Cast(game, "B09");
        Check(fragile.Slot == null && rival.Damage == 3 && stag.Damage == 3,
            "Frostglass Storm deals three damage to enemy heroes and minions alike");
        Check(ally.Damage == 0 && hero.Damage == 1 && game.Entities[1].Damage == 0 && game.Entities[2].Damage == 0,
            "Frostglass Storm skips friendly units and bases");
    }

    private static void ShieldIsConsumedOncePerHit()
    {
        var game = new GameMatch();
        var shield = Place(game, "G07", 1, 0);
        var other = Place(game, "G07", 1, 1);
        var attacker = Place(game, "G02", 0, 0);
        game.Effects.ResolveStrikes([new(attacker.Id, shield.Id, 1), new(attacker.Id, shield.Id, 1)]);
        game.Effects.RefreshStats();
        Check(shield.Damage == 1 && !shield.HasDivineShield, "shield cannot reappear");
        Check(game.EventLog.Count(e => (string?)e!["name"] == "shield_broken") == 1, "one shield break cue");
        Cast(game, "B09");
        Check(shield.Slot == null && other.Damage == 0, "area hits check shields separately");
        var fresh = Place(game, "G07", 1, 0);
        Cast(game, "B05", fresh.Id);
        Check(fresh.Slot == null && fresh.Damage == 2, "direct destruction ignores shield");
    }

    private static void PlacementEffectsResolveOnce()
    {
        var game = new GameMatch();
        var enemy = Place(game, "G06", 1, 1);
        var brute = Place(game, "R03", 0, 1);
        Check(brute.Attack == brute.BaseStats.Attack && enemy.Damage == 2 && brute.Damage == 0,
            "entry damage hits the opposing unit without triggering retaliation");
        Place(game, "R03", 0, 6);
        Check(game.Entities[game.Players[1].BaseId].Damage == 0 && game.PendingInput == null,
            "an empty opposite slot never redirects entry damage to the base");

        var hero = Place(game, "HERO_RED", 0, 3);
        brute.Damage = 1;
        hero.Damage = 3;
        var healer = Place(game, "G02", 0, 2);
        Check(brute.Damage == 0 && hero.Damage == 1 && enemy.Damage == 2,
            "heal both neighbors, capped by missing health");
        var other = Place(game, "G01", 0, 5);
        var stag = Place(game, "G04", 0, 4);
        Check(stag.Attack == 4 && hero.Attack == hero.BaseStats.Attack && hero.Enchantments.Count == 0
            && other.Attack == other.BaseStats.Attack + 1 && other.MaxHealth == other.BaseStats.Health + 1 &&
            healer.Enchantments.Count == 0, "stag reinforces neighboring minions only");
        Cast(game, "B01", brute.Id, other.Id);
        game.Effects.Expire("end_of_round");
        Check(other.MaxHealth == other.BaseStats.Health + 1 && hero.Damage == 1 && brute.Attack == brute.BaseStats.Attack,
            "moving away keeps the enchantment and moving in does not grant it");
    }

    private static void ReplaceOnFullRow()
    {
        var game = SkillField("GREEN");
        var guard = Place(game, "G07", 0, 0);
        for (int i = 1; i < 8; i++)
            if (game.Slots[0][i] == null) Place(game, "BUD", 0, i);
        var squirrel = game.Create(0, "PF1_G58", "hand");
        game.EventLog.Clear();
        var offer = game.Legal(0)["playCard"]!.AsArray().Single(p => (int)p!["card"]! == squirrel.Id)!;
        Check(guard.HasDivineShield && (bool)offer["legal"]! && (int)offer["intent"]!["slot"]! == 0 &&
            !game.Effects.HasTargets(game.Create(0, "PF1_G18", "hand").Id),
            "a full row allows the minion but blocks a spell that only summons");
        var events = Step(game, 0, offer["intent"]!.AsObject());
        Check(guard.Zone == "p0:graveyard" && squirrel.Slot == 0 && game.Zones["p0:board"].Count == 9 &&
            events.Count(e => (string?)e!["name"] == "unit_summoned") == 1 &&
            events.All(e => (string?)e!["name"] is not ("shield_broken" or "damaged")) && game.PendingInput == null,
            "replacement bypasses shields and the extra summon cannot displace a second minion");
    }

    private static void DamageAndDisplacementRespectPosition()
    {
        var game = new GameMatch();
        var enemy = Place(game, "G03", 1, 6);
        var hero = Place(game, "HERO_LIONESS", 0, 6);
        Cast(game, "R67", hero.Id);
        Check(hero.Attack == hero.BaseStats.Attack + 1 && enemy.Damage == 0 && enemy.Slot == 5,
            "a hero grows and pulls its own blocker");
        game.Move(hero.Id, "board", 4);
        Place(game, "G02", 1, 6);
        Cast(game, "B04", enemy.Id);
        Check(enemy.Slot == 5 && enemy.IsStunned, "occupied destination blocks only movement");
        var rival = Place(game, "G01", 0, 6);
        var kite = Place(game, "B17", 1, 2);
        kite.BaseStats = kite.BaseStats with { Attack = 0 };
        game.Effects.RefreshStats();
        var duel = game.Create(1, "PF1_G11", "graveyard");
        game.Effects.Play(duel.Id);
        Check(!Options(game).Contains(enemy.Id) && !Options(game).Contains(kite.Id),
            "stunned and zero-attack units cannot start a duel");
        game.Effects.Respond(Options(game).First());
        game.Effects.Respond(rival.Id);
        game.Effects.Expire("end_of_combat");
        Check(!enemy.IsStunned, "stun lasts one combat");
        var hand = game.Zones["p0:hand"].Count;
        game.Players[0].Crystals = 2;
        Cast(game, "B08", enemy.Id);
        Check(enemy.Slot == 4 && game.Zones["p0:hand"].Count == hand + 1 && game.Players[0].Crystals == 3,
            "pull spell moves the target, draws and restores a crystal");
        var apprentice = Place(game, "B06", 0, 5);
        Check(Options(game).Contains(apprentice.Id), "the apprentice can still move itself");
        game.Effects.Respond(apprentice.Id);
        Check(apprentice.Cost == 2 && apprentice.Slot == 0 && apprentice.MaxHealth == 2, "warp into first empty slot");
    }

    private static void AurasAndEnchantmentsAreRecomputed()
    {
        var game = new GameMatch();
        var unit = Place(game, "G03", 0, 2);
        Place(game, "G09", 0, 1);
        Place(game, "G09", 0, 3);
        var far = Place(game, "G01", 0, 6);
        Cast(game, "G10", unit.Id);
        game.Effects.RefreshStats();
        Check(unit.Attack == unit.BaseStats.Attack + 4 && unit.MaxHealth == unit.BaseStats.Health + 2,
            "stacking and idempotent refresh");
        Cast(game, "B01", unit.Id, far.Id);
        Check(unit.Attack == unit.BaseStats.Attack + 2 && far.Attack == far.BaseStats.Attack + 2,
            "moved unit loses only aura");
        unit.Damage = 3;
        var hand = game.Zones["p0:hand"].Count;
        Cast(game, "G12", unit.Id);
        Check(unit.Damage == 0 && unit.MaxHealth == unit.BaseStats.Health + 4 &&
            unit.Attack == unit.BaseStats.Attack + 4 && game.Zones["p0:hand"].Count == hand,
            "healing is capped and minion growth is permanent");
        var enemy = Place(game, "G02", 1, 1);
        var elder = Place(game, "G09", 1, 2);
        Check(enemy.Attack == 4, "enemy aura active");
        Cast(game, "B03", elder.Id);
        Check(enemy.Attack == 3 && game.Zones["p0:hand"].Count == hand + 1, "silence removes aura");
    }

    private static void StrikesUseOneCombatSnapshot()
    {
        var game = new GameMatch();
        var thorns = Place(game, "G06", 1, 0);
        var attacker = Place(game, "G04", 0, 0);
        attacker.Damage = attacker.MaxHealth - 4;
        Cast(game, "G11", attacker.Id, thorns.Id);
        Check(thorns.Slot == null && attacker.Slot == null, "lethal immediate strike still triggers retaliation");
        Check(game.EventLog.TakeLast(4).Select(e => (string?)e!["name"])
            .SequenceEqual(["unit_died", "damaged", "unit_died", "duel_ended"]), "thorns and deaths resolve before a duel ends");
        var left = Place(game, "G02", 1, 0);
        var right = Place(game, "G03", 1, 2);
        var hunter = Place(game, "G19", 0, 0);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        var enemyBase = game.Entities[game.Players[1].BaseId];
        var hero = Place(game, "HERO_RED", 1, 1);
        game.Effects.ResolveStrikes([new(hunter.Id, right.Id, 1), new(hunter.Id, hero.Id, 1), new(hunter.Id, enemyBase.Id, 1)]);
        Check(hand.Count == before + 1 && enemyBase.Damage == 1, "the hunter draws only against minions");
        var guard = Place(game, "G06", 1, 3);
        game.Effects.ResolveStrikes([new(hunter.Id, guard.Id, 1), new(left.Id, game.Players[0].BaseId, game.Rules.BaseHp)]);
        Check(game.Winner is 1 && hunter.Damage == 0 && hand.Count == before + 1, "no reactions after game over");
    }

    private static void DrawAndGrowthUseTheirDeclaredTiming()
    {
        var game = new GameMatch();
        var hand = game.Zones["p0:hand"];
        var before = hand.Count;
        Cast(game, "B02");
        Place(game, "B07", 0, 0);
        Place(game, "B17", 0, 2);
        var bloom = Place(game, "G08", 0, 3);
        Check(hand.Count == before + 3 && bloom.Attack == 3, "play draws only");
        game.Effects.TriggerEvent("combat_ended");
        game.Effects.TriggerEvent("combat_ended");
        Check(hand.Count == before + 3 && bloom.Attack == 5 && bloom.MaxHealth == 7,
            "growth repeats after combat, entry draws do not");
    }

    private static void SurvivingCombatants()
    {
        var game = new GameMatch();
        var attacker = Place(game, "G08", 0, 2);
        var defender = Place(game, "G08", 1, 4);
        var bystander = Place(game, "G08", 0, 0);
        game.EventLog.Clear();
        Cast(game, "G11", attacker.Id, defender.Id);
        Check(attacker.Attack == 4 && defender.Attack == 4 && attacker.CurrentHealth == 3 &&
            defender.CurrentHealth == 3 && bystander.Attack == 3 && game.Round == 1,
            "a duel immediately grows both surviving fighters and no bystander");
        var duel = BattleTimeline.Plan(game.EventLog);
        Check(duel.AfterCombatAt >= duel.Beats.Where(b => b.Kind == "damaged").Max(b => b.End) &&
            duel.Beats.Count(b => b.Kind == "buffed" && b.Begin >= duel.AfterCombatAt) == 2,
            "duel damage is shown before the survivors grow");

        var thorns = Place(game, "G06", 1, 1);
        bystander.Damage = 2;
        game.EventLog.Clear();
        Cast(game, "G11", bystander.Id, thorns.Id);
        Check(bystander.Slot == null && !game.EventLog.Any(e => (string?)e!["name"] == "buffed"),
            "lethal retaliation prevents a post-combat trigger");
        Cast(game, "G11", attacker.Id, defender.Id);
        Check(attacker.Slot == null && defender.Slot == null, "simultaneous lethal hits cannot be undone by growth");

        game = new GameMatch();
        Step(game, 0, RulesTests.Deploy((63, 0), (64, 1)));
        Step(game, 1, RulesTests.Deploy((66, 0), (67, 1)));
        var survivor = Place(game, "G08", 0, 3);
        var muted = Place(game, "G08", 1, 3);
        muted.BaseFlags.Add(UnitFlag.Silenced);
        Place(game, "B51", 0, 5);
        game.Effects.RefreshStats();
        Pass(game);
        var events = Pass(game);
        var names = events.Select(e => (string)e!["name"]!).ToList();
        int combat = names.IndexOf("combat_ended"), round = names.IndexOf("round_began");
        Check(combat > names.LastIndexOf("hero_died") && names.IndexOf("buffed") > combat &&
            names.IndexOf("buffed") < names.IndexOf("round_ended") &&
            names.IndexOf("card_drawn") > combat && names.IndexOf("card_drawn") < round &&
            survivor.Attack == 4 && muted.Attack == 3, "growth and extra draw resolve before the next round");
        var timeline = BattleTimeline.Plan(events);
        float nextRound = timeline.Beats.Single(b => b.Kind == "round_began").Begin;
        var draws = timeline.Beats.Where(b => b.Kind == "card_drawn").ToArray();
        Check(timeline.AfterCombatAt >= timeline.Beats.Where(b => b.Kind is "struck" or "hero_died").Max(b => b.End) &&
            timeline.Beats.Single(b => b.Kind == "buffed" && b.Id == survivor.Id).End <= nextRound &&
            draws.Length == 5 && draws[0].Begin >= timeline.AfterCombatAt && draws[0].End <= nextRound &&
            draws.Skip(1).All(b => b.Begin >= nextRound), "post-combat effects finish before the new hand and round");
        Step(game, 0, RulesTests.Deploy((65, 2)));
        Step(game, 1, RulesTests.Deploy((68, 2)));
        Check(survivor.Attack == 4 && muted.Attack == 3, "the pre-round window cannot repeat combat triggers");
    }

    private static void DiagonalAttackCanBeSilenced()
    {
        var game = new GameMatch();
        Place(game, "G03", 0, 2);
        Place(game, "G03", 1, 2);
        var unit = Place(game, "G03", 1, 1, direction: 1);
        Check(unit.Direction == 1, "printed diagonal direction");
        Cast(game, "B03", unit.Id);
        Check(unit.IsSilenced && unit.Direction == 0, "silence resets direction");
        var other = Place(game, "G03", 0, 1, direction: 1);
        Check(other.Direction == 1, "right direction");
    }
}
