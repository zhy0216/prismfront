using System.Text.Json.Nodes;

namespace Prismfront;

/// <summary>PF1 script regression cases. Played cards come from the production bundle.</summary>
public static partial class EffectsTests
{
    public static void Run()
    {
        SwapUsesTwoDistinctTargets();
        SpellsUseTheirActualTargetDomains();
        ShieldIsConsumedOncePerHit();
        PlacementEffectsResolveOnce();
        DamageAndDisplacementRespectPosition();
        AurasAndEnchantmentsAreRecomputed();
        StrikesUseOneCombatSnapshot();
        DrawAndGrowthUseTheirDeclaredTiming();
        DiagonalAttackCanBeSilenced();
        Breakthrough();
        HeroCards();
        HeroSkills();
        Alliance();
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException($"PF1 script failure: {reason}");
    }

    private static Entity Place(GameMatch game, string code, int side, int index)
    {
        var unit = game.Create(side, $"PF1_{code}", "hand");
        Check(game.Move(unit.Id, "board", index), $"fixture {code} at {side}/{index}");
        game.Effects.Refresh(game);
        game.Effects.Play(game, unit.Id);
        return unit;
    }

    private static int[] Options(GameMatch game) =>
        game.PendingInput!["options"]!.AsArray().Select(n => n!.GetValue<int>()).ToArray();

    private static void Cast(GameMatch game, string code, params int[] choices)
    {
        var spell = game.Create(0, $"PF1_{code}", "graveyard");
        Check(game.Effects.HasTargets(game, spell.Id), $"{code} should have legal targets");
        game.Effects.Play(game, spell.Id);
        foreach (var choice in choices)
        {
            Check(game.PendingInput != null && Options(game).Contains(choice), $"invalid {code} target {choice}");
            game.Effects.Respond(game, choice);
        }
        Check(game.PendingInput == null, $"unresolved {code}");
    }

    private static void SwapUsesTwoDistinctTargets()
    {
        var game = new GameMatch();
        var a = Place(game, "G01", 0, 0);
        var spell = game.Create(0, "PF1_B01", "graveyard");
        Check(!game.Effects.HasTargets(game, spell.Id), "swap needs two allies");
        var b = Place(game, "HERO_BLUE", 0, 4);
        var order = b.PlayOrder;
        Place(game, "G02", 1, 1);
        game.EventLog.Clear();

        game.Effects.Play(game, spell.Id);
        Check(Options(game).SequenceEqual([a.Id, b.Id]), "swap friendly targets");
        game.Effects.Respond(game, a.Id);
        Check(Options(game).SequenceEqual([b.Id]) && game.EventLog.Count == 0, "swap suspends");
        game.Effects.Respond(game, b.Id);
        Check(a.Slot == 4 && b.Slot == 0 && b.PlayOrder == order, "swap preserves play order");
        Check(game.Slots[0][4] == a.Id && game.Slots[0][0] == b.Id, "swap updates both slots");
        Check(game.EventLog.Count(e => (string?)e?["name"] == "unit_moved") == 2 &&
            a.ArmorLeft == 1 && b.ArmorLeft == 1, "swap moves and protects both allies exactly once");
    }

    private static void SpellsUseTheirActualTargetDomains()
    {
        var game = new GameMatch();
        var spell = game.Create(0, "PF1_R07", "graveyard");
        var enemyBase = game.Entities[game.Players[1].BaseId];
        Check(!game.Effects.HasTargets(game, spell.Id), "unit-only spell on empty board");
        var ally = Place(game, "G04", 0, 1);
        var enemy = Place(game, "HERO_GREEN", 1, 3);
        game.Effects.Play(game, spell.Id);
        Check(Options(game).SequenceEqual([ally.Id, enemy.Id]), "R07 includes heroes but excludes bases");
        game.Effects.Respond(game, ally.Id);
        Cast(game, "R08", enemyBase.Id);
        Cast(game, "R09", enemyBase.Id);
        Check(ally.Damage == 3 && enemyBase.Damage == 10, "damage spell amounts");
        var fragile = Place(game, "R01", 1, 2);
        Cast(game, "R11");
        Check(fragile.Slot == null && enemy.Damage == 2 && ally.Damage == 3 && enemyBase.Damage == 10,
            "all-enemy hit freezes targets and skips bases");
    }

