namespace Prismfront.Bot;

// Extra inputs for the optional larger value network. Offsets 176..211
// describe public resources. Only our side can populate 212..239.
internal static class HandFeatures
{
    internal const int Before = PositionFeatures.Size, After = Before + 16;
    internal const int Hand = After + 20, NextHand = Hand + 14, Size = NextHand + 14;

    internal static void HideCards(Span<float> row) => row[Hand..].Clear();

    internal static void Close(Span<float> row)
    {
        row[Before..After].Clear();
        row[Hand..NextHand].Clear();
    }

    private static int Color(string color) => color switch { "blue" => 1, "red" => 2, _ => 4 };

    // A coarse estimate of the value of leaving a passive ability online.
    private static float Power(string hero) => hero switch
    {
        "PF1_HERO_TEMPEST" or "PF1_HERO_GREEN" or "PF1_HERO_SPRING" => 1.3f,
        "PF1_HERO_FROST" or "PF1_HERO_ECLIPSE" or "PF1_HERO_FERRY" => 1.05f,
        "PF1_HERO_TIGER" or "PF1_HERO_BULL" or "PF1_HERO_RED" or "PF1_HERO_DUEL" or "PF1_HERO_DRUMMER" => .67f,
        _ => .3f
    };

    internal static void Write(GameMatch state, int side, int hand, Span<float> row,
        bool after, bool known, string reserve)
    {
        var player = state.Players[side];
        int colors = 0, heroes = 0, spells = 0, health = 0, attack = 0, charges = 0;
        int count = 0, blocked = 0, injured = 0, shield = 0, quick = 0;
        float power = 0;
        var slots = state.Slots[side];
        for (int lane = 0; lane < slots.Length; ++lane)
        {
            if (slots[lane] is not int id) continue;
            var unit = state.Entities[id];
            ++count;
            if (unit.IsHero)
            {
                health += unit.CurrentHealth + (after ? unit.Armor : unit.ArmorLeft);
                attack += unit.Attack;
                if (!unit.IsStunned)
                {
                    ++heroes;
                    colors |= Color(GameMatch.HeroColors[unit.CardId]);
                    power += Power(unit.CardId) * (unit.IsSilenced ? .5f : 1);
                    int ticks = after ? 1 : 0;
                    if (!unit.IsSilenced && unit.Definition!.Active is { } skill &&
                        unit.SkillCooldown <= ticks && (after || !unit.SkillUsed)) spells += skill.Cost;
                    if (!unit.IsSilenced && unit.CardId == "PF1_HERO_TEMPEST" && unit.PassiveCooldown <= ticks)
                        charges = 1 + unit.PassiveUses;
                }
            }
            if (unit.HasDivineShield) shield += unit.Attack;
            if (unit.HasQuickstrike) quick += unit.Attack;
            if (state.Slots[1 - side][lane] != null) ++blocked;
            if (unit.CurrentHealth <= 2) ++injured;
        }
        var fields = row[(after ? After : Before)..];
        fields[0] = power; fields[1] = spells; fields[2] = charges;
        fields[3] = health; fields[4] = attack; fields[5] = blocked;
        fields[6] = injured; fields[7] = shield; fields[8] = quick;
        if (!after)
        {
            fields[9] = player.TowerSkill == "purify" ? 1 : 0;
            fields[10] = player.TowerSkill == "shift" ? 1 : 0;
            fields[11] = player.TowerUses == 0 ? 1 : 0;
            fields[12] = slots.Length - count;
            fields[13] = Math.Min(6, hand) * power;
            fields[14] = state.Round <= 2 ? 1 : 0;
            fields[15] = heroes == 0 ? player.Crystals : 0;
        }
        else
        {
            int ready = 0, incoming = 0;
            float stock = 0;
            foreach (int id in state.Zones[side == 0 ? "p0:fountain" : "p1:fountain"])
            {
                var hero = state.Entities[id];
                if (hero.RespawnAt > state.Round + 1) continue;
                ++ready;
                incoming += hero.Attack;
                stock += Power(hero.CardId);
                colors |= Color(GameMatch.HeroColors[hero.CardId]);
            }
            // Before debut the public roster, but not the fountain, shows the third hero.
            if (state.Round == 1)
            {
                ++ready;
                incoming += GameMatch.Definitions[reserve].Stats.Attack;
                stock += Power(reserve);
                colors |= Color(GameMatch.HeroColors[reserve]);
            }
            fields[9] = ready; fields[10] = stock; fields[11] = incoming;
            fields[12] = ready + heroes;
            fields[13] = Math.Min(slots.Length, count + ready);
            fields[14] = ready + heroes == 0 ? 1 : 0;
            fields[15] = int.PopCount(colors);
            fields[16] = stock + power;
            fields[17] = Math.Max(0, count + ready - slots.Length);
            fields[18] = Math.Min(hand + 2, 6) * int.PopCount(colors);
            fields[19] = player.TowerSkill == "purify" ? 1 : 0;
        }

        if (!known) return;
        int budget = Math.Clamp(after ? player.CrystalCap + 1 : player.Crystals, 0, 30);
        WriteCards(state, side, colors, budget, row[(after ? NextHand : Hand)..]);
    }

    private static void WriteCards(GameMatch state, int side, int colors, int budget, Span<float> fields)
    {
        int usable = 0, affordable = 0, minions = 0, cost = 0, quick = 0, attack = 0, health = 0;
        // Bit i is set when a subset of compatible cards costs exactly i.
        uint sums = 1;
        foreach (int id in state.Zones[side == 0 ? "p0:hand" : "p1:hand"])
        {
            var card = state.Entities[id];
            var definition = card.Definition!;
            bool unlocked = true;
            foreach (string color in definition.Colors)
                if ((colors & Color(color)) == 0) unlocked = false;
            if (!unlocked) continue;
            ++usable;
            if (card.Cost > budget) continue;
            ++affordable;
            cost += card.Cost;
            sums |= sums << card.Cost;
            if (definition.Quick) ++quick;
            if (definition.Kind != "minion") continue;
            ++minions;
            attack += card.Attack;
            health += card.CurrentHealth;
        }
        int spend = System.Numerics.BitOperations.Log2(sums & ((1u << (budget + 1)) - 1));
        fields[0] = 1; fields[1] = usable; fields[2] = affordable; fields[3] = affordable > 0 ? 1 : 0;
        fields[4] = minions; fields[5] = affordable - minions; fields[6] = cost; fields[7] = spend;
        fields[8] = Math.Min(1, minions); fields[9] = quick; fields[10] = attack; fields[11] = health;
        fields[12] = budget - spend; fields[13] = Math.Min(3, affordable);
    }
}
