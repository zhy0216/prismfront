namespace Prismfront;

public static partial class EffectsTests
{
    private static void HeroCards()
    {
        NeighborsAndFlanks();
        SiegeAndDuel();
        TauntAndDraw();
        AfterCombatGarden();
        SilenceAndDestroy();
        FrostAndFire();
    }

    private static void NeighborsAndFlanks()
    {
        var game = new GameMatch();
        var hero = Place(game, "HERO_RED", 0, 1);
        var ally = Place(game, "G03", 0, 2);
        Cast(game, "R17", hero.Id);
        Cast(game, "G18");
        var sprout = game.Entities[game.Slots[0][0]!.Value];
        Check(hero.Tags["atk"] == hero.Base["atk"] + 2 && hero.Tags["health"] == hero.Base["health"] + 1 &&
            ally.Tags["atk"] == ally.Base["atk"] && ally.Tags["health"] == ally.Base["health"] + 1 &&
            sprout.CardId == "PF1_BUD" && sprout.Tags["health"] == 3, "drum grows the hero, boughs grow even the new sprout");
        game.Effects.Expire(game, "end_of_round");
        Check(hero.Tags["atk"] == hero.Base["atk"] + 2 && sprout.Tags["health"] == 3, "both investments persist");
        game.Move(sprout.Id, "graveyard");

        var enemy = Place(game, "G04", 1, 6);
        Place(game, "R19", 0, 6);
        Check(enemy.Slot == 7, "push on entry");
        Cast(game, "R20", enemy.Id);
        Check(enemy.Slot == 6 && enemy.Damage == 1, "quick pull deals damage before displacement");
        var bird = Place(game, "R18", 0, 5);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "B16", bird.Id);
        Check(bird.Slot == 0 && hand.Count == before + 1, "move to the leftmost empty slot and draw");
        var line = GameMatch.Predict(game.View(0))!.Attacks.Single(l => l.Seat == 0 && l.Slot == 0);
        Check(line.Open && line.Direction == -1, "a leftward attack over the edge goes straight to the base");
    }

    private static void SiegeAndDuel()
    {
        var game = new GameMatch();
        var nexus = game.Entities[game.Players[1].BaseId];
        var enemy = Place(game, "G04", 1, 1);
        var leader = Place(game, "HERO_GREEN", 1, 2);
        Place(game, "R21", 0, 1);
        Place(game, "R21", 0, 2);
        game.Effects.Event(game, "combat_began");
        Check(enemy.Damage == 3 && leader.Damage == 0, "pre-combat bombardment hits only minions");
        var hunter = Place(game, "G19", 0, 3);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "G16", hunter.Id);
        Cast(game, "G11", hunter.Id, leader.Id);
        Check(hand.Count == before && hunter.ArmorLeft == 0, "the hero strikes back but grants no card");
        Cast(game, "G11", hunter.Id, enemy.Id);
        Check(hand.Count == before + 1 && hunter.Slot == null, "a lethal duel with a minion still draws a card");

        var siege = Place(game, "R06", 0, 4);
        var khan = Place(game, "HERO_RED", 0, 5);
        var minion = Place(game, "G13", 1, 6);
        minion.Damage = 1;
        Cast(game, "G11", siege.Id, minion.Id);
        Check(nexus.Damage == 1, "a duel triggers siege before normal combat");
        Cast(game, "R11", khan.Id, minion.Id);
        Check(minion.Slot == null && nexus.Damage == 2, "an adjacent hero also gets siege on a lethal duel");
        Cast(game, "R22", khan.Id);
        Check(khan.Tags["atk"] == khan.Base["atk"] + 2 && nexus.Damage == 3, "banner and battle growth stack");
        game.Move(khan.Id, "board", 7);
        var far = Place(game, "G02", 1, 7);
        Cast(game, "R09", khan.Id, far.Id);
        Check(nexus.Damage == 3 && far.Slot == null, "leaving the behemoth ends its hero siege bonus");
    }

    private static void TauntAndDraw()
    {
        var game = new GameMatch();
        var guard = Place(game, "G20", 0, 3);
        var keeper = Place(game, "G21", 0, 4);
        Cast(game, "B16", keeper.Id); // Leave both lanes open so only retaliation can hit the attackers.
        var left = Place(game, "G02", 1, 2);
        var right = Place(game, "G02", 1, 4);
        game.ResolveRound();
        Check(guard.Damage == left.Tags["atk"] + right.Tags["atk"] - 3 && guard.ArmorLeft == 0
            && left.Damage == 1 && right.Damage == 1, "armor absorbs once, taunt retaliates against each attacker");

        game = new GameMatch();
        var kite = Place(game, "B17", 0, 2);
        Cast(game, "G22", kite.Id);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "B18", kite.Id);
        Check(hand.Count == before + 1 && kite.ArmorLeft == 3, "both sources of armor stack");
        game.Effects.Expire(game, "end_of_round");
        Check(kite.ArmorLeft == 1 && kite.Flags.Contains("taunt"), "only the vines persist");
        for (int slot = 1; slot <= 3; slot++) Place(game, "G01", 1, slot);
        game.ResolveRound();
        Check(kite.Slot == null && hand.Count == before + 4, "a lethal volley still draws once per strike");
    }

    private static void AfterCombatGarden()
    {
        var game = new GameMatch();
        var spell = game.Create(0, "PF1_G25", "graveyard");
        Check(!game.Effects.HasTargets(game, spell.Id), "global growth needs a friendly unit");
        var sower = Place(game, "G24", 0, 1);
        var doe = Place(game, "G23", 0, 2);
        var far = Place(game, "G01", 0, 4);
        sower.Damage = 2;
        far.Damage = 1;
        Check(game.Effects.HasTargets(game, spell.Id), "the occupied row is a legal group target");
        game.Effects.Play(game, spell.Id);
        Check(game.PendingInput == null, "global growth needs no individual selection");
        var forecast = GameMatch.Predict(game.View(0))!;
        int total = sower.Tags["atk"] + doe.Tags["atk"] + far.Tags["atk"];
        Check(forecast.Summons.Count == 0 && forecast.BaseDamage[1] == total, "no premature sprout attack");
        game.ResolveRound();
        var bud = game.Entities[game.Slots[0][0]!.Value];
        Check(bud.CardId == "PF1_BUD" && bud.Tags["atk"] == 1 && bud.Tags["health"] == 2
            && game.Entities[game.Players[1].BaseId].Damage == total, "the new sprout misses combat and earlier buffs");
        Check(sower.Damage == 0 && far.Damage == 1 && far.Tags["atk"] == far.Base["atk"] + 1 && far.Tags["health"] == far.Base["health"] + 1,
            "adjacent healing and persistent global growth");
        game.ResolveRound();
        Check(game.Entities[game.Players[1].BaseId].Damage == 2 * total + 1 && game.Slots[0][3] != null,
            "the first sprout attacks in the next combat, then another grows");
    }

    private static void SilenceAndDestroy()
    {
        var game = new GameMatch();
        Place(game, "HERO_VOID", 0, 8);
        var guards = Enumerable.Range(1, 5).Select(slot => Place(game, "G20", 1, slot)).ToArray();
        Place(game, "B19", 0, 1);
        Check(guards[0].Flags.Contains("silenced") && !guards[0].Flags.Contains("taunt"), "strip opposing taunt");
        var friendly = Place(game, "G20", 0, 2);
        friendly.BaseFlags.Add("silenced");
        game.Effects.Refresh(game);
        Cast(game, "B21", guards[2].Id);
        Check(guards.Skip(1).Take(3).All(g => g.Flags.Contains("silenced")) && guards[4].Flags.Contains("taunt"),
            "silence covers only the target and its two neighbors");
        var wipe = game.Create(0, "PF1_B20", "hand");
        var options = GameMatch.SpellPrompt(game.View(0), wipe.Id)!;
        Check((string)options["kind"]! == "group" && options["options"]!.AsArray()
            .Select(id => (int)id!).SequenceEqual(guards.Take(4).Select(g => g.Id)),
            "the group prompt highlights precisely the silenced enemies");
        var preview = GameMatch.Predict(game.View(0), wipe.Id)!;
        Cast(game, "B20");
        Check(guards.Take(4).All(g => g.Slot == null && preview.Fallen.Contains(g.Id)) &&
            guards[4].Slot != null && friendly.Slot != null && !game.Effects.HasTargets(game, wipe.Id),
            "selective wipe spares allies and unsilenced enemies and needs a legal target");
    }

    private static void FrostAndFire()
    {
        var game = new GameMatch();
        var nexus = game.Entities[game.Players[1].BaseId];
        var line = Enumerable.Range(1, 5).Select(slot => Place(game, "G04", 1, slot)).ToArray();
        Place(game, "B22", 0, 1);
        Place(game, "B23", 0, 2);
        Place(game, "B23", 0, 5);
        Cast(game, "B24", line[2].Id);
        Check(line.Take(4).All(e => e.Flags.Contains("stunned")) && !line[4].Flags.Contains("stunned"),
            "entry frost and the three-slot spell combine");
        game.Effects.Event(game, "combat_began");
        Check(line[1].Damage == 4 && line[4].Damage == 0, "the warden needs a stunned enemy");
        Cast(game, "R25", line[4].Id);
        Check(line[4].Damage == 3 && nexus.Damage == 0, "the first hit cannot prime its own bonus");
        Cast(game, "R25", line[4].Id);
        Check(line[4].Damage == 6 && nexus.Damage == 2, "the next brand recognizes an existing wound");
        var small = Place(game, "G01", 1, 7);
        Cast(game, "B25", small.Id);
        Cast(game, "R25", small.Id);
        Check(small.Slot == null && nexus.Damage == 4, "frostfire bonus survives a lethal first hit");
        Cast(game, "R25", line[1].Id);
        Check(line[1].Slot == null && nexus.Damage == 6, "wound plus stun grants just one bonus, even on lethal");
        game.Effects.Expire(game, "end_of_combat");
        Check(line.All(e => !e.Flags.Contains("stunned")), "frost wears off after combat");
        var oracle = Place(game, "HERO_SUN", 0, 7);
        Place(game, "R23", 0, 6);
        Check(nexus.Damage == 6 && oracle.Tags["atk"] == oracle.Base["atk"] + 1, "raven grows an adjacent hero");
        Place(game, "R24", 0, 8);
        nexus.Damage = nexus.Tags["health"] - 1;
        var forecast = GameMatch.Predict(game.View(0))!;
        game.ResolveRound();
        Check(game.Winner is 0 && forecast.BaseDamage[1] == 1 && forecast.Attacks.Count == 0,
            "pre-combat lethal prevents the strike wave in the forecast and the match");
    }
}
