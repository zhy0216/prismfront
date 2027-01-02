using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class RulesTests
{
    private static JsonObject Tower(string skill, int? unit = null, int? slot = null)
    {
        var intent = new JsonObject { ["t"] = skill == "shift" ? "shift" : "tower_skill" };
        if (skill != "shift") intent["skill"] = skill;
        if (unit != null) intent["unit"] = unit;
        if (slot != null) intent["slot"] = slot;
        return intent;
    }

    private static JsonNode TowerOffer(GameMatch game, string skill) =>
        game.Legal(game.Priority)["towerSkills"]!.AsArray().Single(row => (string?)row!["skill"] == skill)!;

    // Check the advertised intent and the public preview against the actual payment and board.
    private static JsonArray CastTower(GameMatch game, int seat, int cost, string skill, int? unit = null, int? slot = null)
    {
        var intent = Tower(skill, unit, slot);
        var player = game.Players[seat];
        int uses = player.TowerUses;
        int after = player.Crystals - cost;
        var offer = TowerOffer(game, skill);
        Check((bool)offer["legal"]! && (int)offer["cost"]! == cost && (int)offer["uses"]! == uses &&
            game.Legal(seat)["actions"]!.AsArray().Any(a => JsonNode.DeepEquals(a!["intent"], intent)),
            $"offer for {intent}");
        var view = game.View(seat);
        var preview = GameMatch.Predict(view, tower: intent);
        Check(preview != null && JsonNode.DeepEquals(view, game.View(seat)) && preview.Resources[seat].Crystals == after,
            $"public preview and payment for {intent}");
        var events = Apply(game, seat, intent);
        var action = events.Single(e => (string?)e!["name"] == "action_taken")!;
        Check((string?)action["skill"] == skill && (int)action["cost"]! == cost && player.Crystals == after &&
            player.TowerUses == uses + 1 && game.ConsecutivePasses == 0, $"one payment per cast of {skill}");
        var confirmed = game.View(game.Priority);
        foreach (var (id, projected) in preview!.PreviewUnits)
            Check(JsonNode.DeepEquals(projected, confirmed["entities"]![id.ToString()]), $"updated unit {id} for {intent}");
        var actual = GameMatch.Predict(confirmed)!;
        Check(preview!.Attacks.SequenceEqual(actual.Attacks) && preview.BaseDamage.SequenceEqual(actual.BaseDamage),
            $"combat prediction for {intent}");
        return events;
    }

    private static void RejectRepeat(GameMatch game, string skill, int? unit = null, int? slot = null)
    {
        int seat = game.Priority;
        var intent = Tower(skill, unit, slot);
        var offer = TowerOffer(game, skill);
        int crystals = game.Players[seat].Crystals;
        Check((int)offer["uses"]! == 1 && !(bool)offer["legal"]! && (string?)offer["reason"] == "tower_skill_used" &&
            (int)offer["cost"]! == GameMatch.TowerCosts[skill] && game.Legal(seat)["shift"]!.AsArray().Count == 0 &&
            !game.Legal(seat)["actions"]!.AsArray().Any(a => (string?)a!["t"] is "shift" or "tower_skill") &&
            GameMatch.Predict(game.View(seat), tower: intent) == null, $"no repeat offer or preview for {skill}");
        Reject(game, seat, intent, "tower_skill_used");
        Check(game.Players[seat].Crystals == crystals && game.Priority == seat && game.Players[seat].TowerUses == 1,
            $"rejecting a repeat of {skill} preserves payment and priority");
    }

    private static void TowerSkills()
    {
        var game = new GameMatch();
        Reject(game, 0, Tower("shift", 63, 1), "wrong_phase");
        Reject(game, 0, Tower("initiative"), "wrong_phase");
        Start(game);
        Reject(game, 1, Tower("shift", 67, 2), "wrong_player");
        Reject(game, 1, Tower("bounce", 67), "wrong_player");
        Reject(game, 0, Tower("unknown"), "invalid_skill");
        Check(game.Players.All(p => p.TowerSkill == "shift"), "decks without a tower skill use shift");
        Reject(game, 0, Tower("draw"), "invalid_skill");
        Reject(game, 0, Tower("shift", 66, 2), "wrong_zone");
        Reject(game, 0, Tower("shift", 64, 1), "invalid_slot");
        Reject(game, 0, Tower("shift", 64, int.MinValue), "invalid_slot");
        game.Players[0].Crystals = 0;
        Reject(game, 0, Tower("shift", 64, 2), "not_enough_crystals");
        game.Players[0].Crystals = 1;
        Pass(game);
        game.Entities[67].BaseFlags.Add(UnitFlag.Stunned);
        game.Effects.RefreshStats();
        Reject(game, 1, Tower("shift", 67, 2), "stunned");
        Check(game.Legal(1)["shift"]!.AsArray().All(m => (int)m!["unit"]! != 67), "stunned allies cannot initiate a shift");

        var recruit = game.Create(1, "PF1_G02", "hand");
        game.Move(recruit.Id, "board", 5);
        game.Move(game.Create(1, "PF1_G09", "hand").Id, "board", 3);
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        CastTower(game, 1, 1, "shift", recruit.Id, 4);
        Check(recruit.Attack == 4 && recruit.Slot == 4 && game.Priority == 0, "shift updates aura and passes priority");
        CastTower(game, 0, 1, "shift", 64, 6);
        RejectRepeat(game, "shift", recruit.Id, 0);
        Check(GameMatch.Predict(game.View(1), recruit.Id, 0) == null, "dragging cannot bypass the tower limit");
        Pass(game);
        game.RestoreCrystals(0, 5);
        game.EventLog.Clear();
        RejectRepeat(game, "shift", 64, 1);
        Pass(game);
        Check(game.Round == 2 && game.Priority == 1 && game.Players.All(p => p.TowerUses == 0) &&
            (int)TowerOffer(game, "shift")["cost"]! == 1, "first passer and next-round reset");
        Check(game.Phase == "deploy" && GameMatch.Predict(game.View(1), recruit.Id, 0) == null,
            "direct dragging cannot preview a shift during deployment");
        Apply(game, 0, Deploy((65, 2)));
        Apply(game, 1, Deploy((68, 5)));
        var swap = CastTower(game, 1, 1, "shift", recruit.Id, 5);
        Check(swap.Count(e => (string?)e!["name"] == "unit_moved") == 2 &&
            game.Slots[1][5] == recruit.Id && game.Slots[1][4] == 68 && recruit.Attack == 3,
            "swap both units after the reset and lose the adjacency bonus");

        foreach (string skill in GameMatch.TowerCosts.Keys)
        {
            game = new GameMatch(towerSkill: skill, opponentTowerSkill: "draw");
            Start(game);
            var legal = game.Legal(0);
            Check((string)legal["towerSkills"]!.AsArray().Single()!["skill"]! == skill &&
                (string)game.View(1)["players"]![0]!["towerSkill"]! == skill &&
                (string)game.Legal(1)["towerSkills"]!.AsArray().Single()!["skill"]! == "draw",
                $"only the selected skill is offered for each seat: {skill}");
            Check((legal["shift"]!.AsArray().Count > 0) == (skill == "shift") &&
                (GameMatch.Predict(game.View(0), 63, 5) != null) == (skill == "shift"),
                "only shift decks may drag units");
            foreach (string other in GameMatch.TowerCosts.Keys.Where(other => other != skill))
            {
                var intent = other == "shift" ? Tower(other, 63, 5) : Tower(other);
                Reject(game, 0, intent, "invalid_skill");
                Check(GameMatch.Predict(game.View(0), tower: intent) == null, "cannot preview another tower skill");
            }
        }
        PurifyUnits();
        BounceAndRecall();
        TakeInitiative();
        TowerDraw();
    }

    private static void TowerDraw()
    {
        var game = new GameMatch(towerSkill: "draw");
        Start(game);
        Reject(game, 0, Tower("draw", 63), "invalid_choice");
        Reject(game, 0, Tower("draw", slot: 0), "invalid_choice");
        var hand = game.Zones["p0:hand"];
        var deck = game.Zones["p0:deck"];
        int first = deck[0], second = deck[1], before = hand.Count;
        var preview = GameMatch.Predict(game.View(0), tower: Tower("draw"));
        Check(preview?.Resources[0].Drawn == 1 && deck[0] == first && hand.Count == before,
            "tower draw previews the count without taking a card");
        var events = CastTower(game, 0, 2, "draw");
        var hidden = game.ProjectEvents(1, events).Single(e => (string?)e!["name"] == "card_drawn")!;
        Check(hand.Count == before + 1 && hand[^1] == first && deck[0] == second && game.Priority == 1,
            "draw the top card and pass priority");
        Check(hidden["cardId"] == null && (int)hidden["target"]! < 0 && game.View(1)["entities"]![first.ToString()] == null,
            "the opponent cannot identify the drawn card");
        Check((int)TowerOffer(game, "draw")["cost"]! == 2, "opponent pays the base cost");
        Pass(game);
        RejectRepeat(game, "draw");
        Check(hand[^1] == first && deck[0] == second, "rejected repeat leaves the deck unchanged");
        Pass(game);
        Check(game.Round == 2 && game.Players[0].TowerUses == 0, "draw becomes available next round");

        game = new GameMatch(towerSkill: "draw");
        Start(game);
        foreach (int id in game.Zones["p0:deck"].ToArray()) game.Move(id, "graveyard");
        Check((string?)TowerOffer(game, "draw")["reason"] == "empty_deck" &&
            GameMatch.Predict(game.View(0), tower: Tower("draw")) == null, "empty deck disables the skill and its preview");
        Reject(game, 0, Tower("draw"), "empty_deck");
    }

    private static void PurifyUnits()
    {
        var game = new GameMatch(towerSkill: "purify");
        Start(game);
        Check(!(bool)TowerOffer(game, "purify")["legal"]!, "purify needs a removable effect");
        Reject(game, 0, Tower("purify", 63), "no_target");
        var ally = game.Entities[63];
        var enemy = game.Entities[66];
        ally.BaseFlags.UnionWith([UnitFlag.Stunned, UnitFlag.Silenced]);
        ally.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_FEEBLE_ENCH"], enemy.Id));
        ally.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_DRUM_ENCH"], ally.Id));
        ally.Damage = 1;
        enemy.BaseFlags.Add(UnitFlag.Stunned);
        enemy.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_DRUM_ENCH"], enemy.Id));
        game.Taunt(game.Entities[67]);
        game.Effects.RefreshStats();
        var events = CastTower(game, 0, 1, "purify", ally.Id);
        Check(events.Any(e => (string?)e!["name"] == "purified") && !ally.IsStunned && !ally.IsSilenced && !ally.IsFeeble &&
            ally.Direction == 0 && ally.Attack == ally.BaseStats.Attack + 2 && ally.Damage == 1 && game.HasHeroColor(0, "red"),
            "cleanse an ally without healing damage or removing buffs");
        Pass(game);
        RejectRepeat(game, "purify", enemy.Id);

        game = new GameMatch(towerSkill: "purify");
        Start(game);
        enemy = game.Entities[66];
        enemy.BaseFlags.Add(UnitFlag.Stunned);
        enemy.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_DRUM_ENCH"], enemy.Id));
        game.Effects.RefreshStats();
        CastTower(game, 0, 1, "purify", enemy.Id);
        Check(enemy.IsStunned && enemy.Attack == enemy.BaseStats.Attack, "dispel enemy buffs without curing stun");

        game = new GameMatch(opponentPreset: "breakthrough", towerSkill: "purify");
        Start(game);
        var wolf = game.Create(0, "PF1_WOLF", "hand");
        game.Move(wolf.Id, "board", 6);
        game.Effects.RefreshStats();
        game.EventLog.Clear();
        Check(wolf.IsFeeble && game.Entities[63].IsFeeble, "printed trait and enemy aura are active");
        Reject(game, 0, Tower("purify", wolf.Id), "no_target");
        Reject(game, 0, Tower("purify", 63), "no_target");
    }

    private static void BounceAndRecall()
    {
        var game = new GameMatch(towerSkill: "bounce");
        Start(game);
        Reject(game, 0, Tower("bounce", 63, 6), "invalid_choice");
        Reject(game, 0, Tower("bounce", 66), "wrong_zone");
        var minion = game.Create(0, "PF1_G02", "hand");
        game.Move(minion.Id, "board", 6);
        minion.Damage = 2;
        game.EventLog.Clear();
        game.Players[0].Crystals = 0;
        Reject(game, 0, Tower("bounce", minion.Id), "not_enough_crystals");
        game.Players[0].Crystals = 1;
        CastTower(game, 0, 1, "bounce", minion.Id);
        Check(minion.Zone == "p0:hand" && minion.Damage == 2 && game.View(1)["entities"]![minion.Id.ToString()] == null,
            "one mana returns the wounded ally to a private hand");
        Pass(game);
        RejectRepeat(game, "bounce", 63);

        game = new GameMatch(towerSkill: "bounce");
        Start(game);
        CastTower(game, 0, 1, "bounce", 63);
        Check(game.Entities[63].RespawnAt == 2 && !game.HasHeroColor(0, "red"), "bounced hero rests until next round");

        static GameMatch RestingHeroes()
        {
            var game = new GameMatch(towerSkill: "recall");
            Start(game);
            Reject(game, 0, Tower("recall", 65, 6), "wrong_zone");
            Check(!(bool)TowerOffer(game, "recall")["legal"]!, "future debut is hidden and unavailable");
            Pass(game);
            Pass(game);
            Apply(game, 0, Deploy((65, 2)));
            Apply(game, 1, Deploy((68, 2)));
            return game;
        }
        game = RestingHeroes();
        var hero = game.Entities[63];
        hero.SkillCooldown = 2;
        game.Move(game.Create(0, "PF1_G03", "hand").Id, "board", 5);
        game.EventLog.Clear();
        Reject(game, 0, Tower("recall", 66, 6), "wrong_zone");
        Reject(game, 0, Tower("recall", 63, 7), "invalid_slot");
        Reject(game, 0, Tower("recall", 63, 5), "slot_occupied");
        var recall = CastTower(game, 0, 5, "recall", 63, 6);
        Check(recall.All(e => (string?)e!["name"] != "pre_round"), "mid-round recall does not repeat pre-round");
        Check(game.Slots[0][6] == 63 && hero.Damage == 0 && hero.RespawnAt == null && hero.SkillCooldown == 2 &&
            game.HasHeroColor(0, "red"), "recall a fallen hero early, keep its cooldown and restore its color");

        game = RestingHeroes();
        var keeper = game.Entities[64];
        keeper.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_DRUM_ENCH"], 63));
        keeper.Enchantments.Add(new(GameMatch.EnchantmentDefinitions["PF1_GUARD_ENCH"], 63));
        game.Effects.RefreshStats();
        keeper.Damage = 2;
        keeper.SpendArmor(1);
        game.Bounce(game.Players[0].BaseId, keeper);
        Check(keeper.Attack == keeper.BaseStats.Attack + 2 && keeper.Armor == keeper.BaseStats.Armor + 1 &&
            keeper.ArmorSpent == 1 && keeper.Damage == 2, "the fountain retains both grants and spent armor");
        game.EventLog.Clear();
        CastTower(game, 0, 5, "recall", 64, 2);
        Check(keeper.Attack == keeper.BaseStats.Attack + 2 && keeper.CurrentHealth == keeper.BaseStats.Health - 1 &&
            keeper.Armor == keeper.BaseStats.Armor + 1 && keeper.ArmorSpent == 1,
            "same-round recall preserves injuries, grants and armor usage");
        Check(game.Slots[0][2] == 64 && game.Entities[65].RespawnAt == 3 &&
            game.Zones["p0:fountain"].SequenceEqual([63, 65]), "recall out of queue order and replace a hero");
        game.RestoreCrystals(0, 4);
        game.EventLog.Clear();
        Pass(game);
        RejectRepeat(game, "recall", 63, 6);
    }

    private static void TakeInitiative()
    {
        var game = new GameMatch(towerSkill: "initiative");
        Start(game);
        Reject(game, 0, Tower("initiative", 63), "invalid_choice");
        CastTower(game, 0, 2, "initiative");
        Reject(game, 0, Tower("shift", 63, 6), "invalid_skill");
        Check(game.Players[0].QuickReady, "rejected shift does not consume quick");
        Reject(game, 0, Play(4, -1), "invalid_slot");
        Apply(game, 0, Play(4, 2));
        Check(game.Priority == 0 && !game.Players[0].QuickReady, "only a successful card play consumes quick");
        Pass(game);
        Pass(game);
        Apply(game, 0, Deploy((65, 4)));
        Apply(game, 1, Deploy((68, 4)));
        Check(game.Entities[65].SkillCooldown == 0, "the third hero has cooled down while awaiting deployment");
        Pass(game);
        Pass(game);
        for (int seat = 0; seat < 2; seat++)
            if (!game.Deployed[seat]) Apply(game, seat, MatchBot.Fallback(game.View(seat), game.Legal(seat)));
        CastTower(game, 0, 2, "initiative");
        Apply(game, 0, new() { ["t"] = "use_skill", ["hero"] = 65, ["chosen"] = new JsonObject { ["slot"] = 6 } });
        Check(game.Priority == 0 && !game.Players[0].QuickReady, "a hero skill also consumes quick");

        game = new GameMatch(opponentTowerSkill: "initiative");
        Start(game);
        Pass(game);
        CastTower(game, 1, 2, "initiative");
        Check(game.Priority == 1 && game.FirstPasser == 0 && game.Players[1].QuickReady,
            "initiative keeps priority and preserves first passer");
        RejectRepeat(game, "initiative");
        Pass(game);
        Check(game.Players[1].QuickReady, "passing does not consume the quick grant");
        Pass(game);
        Check(game.Round == 2 && game.Priority == 1 && !game.Players[1].QuickReady,
            "the unused grant expires and play resumes after the last passer");
    }
}
