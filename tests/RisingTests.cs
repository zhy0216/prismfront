using System.Text.Json.Nodes;

namespace Prismfront;

public static partial class EffectsTests
{
    private static void Rising()
    {
        ScarsAndHealing();
        MovingHeroesAndMinions();
        HoldingTheLine();
        SeedsAndLightning();
        ClearingALane();
        LateGameSpells();
    }

    private static void ScarsAndHealing()
    {
        var game = SkillField("TIGER", "HERBALIST");
        var tiger = game.Entities[63];
        Cast(game, "R40", tiger.Id);
        Check(tiger.Attack == tiger.BaseStats.Attack + 4 && tiger.Damage == 1 && tiger.MaxHealth == tiger.BaseStats.Health + 1,
            "the pact's piercing wound activates the tiger's aura");
        Cast(game, "R69", tiger.Id);
        Check(game.Entities[66].Slot == null && tiger.Damage == 4, "the lethal duel still gets a reply");
        Use(game, tiger.Id, 64);
        Check(tiger.Damage == 2 && tiger.Attack == tiger.BaseStats.Attack + 4, "partial healing preserves rage");
        Cast(game, "G42", tiger.Id);
        Check(tiger.Damage == 0 && tiger.Attack == tiger.BaseStats.Attack + 3,
            "full healing ends rage, keeping the pact and red support");
        var patient = Place(game, "G37", 0, 1);
        patient.Damage = 1;
        game.Effects.TriggerEvent("combat_ended");
        Check(patient.Damage == 0 && patient.Attack == patient.BaseStats.Attack + 1,
            "the herbalist grows the bear before it heals");

        game = SkillField("ECLIPSE");
        var victim = Place(game, "G02", 1, 3);
        var hand = game.Zones["p0:hand"];
        int before = hand.Count;
        Cast(game, "B38", victim.Id);
        Check(hand.Count == before && victim.Damage == 2, "a new wound cannot pay for its own draw");
        var preview = GameMatch.Predict(game.View(0))!;
        game.Effects.TriggerEvent("combat_began");
        Check(preview.Fallen.Contains(victim.Id) && victim.Slot == null && game.Entities[66].Damage == 0,
            "eclipse finishes only wounded enemies before attacks");
    }

    private static void MovingHeroesAndMinions()
    {
        var game = SkillField("RIDER", "HERON");
        var rider = game.Entities[63];
        var egret = Place(game, "G44", 0, 2);
        Step(game, 0, new() { ["t"] = "shift", ["unit"] = rider.Id, ["slot"] = egret.Slot });
        Check(game.Priority == 1 && rider.Slot == 2 && rider.Attack == 4 && egret.Slot == 4 &&
            egret.Attack == 3 && egret.Armor == 1, "a swap into an empty lane still triggers both minion movement bonuses");
        game.Effects.Expire("end_of_round");
        Check(rider.Attack == 4 && egret.Attack == 3 && egret.MaxHealth == 5, "only the minion growth lasts");
        Place(game, "G01", 0, 3);
        Cast(game, "R46", rider.Id);
        Check(rider.Slot == 2 && rider.Attack == 4, "a blocked shift gives no movement bonus");
    }

    private static void HoldingTheLine()
    {
        var game = SkillField("BULL", "SHELL", 5, "CLOCK");
        game.Move(65, "board", 3);
        Place(game, "G01", 1, 3);
        Place(game, "G01", 1, 5);
        var bull = game.Entities[63];
        Cast(game, "B56", bull.Id);
        Use(game);
        Check(bull.ArmorLeft == bull.BaseStats.Armor + 6 && bull.HasTaunt, "watch, shell and skill armor stack");
        var preview = GameMatch.Predict(game.View(0))!;
        game.ResolveRound();
        Check(bull.Damage == 0 && !bull.HasTaunt && game.Entities[game.Players[1].BaseId].Damage == 6 &&
            preview.BaseDamage[1] == 6, "three blocked attacks still trigger siege three times");
        Check(bull.SkillCooldown == 1, "the adjacent keeper cools the skill before natural recovery");
        Cast(game, "B52", bull.Id);
        Check(!bull.SkillUsed && bull.SkillCooldown == 0, "the hourglass clears the last round without banking a charge");
    }

    private static void SeedsAndLightning()
    {
        var game = SkillField("STAG", "TEMPEST");
        Play(game, "G61");
        var buds = game.Slots[0].Take(2).Select(id => game.Entities[id!.Value]).ToArray();
        Check(buds.All(b => b.CardId == "PF1_BUD" && b.Attack == 1) && game.Entities[67].Damage == 1 &&
            game.Entities[64].PassiveUses == 1, "one spell summons two saplings and triggers lightning once");
        Pass(game);
        Use(game, buds[0].Id);
        var tree = game.Entities[game.Slots[0][0]!.Value];
        Check(tree.CardId == "PF1_TREE" && tree.HasTaunt && tree.Attack == 3 && tree.MaxHealth == 5 &&
            buds[0].Slot == null && buds[1].Slot == 1, "rooting replaces only the chosen sapling");
    }

    private static void ClearingALane()
    {
        var game = SkillField("LIONESS");
        var scout = Place(game, "R64", 0, 1);
        Check(scout.Attack == 3, "the lion gains attack in an open lane");
        var blocker = Place(game, "G03", 1, 1);
        Check(scout.Attack == 2, "a blocker interrupts the open-lane aura");
        Cast(game, "R68", blocker.Id);
        Check(blocker.Zone == "p1:hand" && scout.Attack == 3 && game.Entities[2].Damage == 3,
            "bouncing the blocker restores the aura and damages the enemy base");
    }

    private static void LateGameSpells()
    {
        var game = new GameMatch();
        var ally = Place(game, "G02", 0, 0);
        var tortoise = Place(game, "G13", 1, 1);
        var token = Place(game, "WOLF", 1, 2);
        Cast(game, "B62");
        Check(tortoise.Damage == 5 && tortoise.ArmorLeft == 3 && token.Slot == null && ally.Damage == 0,
            "the eight-crystal storm pierces enemy armor without damaging allies");
    }
}
