using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void HeroCards()
    {
        NeighborsAndFlanks();
        ReturnCurrent();
        BouncedHero();
        RiftProvost();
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
        Check(hero.Attack == hero.BaseStats.Attack + 2 && hero.MaxHealth == hero.BaseStats.Health + 1 &&
            ally.Attack == ally.BaseStats.Attack && ally.MaxHealth == ally.BaseStats.Health + 1 &&
            sprout.CardId == "PF1_BUD" && sprout.MaxHealth == 3, "drum grows the hero, boughs grow even the new sprout");
        game.Effects.Expire("end_of_round");
        Check(hero.Attack == hero.BaseStats.Attack + 2 && sprout.MaxHealth == 3, "both investments persist");
        game.Move(sprout.Id, "graveyard");

        var enemy = Place(game, "G04", 1, 6);
        Place(game, "R19", 0, 6);
        Check(enemy.Slot == 7, "push on entry");
        Cast(game, "R20", enemy.Id);
        Check(enemy.Slot == 6 && enemy.Damage == 1, "quick pull deals damage before displacement");
        Place(game, "R18", 0, 0);
        var line = GameMatch.Predict(game.View(0))!.Attacks.Single(l => l.Seat == 0 && l.Slot == 0);
        Check(line.Open && line.Direction == 0, "a leftward attack over the edge goes straight to the base");
    }

    private static void ReturnCurrent()
    {
        var game = SkillField("BLUE");
        var scholar = Place(game, "B07", 0, 2);
        int order = scholar.PlayOrder;
        Cast(game, "G22", scholar.Id);
        scholar.Damage = 2;
        scholar.ArmorSpent = 1;
        Play(game, "B16");
        Check(Options(game).SequenceEqual([scholar.Id, 63, 64]), "return current targets only friendly units");
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        var preview = GameMatch.Predict(game.View(0), choice: scholar.Id)!;
        Check(scholar.Slot == 2 && preview.Resources[0] == new ResourcePreview(1, 0, 4) &&
            !preview.Fallen.Contains(scholar.Id) && !preview.Attacks.Any(a => a.Seat == 0 && a.Slot == 2),
            "returning a card is not a draw or death in the forecast");
        var batch = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = scholar.Id });
        var bounce = batch.Single(e => (string?)e!["name"] == "unit_bounced")!;
        Check(JsonNode.DeepEquals(bounce, preview.BeforeCombat.Single(e => (string?)e["name"] == "unit_bounced")) &&
            (string?)bounce["destination"] == "hand" && game.Priority == 0 && hand.Count == before + 2 &&
            hand.Contains(scholar.Id) && game.Slots[0][2] == null && scholar.Damage == 0 && scholar.ArmorSpent == 0 &&
            !scholar.HasTaunt && scholar.Enchantments.Count == 0, "quick return clears the old unit and draws once");
        var replay = Step(game, 0, new() { ["t"] = "play_card", ["card"] = scholar.Id, ["slot"] = 3 });
        Check(scholar.Slot == 3 && scholar.PlayOrder > order && game.Players[0].Crystals == 1 &&
            replay.Count(e => (string?)e!["name"] == "card_drawn") == 1, "replaying costs full price and repeats entry");

        Cast(game, "G17");
        int wolf = game.Slots[0][0]!.Value;
        before = hand.Count;
        game.EventLog.Clear();
        Cast(game, "B16", wolf);
        Check(game.Zones["p0:graveyard"].Contains(wolf) && hand.Count == before + 1 &&
            !game.EventLog.Any(e => (string?)e!["name"] == "unit_died") &&
            (string?)game.EventLog.Single(e => (string?)e!["name"] == "unit_bounced")!["destination"] == "graveyard",
            "a summon-only token disappears without dying or becoming a free hand card");
    }

    private static void BouncedHero()
    {
        var game = SkillField("STAR", "RED");
        var hero = game.Entities[63];
        Use(game);
        Cast(game, "R17", hero.Id);
        hero.Damage = 3;
        Play(game, "B16");
        var batch = Step(game, 0, new() { ["t"] = "respond", ["chosen"] = hero.Id });
        var bounce = batch.Single(e => (string?)e!["name"] == "unit_bounced")!;
        Check((string?)bounce["destination"] == "fountain" && (int?)bounce["respawnAt"] == 2 &&
            !batch.Any(e => (string?)e!["name"] is "hero_died" or "unit_moved") &&
            hero.Zone == "p0:fountain" && hero.RespawnAt == 2 && hero.SkillCooldown == 3 &&
            !game.HasHeroColor(0, "blue"), "bouncing the only blue hero immediately locks blue cards");
        Pass(game);
        Pass(game);
        for (int side = 0; side < 2; side++) Step(game, side, MatchBot.Fallback(game.View(side), game.Legal(side)));
        Check(game.Round == 2 && hero.Slot != null && hero.RespawnAt == null && hero.Damage == 0 &&
            hero.Attack == hero.BaseStats.Attack && hero.SkillCooldown == 2 && !hero.SkillUsed &&
            game.Submit(0, Skill(hero.Id)).Reason == "skill_cooldown",
            "the bounced hero redeploys next round at printed stats while cooldown ticks normally");
    }

    private static void RiftProvost()
    {
        var game = SkillField("VOID");
        var guard = Place(game, "R13", 1, 2);
        Play(game, "B03");
        Step(game, 0, new() { ["t"] = "respond", ["chosen"] = guard.Id });
        Pass(game);
        var provost = game.Create(0, "PF1_B19", "hand");
        var preview = GameMatch.Predict(game.View(0), provost.Id, 2)!;
        Check(preview.Attacks.Any(a => a is { Seat: 0, Slot: 2, Open: true }) && !preview.Fallen.Contains(guard.Id),
            "the provost clears a silenced blocker before combat");
        var batch = Step(game, 0, new() { ["t"] = "play_card", ["card"] = provost.Id, ["slot"] = 2 });
        var bounce = batch.Single(e => (string?)e!["name"] == "unit_bounced")!;
        Check((int?)bounce["source"] == provost.Id && (int?)bounce["target"] == guard.Id && (int?)bounce["slot"] == 2 &&
            (int?)bounce["player"] == game.Players[1].BaseId && guard.Zone == "p1:hand" && guard.HasTaunt &&
            !guard.IsSilenced && !batch.Any(e => (string?)e!["name"] is "unit_died" or "silenced"),
            "an already silenced enemy returns to its owner with printed abilities");
        var view = game.View(0);
        Check(view["entities"]![guard.Id.ToString()] == null &&
            view["zones"]!["p1:hand"]!.AsArray().All(id => (int)id! < 0 && view["entities"]![id!.ToString()]!["cardId"] == null) &&
            (string?)game.View(1)["entities"]![guard.Id.ToString()]!["cardId"] == guard.CardId,
            "only the owner can see the returned card in hand");
    }

    private static void SiegeAndDuel()
    {
        var game = new GameMatch();
        var nexus = game.Entities[game.Players[1].BaseId];
        var enemy = Place(game, "G04", 1, 1);
        var leader = Place(game, "HERO_GREEN", 1, 2);
        Place(game, "R21", 0, 1);
        Place(game, "R21", 0, 2);
        game.Effects.TriggerEvent("combat_began");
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
        Cast(game, "G22", siege.Id); // Keep the siege aura in play through the return hit.
        Cast(game, "G11", siege.Id, minion.Id);
        Check(nexus.Damage == 1, "a duel triggers siege before normal combat");
        Cast(game, "R11", khan.Id, minion.Id);
        Check(minion.Slot == null && nexus.Damage == 2, "an adjacent hero also gets siege on a lethal duel");
        Cast(game, "R22", khan.Id);
        Check(khan.Attack == khan.BaseStats.Attack + 2 && nexus.Damage == 3, "banner and battle growth stack");
        game.Move(khan.Id, "board", 7);
        var far = Place(game, "G02", 1, 7);
        Cast(game, "R09", khan.Id, far.Id);
        Check(nexus.Damage == 3 && far.Slot == null, "leaving the behemoth ends its hero siege bonus");
    }

    private static void TauntAndDraw()
    {
        var game = new GameMatch();
        var left = Place(game, "G02", 1, 2);
        var right = Place(game, "G02", 1, 4);
        var guard = Place(game, "G20", 0, 3);
        var keeper = Place(game, "G21", 0, 4);
        Cast(game, "B16", keeper.Id); // Leave both lanes open so only retaliation can hit the attackers.
        game.ResolveRound();
        Check(guard.Damage == left.Attack + right.Attack - 3 && guard.ArmorLeft == 0
            && left.Damage == 1 && right.Damage == 1, "armor absorbs once, taunt retaliates against each attacker");

        game = new GameMatch();
        var kite = Place(game, "B17", 0, 2);
        for (int slot = 1; slot <= 3; slot++) Place(game, "G01", 1, slot);
        Cast(game, "G22", kite.Id);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "B18", kite.Id);
        Check(hand.Count == before + 1 && kite.ArmorLeft == 3, "both sources of armor stack");
        kite.ArmorSpent = 2;
        game.ResolveRound();
        Check(kite.Slot == null && hand.Count == before + 4 && kite.Armor == 1 && !kite.HasTaunt,
            "a lethal volley still draws once per strike and only the permanent armor remains");
    }

    private static void AfterCombatGarden()
    {
        var game = new GameMatch();
        var spell = game.Create(0, "PF1_G25", "graveyard");
        Check(!game.Effects.HasTargets(spell.Id), "global growth needs a friendly unit");
        var sower = Place(game, "G24", 0, 1);
        var doe = Place(game, "G23", 0, 2);
        var far = Place(game, "G01", 0, 4);
        sower.Damage = 2;
        far.Damage = 1;
        Check(game.Effects.HasTargets(spell.Id), "the occupied row is a legal group target");
        game.Effects.Play(spell.Id);
        Check(game.PendingInput == null, "global growth needs no individual selection");
        var forecast = GameMatch.Predict(game.View(0))!;
        int total = sower.Attack + doe.Attack + far.Attack;
        Check(forecast.Summons.Count == 0 && forecast.BaseDamage[1] == total, "no premature sprout attack");
        game.ResolveRound();
        var bud = game.Entities[game.Slots[0][0]!.Value];
        Check(bud.CardId == "PF1_BUD" && bud.Attack == 1 && bud.MaxHealth == 2
            && game.Entities[game.Players[1].BaseId].Damage == total, "the new sprout misses combat and earlier buffs");
        Check(sower.Damage == 0 && far.Damage == 1 && far.Attack == far.BaseStats.Attack + 1 && far.MaxHealth == far.BaseStats.Health + 1,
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
        Check(guards[0].IsSilenced && !guards[0].HasTaunt, "strip opposing taunt");
        var friendly = Place(game, "G20", 0, 2);
        friendly.BaseFlags.Add(UnitFlag.Silenced);
        game.Effects.RefreshStats();
        Cast(game, "B21", guards[2].Id);
        Check(guards.Skip(1).Take(3).All(g => g.IsSilenced) && guards[4].HasTaunt,
            "silence covers only the target and its two neighbors");
        var wipe = game.Create(0, "PF1_B20", "hand");
        var options = GameMatch.SpellPrompt(game.View(0), wipe.Id)!;
        Check((string)options["kind"]! == "group" && options["options"]!.AsArray()
            .Select(id => (int)id!).SequenceEqual(guards.Take(4).Select(g => g.Id)),
            "the group prompt highlights precisely the silenced enemies");
        var preview = GameMatch.Predict(game.View(0), wipe.Id)!;
        Cast(game, "B20");
        Check(guards.Take(4).All(g => g.Slot == null && preview.Fallen.Contains(g.Id)) &&
            guards[4].Slot != null && friendly.Slot != null && !game.Effects.HasTargets(wipe.Id),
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
        Check(line.Take(4).All(e => e.IsStunned) && !line[4].IsStunned,
            "entry frost and the three-slot spell combine");
        game.Effects.TriggerEvent("combat_began");
        Check(line[1].Damage == 4 && line[4].Damage == 0, "the warden needs a stunned enemy");
        Cast(game, "R25", line[4].Id);
        Check(line[4].Damage == 3 && nexus.Damage == 0, "the first hit cannot prime its own bonus");
        Cast(game, "R25", line[4].Id);
        Check(line[4].Damage == 6 && nexus.Damage == 2, "the next brand recognizes an existing wound");
        var small = Place(game, "G02", 1, 7);
        Cast(game, "B25", small.Id);
        Cast(game, "R25", small.Id);
        Check(small.Slot == null && nexus.Damage == 4, "frostfire bonus survives a lethal first hit");
        Cast(game, "R25", line[1].Id);
        Check(line[1].Slot == null && nexus.Damage == 6, "wound plus stun grants just one bonus, even on lethal");
        game.Effects.Expire("end_of_combat");
        Check(line.All(e => !e.IsStunned), "frost wears off after combat");
        var oracle = Place(game, "HERO_SUN", 0, 7);
        Place(game, "R23", 0, 6);
        Check(nexus.Damage == 6 && oracle.Attack == oracle.BaseStats.Attack + 1, "raven grows an adjacent hero");
        Place(game, "R24", 0, 8);
        nexus.Damage = nexus.MaxHealth - 1;
        var forecast = GameMatch.Predict(game.View(0))!;
        game.ResolveRound();
        Check(game.Winner is 0 && forecast.BaseDamage[1] == 1 && forecast.Attacks.Count == 0,
            "pre-combat lethal prevents the strike wave in the forecast and the match");
    }
}