    private static void ShieldIsConsumedOncePerHit()
    {
        var game = new GameMatch();
        var shield = Place(game, "G07", 1, 0);
        var other = Place(game, "G07", 1, 1);
        var attacker = Place(game, "G02", 0, 0);
        game.Effects.Strikes(game, [new(attacker.Id, shield.Id, 1), new(attacker.Id, shield.Id, 1)]);
        game.Effects.Refresh(game);
        Check(shield.Damage == 1 && !shield.Flags.Contains("divine_shield"), "shield cannot reappear");
        Check(game.EventLog.Count(e => (string?)e!["name"] == "shield_broken") == 1, "one shield break cue");
        Cast(game, "R11");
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
        Check(brute.Tags["atk"] == 4 && enemy.Damage == 2 && brute.Damage == 0,
            "entry damage hits the opposing unit without triggering retaliation");
        Place(game, "R03", 0, 8);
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
        Check(stag.Tags["atk"] == 4 && hero.Tags["atk"] == 6 && hero.Tags["health"] == 5
            && other.Tags["atk"] == 3 && other.Tags["health"] == 3 && healer.Tags["atk"] == 4 &&
            healer.Enchantments.Count == 0, "the distant healer has only the khan's cheap minion aura");
        Cast(game, "B01", brute.Id, hero.Id);
        game.Effects.Expire(game, "end_of_round");
        Check(hero.Tags["health"] == 5 && hero.Damage == 1 && brute.Tags["atk"] == 4,
            "moving away keeps the enchantment and moving in does not grant it");
    }

    private static void DamageAndDisplacementRespectPosition()
    {
        var game = new GameMatch();
        var enemy = Place(game, "G05", 1, 6);
        Cast(game, "R10", enemy.Id);
        Check(enemy.Damage == 2 && enemy.Slot == 7, "damage before push");
        Place(game, "G02", 1, 8);
        Cast(game, "B04", enemy.Id);
        Check(enemy.Slot == 7 && enemy.Flags.Contains("stunned"), "occupied destination blocks only movement");
        var rival = Place(game, "G01", 0, 8);
        var kite = Place(game, "B17", 1, 2);
        kite.Base["atk"] = 0;
        game.Effects.Refresh(game);
        var duel = game.Create(1, "PF1_G11", "graveyard");
        game.Effects.Play(game, duel.Id);
        Check(!Options(game).Contains(enemy.Id) && !Options(game).Contains(kite.Id),
            "stunned and zero-attack units cannot start a duel");
        game.Effects.Respond(game, Options(game).First());
        game.Effects.Respond(game, rival.Id);
        game.Effects.Expire(game, "end_of_combat");
        Check(!enemy.Flags.Contains("stunned"), "stun lasts one combat");
        Place(game, "B08", 0, 7);
        Check(enemy.Slot == 6, "pull the opposing unit");
        var hand = game.Zones["p0:hand"].Count;
        Place(game, "B09", 0, 6);
        Check(enemy.Flags.Contains("stunned") && game.Zones["p0:hand"].Count == hand + 1, "stun and draw");
        var apprentice = Place(game, "B06", 0, 5);
        Check(apprentice.Tags["cost"] == 1 && apprentice.Slot == 0, "warp into first empty slot");
    }

