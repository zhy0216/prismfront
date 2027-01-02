using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void GreyRoad()
    {
        LongDrive();
        ClosingDrums();
        FerryDuty();
        HangingStars();
        RoadCards();
        RiverCards();
        DrownedCityCards();
    }

    private static void LongDrive()
    {
        var game = SkillField("CHARIOT", "FERRY", 6);
        var victim = Place(game, "G03", 1, 3);
        var shield = Place(game, "G07", 1, 1);
        var view = game.View(0);
        var options = game.Legal(0)["useSkill"]![0]!["options"]!.AsArray();
        Check(options.Select(choice => (int)choice!["slot"]!).Order().SequenceEqual([1, 2, 3, 5]),
            "long drive cannot cross an ally or travel more than three slots");
        static JsonObject To(int slot) => new() { ["slot"] = slot };
        foreach (int invalid in new[] { 0, 4, 6, 7 })
            Check(game.Submit(0, Skill(63, To(invalid))).Reason == "invalid_choice" &&
                JsonNode.DeepEquals(view, game.View(0)), "invalid charge is atomic");
        var forecast = GameMatch.Predict(view, choice: To(1), skill: 63)!;
        Check((int?)forecast.PreviewUnits[63]["slot"] == 1 && forecast.Resources[0].Crystals == 3 &&
            !forecast.BeforeCombat.Any(e => (int?)e["target"] == 66) && JsonNode.DeepEquals(view, game.View(0)),
            "drive preview leaves the origin alone");
        var events = Use(game, To(1));
        Check(game.Entities[63] is { Slot: 1, SkillCooldown: 2 } && victim.Damage == 2 &&
            !shield.HasDivineShield && shield.Damage == 0 && game.Entities[66].Damage == 0 &&
            game.Entities[game.Players[1].BaseId].Damage == 0 &&
            events.Count(e => (string?)e!["name"] == "unit_moved") == 1, "one dash, no damage to the base across gaps");
        game = SkillField("CHARIOT");
        var guard = Place(game, "R79", 1, 6);
        var fragile = Place(game, "R02", 1, 7);
        Use(game, To(7));
        Check(guard.Damage == 1 && guard.ArmorLeft == 0 && fragile.Slot == null,
            "drive right uses armor and removes casualties before priority changes");
        game = SkillField("CHARIOT", "STAR", 3);
        Place(game, "G03", 0, 5);
        Check(game.Submit(0, Skill(63, To(6))).Reason == "no_target", "both neighbors block the skill");
    }

    private static void ClosingDrums()
    {
        var game = SkillField("DRUMMER", "FERRY", 3);
        var minion = Place(game, "G03", 0, 5);
        var distant = Place(game, "HERO_ORACLE", 0, 7);
        static int PowerAt(GameMatch game, int seat, int slot) =>
            GameMatch.Predict(game.View(seat))!.Attacks.Single(a => a.Seat == 0 && a.Slot == slot).Amount;
        Check(PowerAt(game, 1, 4) == 4, "a first pass does not beat the drum");
        Play(game, "R01", 0);
        Pass(game);
        Check(PowerAt(game, 0, 4) == 5 && PowerAt(game, 1, 3) == 4 &&
            PowerAt(game, 1, 5) == minion.Attack && PowerAt(game, 0, 7) == distant.Attack,
            "both forecasts agree on the closing player and adjacent heroes only");
        var events = Pass(game);
        Check(events.Any(e => (string?)e!["name"] == "struck" && (int?)e["source"] == 63 &&
            (int?)e["amount"] == 5) && game.Entities[63].Attack == 4 && game.Entities[64].Attack == 3,
            "drum bonus expires immediately after combat");
        game = SkillField("DRUMMER", "FERRY", 3);
        Play(game, "R01", 0);
        Pass(game);
        var quick = game.Create(0, "PF1_R78", "hand");
        var interrupted = GameMatch.Predict(game.View(0), quick.Id, 2)!;
        Check(interrupted.Attacks.Single(a => a.Seat == 0 && a.Slot == 4).Amount == 4,
            "a quick action interrupts the closing pass in a forecast");
        Step(game, 0, new() { ["t"] = "play_card", ["card"] = quick.Id, ["slot"] = 2 });
        Pass(game);
        Check(!Pass(game).Any(e => (string?)e!["cardId"] == "PF1_HERO_DRUMMER" &&
            (string?)e["name"] == "skill_triggered"), "earlier pass does not earn a drum bonus");
        game = SkillField("DRUMMER", "FERRY", 3);
        game.Effects.Play(game.Create(1, "PF1_B03", "graveyard").Id);
        game.Effects.Respond(63);
        Play(game, "R01", 0);
        Pass(game);
        Check(PowerAt(game, 0, 3) == 3, "silenced drummer cannot strengthen a neighbor");
    }

    private static void FerryDuty()
    {
        var game = SkillField("FERRY", "DRUMMER");
        Play(game, "G74", 8);
        Check(game.Entities[64].Zone == "p0:fountain" && game.Entities[63].PassiveUses == 0,
            "a hero returns to the fountain without using the ferry");

        game = SkillField("FERRY", "DRUMMER");
        var token = Place(game, "BUD", 0, 1);
        Play(game, "G74", 1);
        Check(token.Zone == "p0:graveyard" && game.Entities[63].PassiveUses == 0, "a token cannot consume the ferry");
        Pass(game);
        int frog = game.Slots[0][1]!.Value;
        var devour = Play(game, "R44", 1);
        Check(game.Entities[frog].Zone == "p0:graveyard" && game.Entities[63].PassiveUses == 0 &&
            devour.Any(e => (string?)e!["reason"] == "devour"), "devour takes precedence");
        Pass(game);
        var eater = game.Entities[game.Slots[0][1]!.Value];
        var growth = (eater.Attack, eater.CurrentHealth);
        var replacement = game.Create(0, "PF1_G74", "hand");
        var forecast = GameMatch.Predict(game.View(0), replacement.Id, 1)!;
        Check(forecast.BeforeCombat.Any(e => (string?)e["name"] == "unit_bounced" &&
            (int?)e["target"] == eater.Id) && !forecast.Fallen.Contains(eater.Id) && eater.Slot == 1,
            "replacement predicts return, not death");
        var events = Step(game, 0, new() { ["t"] = "play_card", ["card"] = replacement.Id, ["slot"] = 1 });
        Check(eater.Zone == "p0:hand" && growth == (eater.Attack, eater.CurrentHealth) && eater.Enchantments.Count == 1 &&
            game.Entities[63].PassiveUses == 1 && game.View(1)["entities"]![eater.Id.ToString()] == null &&
            (int?)game.View(1)["entities"]!["63"]!["passiveUses"] == 1, "return preserves devoured stats and hides the new hand");
        var beats = BattleTimeline.Plan(events).Beats;
        Check(beats.Single(b => b.Kind == "unit_bounced").Begin < beats.Single(b => b.Kind == "unit_summoned").Begin,
            "the ferry clears the old slot first");
        Pass(game);
        game.Players[0].Crystals = 1;
        Play(game, "G74", 1);
        Check(replacement.Zone == "p0:graveyard", "second replacement destroys the old soldier");
        Pass(game);
        Pass(game);
        Check(game.Entities[63].PassiveUses == 0, "ferry reopens next round");
        game = SkillField("FERRY");
        var original = Place(game, "G02", 0, 0);
        game.Effects.Play(game.Create(1, "PF1_B03", "graveyard").Id);
        game.Effects.Respond(63);
        Play(game, "G74", 0);
        Check(original.Zone == "p0:graveyard" && game.Entities[63].PassiveUses == 0, "silence disables the ferry");
    }

    private static void HangingStars()
    {
        var game = SkillField("ORACLE");
        Check(game.Submit(0, Skill(63, 64)).Reason == "invalid_choice", "only enemy units can be marked");
        var events = Use(game, 66);
        var own = game.View(0);
        Check(game.Entities[66].Damage == 0 && JsonNode.DeepEquals(own["stars"], game.View(1)["stars"]) &&
            (int?)own["stars"]![0]!["slot"] == 4 && events.Any(e => (string?)e!["name"] == "star_marked"),
            "both seats see the occupied lane before any damage");
        game.Move(66, "board", 5);
        game.Bounce(63, game.Entities[63]);
        var alternate = Place(game, "R79", 1, 4);
        foreach (int seat in new[] { 0, 1 })
        {
            var forecast = GameMatch.Predict(game.View(seat))!;
            Check(forecast.Fallen.Contains(alternate.Id) && !forecast.Attacks.Any(a => a.Seat == 1 && a.Slot == 4),
                "replacement falls before attacking even after the caster leaves");
        }
        Pass(game);
        events = Pass(game);
        Check(game.View(0)["stars"] == null && alternate.Slot == null &&
            events.Any(e => (string?)e!["name"] == "star_fell" && (int?)e["target"] == alternate.Id) &&
            game.Entities[66].Damage == 0, "star follows the slot, not the first target");
        var beats = BattleTimeline.Plan(events).Beats;
        Check(beats.Single(b => b.Kind == "star_fell").End <= beats.First(b => b.Kind == "struck").Begin &&
            !beats.Any(b => b.Kind == "bolt" && b.Source == 63), "the falling star strikes independently of the hero");

        game = SkillField("ORACLE");
        Use(game, 66);
        Step(game, 1, new() { ["t"] = "shift", ["unit"] = 66, ["slot"] = 5 });
        var state = game.View(0);
        var empty = GameMatch.Predict(state)!;
        Check(empty.BeforeCombat.Any(e => (string?)e["name"] == "star_fell" && e["target"] == null) &&
            JsonNode.DeepEquals(state, game.View(0)), "empty star preview keeps real draws private");
        Pass(game);
        events = Pass(game);
        var draw = events.TakeWhile(e => (string?)e!["name"] != "struck")
            .Single(e => (string?)e!["name"] == "card_drawn")!;
        Check((int?)draw["player"] == game.Players[0].BaseId &&
            game.ProjectEvents(1, events).Where(e => (string?)e!["name"] == "card_drawn" &&
                (int?)e["player"] == game.Players[0].BaseId).All(e => e!["cardId"] == null),
            "empty lane awards one private card before strikes");

        game = SkillField("ORACLE");
        var shield = Place(game, "G07", 1, 0);
        Use(game, shield.Id);
        Pass(game);
        game.Effects.Play(game.Create(1, "PF1_B03", "graveyard").Id);
        game.Effects.Respond(63);
        Pass(game);
        Check(!shield.HasDivineShield && shield.Damage == 0, "silencing the caster cannot cancel the mark, a shield can");
        game = SkillField("ORACLE");
        var target = Place(game, "R02", 1, 0);
        Use(game, target.Id);
        Pass(game);
        game.Entities[63].SkillCooldown = 0;
        game.Entities[63].SkillUsed = false;
        Use(game, target.Id);
        var falls = GameMatch.Predict(game.View(1))!.BeforeCombat
            .Where(e => (string?)e["name"] == "star_fell").Select(e => (int?)e["target"]).ToArray();
        Check(falls.SequenceEqual([target.Id, null]), "successive stars see an earlier death in the same lane");
    }

    private static void RoadCards()
    {
        foreach (bool support in new[] { false, true })
        {
            var game = SupportBoard(support);
            var hero = Place(game, "HERO_CHARIOT", 0, 4);
            Place(game, "R71", 0, 3);
            var smith = Place(game, "R72", 0, 5);
            Check(hero.ArmorLeft == 3 && hero.Attack == 5 && smith.CurrentHealth == (support ? 5 : 3),
                "falcon and smith protect and sharpen the chariot");
            var guard = Place(game, "G03", 1, 5);
            Cast(game, "R74", smith.Id);
            Check(smith.Zone == "p0:hand" && guard.Damage == 3, "clear the road hits across the vacated slot");
            hero.SkillCooldown = 2;
            Cast(game, "R75", hero.Id);
            Check(hero.SkillCooldown == 1 && hero.ArmorLeft == 5, "quenched axle");
            int hand = game.Zones["p0:hand"].Count;
            Cast(game, "R77", guard.Id);
            Check(guard.Slot == 3 && guard.Damage == 5 && game.Zones["p0:hand"].Count == hand + (support ? 1 : 0),
                "lariat pulls two and blue adds a draw");
            int hp = game.Entities[game.Players[1].BaseId].CurrentHealth;
            Place(game, "R73", 0, 6);
            Check(game.Entities[game.Players[1].BaseId].CurrentHealth == hp - 3, "rhino can hit an open base");
            var blocked = Place(game, "HERO_DRUMMER", 0, 2);
            Place(game, "G03", 1, 2);
            Cast(game, "R76");
            Check(hero.Attack == 9 && blocked.Attack == 4, "only unopposed heroes breach the pass");

            game = SupportBoard(support);
            var drummer = Place(game, "HERO_DRUMMER", 0, 4);
            var other = Place(game, "HERO_FERRY", 0, 3);
            // The ferry is green. Remove it before testing the green support condition.
            var enemy = Place(game, "G03", 1, 2);
            var marten = Place(game, "R78", 0, 2);
            Check(marten.Definition!.Quick && enemy.Damage == 1, "bell marten keeps priority and pings the lane");
            Place(game, "R79", 0, 5);
            Check(drummer.ArmorLeft == 1 && other.ArmorLeft == 0, "guard grants armor only to adjacent heroes");
            Cast(game, "R81", drummer.Id);
            Cast(game, "R83", other.Id);
            Check(drummer.Attack == 5 && other.Attack == 4 && drummer.HasQuickstrike && other.HasQuickstrike &&
                !marten.HasQuickstrike && marten.Attack == 1, "adjacent hero formation excludes a minion");
            Cast(game, "R82", other.Id, drummer.Id);
            Check(drummer.Slot == 3 && other.Slot == 4 && drummer.Attack == 7 && other.Attack == 6 &&
                other.ArmorLeft == 1 && drummer.ArmorLeft == 0, "crossing standards swaps positions before aura recalculation");
            game.Move(other.Id, "fountain");
            var elephant = Place(game, "R80", 0, 4);
            Check(elephant.HasTaunt && drummer.ArmorLeft == (support ? 2 : 0), "green supports the taunting elephant");
            hand = game.Zones["p0:hand"].Count;
            Cast(game, "R84", drummer.Id);
            Check(drummer.ArmorLeft == (support ? 3 : 1) && game.Zones["p0:hand"].Count == hand + (support ? 1 : 0),
                "silent signal grants one armor, blue adds a draw");
        }
    }

    private static void RiverCards()
    {
        foreach (bool support in new[] { false, true })
        {
            var game = SupportBoard(support);
            var target = Place(game, "G03", 1, 3);
            var scout = Place(game, "G75", 0, 3);
            var frog = Place(game, "G74", 0, 4);
            Check(target.Damage == (support ? 3 : 1) && scout.MaxHealth == 4, "reed scout and frog entry effects");
            var tree = Place(game, "G76", 0, 5);
            Check(frog.ArmorLeft == 1 && frog.HasTaunt && scout.ArmorLeft == 0 && !scout.HasTaunt,
                "root guard taunts with immediate minions only");
            tree.Damage = 3;
            int hand = game.Zones["p0:hand"].Count;
            var turtle = Place(game, "G77", 0, 6);
            Check(tree.Damage == 1 && game.Zones["p0:hand"].Count == hand + 1, "tortoise heals and draws");
            Cast(game, "G79", frog.Id, scout.Id);
            Check(frog.Slot == 3 && scout.Slot == 4 && frog.MaxHealth == 4 && scout.MaxHealth == 6,
                "the two skiffs trade positions and grant permanent health");
            Cast(game, "G80", scout.Id);
            Check(frog.MaxHealth == 5 && scout.MaxHealth == 7 && tree.MaxHealth == 5 && turtle.MaxHealth == 5 &&
                game.Zones["p0:hand"].Count == hand + (support ? 2 : 1), "landing buffs a contiguous trio and blue draws");
        }
        var full = SkillField("FERRY");
        foreach (int lane in Enumerable.Range(0, 9).Where(i => full.Slots[0][i] == null)) Place(full, "G02", 0, lane);
        int old = full.Slots[0][6]!.Value;
        var spell = full.Create(0, "PF1_G78", "hand");
        var preview = GameMatch.Predict(full.View(0), spell.Id, choice: old)!;
        Check(preview.Summons.Values.Single() is { Slot: 6, Card: "PF1_BUD" } &&
            !preview.Fallen.Contains(old), "a full row allows a replacement summon");
        Cast(full, "G78", old);
        Check(full.Entities[old].Zone == "p0:hand" && full.Entities[full.Slots[0][6]!.Value].CardId == "PF1_BUD" &&
            full.Entities[63].PassiveUses == 0, "return to shore does not spend ferry duty");
    }

    private static void DrownedCityCards()
    {
        foreach (bool support in new[] { false, true })
        {
            var game = SupportBoard(support);
            var ward = Place(game, "R79", 1, 3);
            var ray = Place(game, "B71", 0, 3);
            Check(ward.Slot == 4 && ray.CurrentHealth == (support ? 4 : 2), "ray pushes and gains green support");
            Cast(game, "B75", ward.Id);
            Check(ward.ArmorLeft == 1 && ward.Damage == 1 && ward.IsFeeble == support, "needle pierces armor, red adds feeble");
            var other = Place(game, "G03", 1, 6);
            Cast(game, "B73", ward.Id, other.Id);
            Check(ward.Slot == 6 && other.Slot == 4, "astrolabe swaps two enemies");
            Cast(game, "B74", ward.Id);
            Check(ward.Slot == 5 && ward.Damage == 1 && other.Damage == 2, "a broken span hits new neighbors");
            int hand = game.Zones["p0:hand"].Count;
            Cast(game, "B76", ward.Id);
            Check(ward.Zone == "p1:hand" && game.Zones["p0:hand"].Count == hand + 1, "echo returns an enemy and draws");
            var oracle = Place(game, "HERO_ORACLE", 0, 6);
            oracle.SkillCooldown = 2;
            Cast(game, "B77");
            Check(oracle.SkillCooldown == 1 && other.Damage == 4 && ray.Damage == 0, "curtain accelerates allied heroes");
        }
        var field = SkillField("ORACLE");
        Place(field, "B72", 0, 1);
        Place(field, "B72", 0, 2);
        var marked = Place(field, "G02", 1, 1);
        Place(field, "G03", 1, 2);
        Use(field, marked.Id);
        Pass(field);
        var events = Pass(field);
        Check(events.TakeWhile(e => (string?)e!["name"] != "struck").Count(e =>
            (string?)e!["name"] == "card_drawn" && (int?)e["player"] == field.Players[0].BaseId) == 1,
            "stars fall before the unopposed hawk checks for a draw");
    }
}
