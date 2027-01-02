using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void HeroCards()
    {
        NeighborsAndFlanks();
        ReturnCurrent();
        BouncedMinionEffects();
        BouncedHero();
        RiftProvost();
        DuelReactions();
        TauntAndDraw();
        TargetedHealthGrowth();
        AfterCombatGarden();
        SilenceAndDestroy();
        SilenceExpires();
        Frost();
    }

    private static void NeighborsAndFlanks()
    {
        var game = new GameMatch();
        var hero = Place(game, "HERO_RED", 0, 1);
        var ally = Place(game, "G03", 0, 2);
        Cast(game, "R17", hero.Id);
        Cast(game, "G18", 3);
        var sprout = game.Entities[game.Slots[0][3]!.Value];
        Check(hero.Attack == hero.BaseStats.Attack + 2 && hero.MaxHealth == hero.BaseStats.Health + 1 &&
            ally.Attack == ally.BaseStats.Attack && ally.MaxHealth == ally.BaseStats.Health &&
            sprout.CardId == "PF1_BUD" && sprout.MaxHealth == 2, "boughs summons in the chosen lane without a team buff");
        game.Effects.Expire("end_of_round");
        Check(hero.Attack == hero.BaseStats.Attack + 2 && sprout.MaxHealth == 2, "drum and sprout persist");
        game.Move(sprout.Id, "graveyard");

        var enemy = Place(game, "G04", 1, 4);
        Place(game, "R66", 0, 4);
        Check(enemy.Slot == 5, "push on entry");
        Cast(game, "B08", enemy.Id);
        Check(enemy.Slot == 4, "pull the blocker back");
        Place(game, "G03", 0, 6, direction: 1);
        var line = GameMatch.Predict(game.View(0))!.Attacks.Single(l => l.Seat == 0 && l.Slot == 6);
        Check(line.Open && line.Direction == 0, "a rightward attack over the edge goes straight to the base");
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
            hand.Contains(scholar.Id) && game.Slots[0][2] == null && scholar.Damage == 2 && scholar.ArmorSpent == 1 &&
            scholar.HasTaunt && scholar.Enchantments.Count == 2, "quick return preserves the unit and draws once");
        var replayPreview = GameMatch.Predict(game.View(0), scholar.Id, 3)!;
        var replay = Step(game, 0, new() { ["t"] = "play_card", ["card"] = scholar.Id, ["slot"] = 3 });
        Check(scholar.Slot == 3 && scholar.PlayOrder > order && game.Players[0].Crystals == 1 &&
            scholar.Damage == 2 && scholar.ArmorLeft == 0 && scholar.HasTaunt &&
            JsonNode.DeepEquals(replayPreview.PreviewUnits[scholar.Id], game.View(1)["entities"]![scholar.Id.ToString()]) &&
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

    private static void BouncedMinionEffects()
    {
        var game = SkillField("SHELL");
        var scholar = Place(game, "B07", 0, 3);
        Check(scholar.ArmorLeft == 1, "the scholar starts next to the armor aura");
        scholar.SpendArmor(1);
        Cast(game, "B16", scholar.Id);
        Check(scholar.Armor == 0 && scholar.SpentAuraArmor?[63] == 1,
            "leaving the aura removes the bonus but remembers its use");
        var preview = GameMatch.Predict(game.View(0), scholar.Id, 3)!;
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = scholar.Id, ["slot"] = 3 });
        Check(scholar.Armor == 1 && scholar.ArmorLeft == 0 &&
            (int?)preview.PreviewUnits[scholar.Id]["armorLeft"] == 0,
            "returning to the same aura cannot grant a second block");
        Cast(game, "G22", scholar.Id);
        scholar.SpendArmor(1);
        scholar.Damage = 1;
        Cast(game, "B16", scholar.Id);
        Pass(game);
        Pass(game);
        Check(scholar.Zone == "p0:hand" && scholar.ArmorLeft == 1 && scholar.SpentAuraArmor == null &&
            scholar.Damage == 1 && !scholar.HasTaunt,
            "a new round restores armor in hand and expires taunt without healing the card");

        game = SkillField("BLUE");
        scholar = Place(game, "B07", 0, 3);
        game.Effects.Play(game.Create(1, "PF1_B03", "graveyard").Id);
        game.Effects.Respond(scholar.Id);
        Cast(game, "B16", scholar.Id);
        game.EventLog.Clear();
        preview = GameMatch.Predict(game.View(0), scholar.Id, 3)!;
        var batch = Step(game, 0, new() { ["t"] = "play_card", ["card"] = scholar.Id, ["slot"] = 3 });
        Check(scholar.IsSilenced && preview.Resources[0].Drawn == 0 &&
            batch.All(e => (string?)e!["name"] != "card_drawn"),
            "a silenced scholar cannot replay its draw before the silence expires");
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
        Check(game.Round == 2 && hero.Slot != null && hero.RespawnAt == null && hero.Damage == 3 &&
            hero.Attack == hero.BaseStats.Attack + 2 && hero.MaxHealth == hero.BaseStats.Health + 1 &&
            hero.SkillCooldown == 2 && !hero.SkillUsed &&
            game.Submit(0, Skill(hero.Id)).Reason == "skill_cooldown",
            "the bounced hero keeps wounds and growth while cooldown ticks normally");
    }

    private static void RiftProvost()
    {
        var game = SkillField("VOID");
        var guard = Place(game, "G05", 1, 2);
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
            (int?)bounce["player"] == game.Players[1].BaseId && guard.Zone == "p1:hand" && !guard.HasTaunt &&
            guard.IsSilenced && !batch.Any(e => (string?)e!["name"] is "unit_died" or "silenced"),
            "an already silenced enemy returns to its owner still silenced");
        var view = game.View(0);
        Check(view["entities"]![guard.Id.ToString()] == null &&
            view["zones"]!["p1:hand"]!.AsArray().All(id => (int)id! < 0 && view["entities"]![id!.ToString()]!["cardId"] == null) &&
            (string?)game.View(1)["entities"]![guard.Id.ToString()]!["cardId"] == guard.CardId,
            "only the owner can see the returned card in hand");
    }

    private static void DuelReactions()
    {
        var game = new GameMatch();
        var nexus = game.Entities[game.Players[1].BaseId];
        var enemy = Place(game, "G04", 1, 1);
        var leader = Place(game, "HERO_GREEN", 1, 2);
        var hunter = Place(game, "G19", 0, 3);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "G16", hunter.Id);
        Cast(game, "G11", hunter.Id, leader.Id);
        Check(hand.Count == before && hunter.ArmorLeft == 0, "the hero strikes back but grants no card");
        Cast(game, "G11", hunter.Id, enemy.Id);
        Check(hand.Count == before + 1 && hunter.Slot == null, "a lethal duel with a minion still draws a card");

        var khan = Place(game, "HERO_BULL", 0, 4);
        var minion = Place(game, "G13", 1, 6);
        Cast(game, "R52", khan.Id);
        Cast(game, "R54", khan.Id, minion.Id);
        Check(nexus.Damage == 2 && minion.Damage == 2 && khan.ArmorLeft == 6,
            "the blocked reply triggers retaliation and the khan’s passive before the survivor heals");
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
        Check(guard.Cost == 7 && guard.Damage == left.Attack + right.Attack - 3 && guard.ArmorLeft == 0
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

    private static void TargetedHealthGrowth()
    {
        var game = SkillField("GREEN", "BRIAR", 6);
        var hero = game.Entities[63];
        var guard = Place(game, "G06", 0, 5);
        var bud = Place(game, "BUD", 0, 2);
        hero.Damage = 2;
        foreach (var (code, cost, target) in new[] { ("G71", 2, hero), ("G72", 3, guard), ("G73", 3, guard) })
        {
            game.Players[0].Crystals = cost;
            Play(game, code);
            Check(Options(game).ToHashSet().SetEquals([hero.Id, guard.Id, bud.Id, 64]),
                $"{code} offers only friendly deployed heroes, minions and tokens");
            Step(game, 0, new() { ["t"] = "respond", ["chosen"] = target.Id });
            Check(game.Players[0].Crystals == 0 && game.Priority == 1, $"{code} spends its cost and passes priority");
            Pass(game);
        }
        Check(guard.HasTaunt && ForecastAttack(game, 1, 4).Direction == 1, "the banner draws an adjacent attacker");
        game.Effects.Expire("end_of_combat");
        game.Effects.Expire("end_of_round");
        Check(!guard.HasTaunt && guard.MaxHealth == guard.BaseStats.Health + 5 &&
            guard.CurrentHealth == guard.MaxHealth && guard.Attack == guard.BaseStats.Attack,
            "only taunt expires, both permanent health buffs remain on the full-health minion");
        Check(hero.MaxHealth == hero.BaseStats.Health + 6 && hero.CurrentHealth == hero.BaseStats.Health + 4 &&
            hero.Damage == 2, "raising a wounded hero's health cap preserves its damage");
        Check(game.Entities[64].MaxHealth == game.Entities[64].BaseStats.Health + 2 &&
            bud.MaxHealth == bud.BaseStats.Health && game.Entities[66].MaxHealth == game.Entities[66].BaseStats.Health,
            "kindred bloom reaches both direct neighbors only");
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
        Check(sower.Damage == 0 && far.Damage == 1 &&
            far.Attack == far.BaseStats.Attack + 2 && far.MaxHealth == far.BaseStats.Health + 2,
            "adjacent healing and persistent global growth");
        game.ResolveRound();
        Check(game.Entities[game.Players[1].BaseId].Damage == 2 * total + 1 && game.Slots[0][3] != null,
            "the first sprout attacks in the next combat, then another grows");
    }

    private static void SilenceExpires()
    {
        var game = SkillField("VOID");
        var keeper = game.Entities[66];
        var wolf = Place(game, "WOLF", 1, 3);
        wolf.Damage = 1;
        Cast(game, "B21", keeper.Id);
        Check(keeper.IsSilenced && wolf.IsSilenced && !wolf.IsFeeble, "silence suppresses innate weakness");
        game.Move(63, "board", 0);
        Pass(game);
        Pass(game);
        Check(game.Round == 2 && wolf.Damage == 1 && !keeper.IsSilenced && !wolf.IsSilenced && wolf.IsFeeble,
            "silence blocks post-combat healing, then expires for both heroes and minions");
        Check(!game.Effects.HasTargets(game.Create(0, "PF1_B20", "hand").Id), "no silence targets carry over");
        game.Effects.TriggerEvent("combat_ended");
        Check(wolf.Damage == 0, "the surviving hero's passive resumes next round");
    }

    private static void SilenceAndDestroy()
    {
        var game = new GameMatch();
        Place(game, "HERO_VOID", 0, 6);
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
        var preview = GameMatch.Predict(game.View(0), wipe.Id)!;
        Check(preview.GroupTargets.SequenceEqual(guards.Take(4).Select(g => g.Id)),
            "preview highlights precisely the silenced enemies before they die");
        Cast(game, "B20");
        Check(guards.Take(4).All(g => g.Slot == null && preview.Fallen.Contains(g.Id)) &&
            guards[4].Slot != null && friendly.Slot != null && !game.Effects.HasTargets(wipe.Id),
            "selective wipe spares allies and unsilenced enemies and needs a legal target");
    }

    private static void Frost()
    {
        var game = new GameMatch();
        var line = Enumerable.Range(1, 5).Select(slot => Place(game, "G04", 1, slot)).ToArray();
        Place(game, "B22", 0, 1);
        Cast(game, "B24", line[2].Id);
        Check(line.Take(4).All(e => e.IsStunned) && !line[4].IsStunned,
            "entry frost and the three-slot spell combine");
        Place(game, "B23", 0, 2);
        var warden = Place(game, "B23", 0, 5);
        Check(line.Select(e => e.Damage).SequenceEqual([0, 4, 0, 0, 4]),
            "wardens immediately hit only their opposite unit, stunned or not");
        game.Move(warden.Id, "board", 3);
        game.Effects.TriggerEvent("pre_round");
        game.Effects.TriggerEvent("combat_began");
        Check(line.Select(e => e.Damage).SequenceEqual([0, 4, 0, 0, 4]),
            "moving, pre-round and combat cannot repeat the warden's entry damage");
        game.Effects.Expire("end_of_combat");
        Check(line.All(e => !e.IsStunned), "frost wears off after combat");

        game = SkillField("FROST");
        game.Players[0].Crystals = game.Players[0].CrystalCap = 7;
        var card = game.Create(0, "PF1_B23", "hand");
        var guard = Place(game, "G05", 1, 3);
        game.EventLog.Clear();
        var preview = GameMatch.Predict(game.View(0), card.Id, 3)!;
        var events = Step(game, 0, new() { ["t"] = "play_card", ["card"] = card.Id, ["slot"] = 3 });
        Check(events.Select(e => (string)e!["name"]!).SequenceEqual(
            ["action_taken", "card_played", "unit_summoned", "armor_absorbed", "damaged"]) &&
            game.Players[0].Crystals == 0 && guard.ArmorLeft == 0 && guard.Damage == 2 && preview.BeforeCombat.Any(e =>
                (string?)e["name"] == "damaged" && (int)e["target"]! == guard.Id && (int)e["amount"]! == 2),
            "the warden's four normal damage resolves just after summoning in play and preview");
        Place(game, "B23", 0, 1);
        Check(game.Entities[2].Damage == 0 && game.PendingInput == null, "an empty lane never redirects to the base");
    }
}