    private static void AurasAndEnchantmentsAreRecomputed()
    {
        var game = new GameMatch();
        var unit = Place(game, "G03", 0, 2);
        Place(game, "G09", 0, 1);
        Place(game, "G09", 0, 3);
        var far = Place(game, "G01", 0, 8);
        Cast(game, "G10", unit.Id);
        game.Effects.Refresh(game);
        Check(unit.Tags["atk"] == 8 && unit.Tags["health"] == 6, "stacking and idempotent refresh");
        Cast(game, "B01", unit.Id, far.Id);
        Check(unit.Tags["atk"] == 6 && far.Tags["atk"] == 4, "moved unit loses only aura");
        unit.Damage = 5;
        var hand = game.Zones["p0:hand"].Count;
        Cast(game, "G12", unit.Id);
        Check(unit.Damage == 0 && unit.Tags["health"] == 8 && game.Zones["p0:hand"].Count == hand + 1,
            "healing is capped, then max health grows and a card is drawn");
        var enemy = Place(game, "G02", 1, 1);
        var elder = Place(game, "G09", 1, 2);
        Check(enemy.Tags["atk"] == 4, "enemy aura active");
        Cast(game, "B03", elder.Id);
        Check(enemy.Tags["atk"] == 3 && game.Zones["p0:hand"].Count == hand + 2, "silence removes aura");
    }

    private static void StrikesUseOneCombatSnapshot()
    {
        var game = new GameMatch();
        var thorns = Place(game, "G06", 1, 0);
        var attacker = Place(game, "R02", 0, 0);
        Cast(game, "G11", attacker.Id, thorns.Id);
        Check(thorns.Slot == null && attacker.Slot == null, "lethal immediate strike still triggers retaliation");
        Check(game.EventLog.TakeLast(3).Select(e => (string?)e!["name"])
            .SequenceEqual(["unit_died", "damaged", "unit_died"]), "legacy thorns event timing");
        var axe = Place(game, "R05", 0, 1);
        var left = Place(game, "G02", 1, 0);
        var center = Place(game, "G01", 1, 1);
        var right = Place(game, "G03", 1, 2);
        game.Effects.Strikes(game, [new(axe.Id, center.Id, 3), new(center.Id, axe.Id, 2)]);
        Check(axe.Tags["health"] == 2 && axe.Slot == null && center.Slot == null && left.Damage == 1 && right.Damage == 1,
            "cleave uses the original neighboring slots even on lethal trades");
        var siege = Place(game, "R06", 0, 0);
        var enemyBase = game.Entities[game.Players[1].BaseId];
        var hero = Place(game, "HERO_RED", 1, 1);
        game.Effects.Strikes(game, [new(siege.Id, right.Id, 1), new(siege.Id, hero.Id, 1), new(siege.Id, enemyBase.Id, 1)]);
        Check(enemyBase.Damage == 2, "siege bonus applies only against minions");
        var guard = Place(game, "G06", 1, 3);
        game.Effects.Strikes(game, [new(siege.Id, guard.Id, 1), new(left.Id, game.Players[0].BaseId, (int)game.Rules["baseHp"]!)]);
        Check(game.Winner is 1 && siege.Damage == 0 && enemyBase.Damage == 2, "no reactions after game over");
    }

    private static void DrawAndGrowthUseTheirDeclaredTiming()
    {
        var game = new GameMatch();
        var hand = game.Zones["p0:hand"];
        var before = hand.Count;
        Cast(game, "B02");
        Place(game, "B07", 0, 0);
        Place(game, "B10", 0, 2);
        var bloom = Place(game, "G08", 0, 3);
        Check(hand.Count == before + 3 && bloom.Tags["atk"] == 3, "play draws only");
        game.Effects.Event(game, "combat_ended");
        game.Effects.Event(game, "combat_ended");
        Check(hand.Count == before + 5 && bloom.Tags["atk"] == 5 && bloom.Tags["health"] == 7,
            "draw and growth repeat after combat");
    }

    private static void DiagonalAttackCanBeSilenced()
    {
        var game = new GameMatch();
        var unit = Place(game, "R04", 1, 1);
        Check((int)game.PendingInput!["player"]! == 1 && (string?)game.PendingInput["kind"] == "choose_one",
            "direction chosen by controller");
        game.Effects.Respond(game, "left");
        Check(unit.Tags["direction"] == -1, "left direction");
        Cast(game, "B03", unit.Id);
        Check(unit.Flags.Contains("silenced") && unit.Tags["direction"] == 0, "silence resets direction");
        var other = Place(game, "R04", 0, 1);
        game.Effects.Respond(game, "right");
        Check(other.Tags["direction"] == 1, "right direction");
    }
}
