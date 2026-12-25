namespace Prismfront.Bot;

// Stable input layout for the PF1 value networks. Each seat has 96 features
// before combat and 64 after resolving combat. Only public information and
// zone sizes enter the model. The caller clears the two rows before use.
internal static class PositionFeatures
{
    internal const int HeroCount = 22, Size = 160, After = 96;
    private static readonly Dictionary<string, int> HeroIndex =
        DraftPlan.Heroes.Index().ToDictionary(x => x.Item, x => x.Index);

    // The closing pass hands over priority. Preserve the public deck count
    // and exclude unspent crystals and options that expire with the round.
    internal static void Close(Span<float> board)
    {
        int n = board.Length / 2;
        for (int i = 0; i < 2; ++i)
        {
            var side = board.Slice(i * n, n);
            if (n == HandFeatures.Size) HandFeatures.Close(side);
            side[..82].Clear();
            side[82] = 1 - side[82];
            side[83..95].Clear();
            side[(After + 29)..(After + 37)].Clear();
        }
    }

    internal static void Write(GameMatch state, int side, int hand, bool passed, Span<float> row, bool after = false)
    {
        var player = state.Players[side];
        int hp = state.Entities[player.BaseId].CurrentHealth;
        int mana = player.Crystals;
        int actors = 0, heroes = 0, casters = 0, colors = 0, ready = 0, stunned = 0;
        int attack = 0, activeAttack = 0, health = 0, armor = 0, face = 0, hitHero = 0;
        int minionAttack = 0, minionHealth = 0, minionArmor = 0;
        var fields = row[(after ? After : 0)..];
        foreach (int? slot in state.Slots[side])
        {
            if (slot is not int id) continue;
            var unit = state.Entities[id];
            if (unit.IsHero)
            {
                ++heroes;
                if (!unit.IsStunned)
                {
                    ++casters;
                    colors |= GameMatch.HeroColors[unit.CardId] switch { "blue" => 1, "red" => 2, _ => 4 };
                }
                int hero = HeroIndex[unit.CardId];
                fields[38 + hero] += unit.IsSilenced ? .4f : 1;
                if (!unit.IsSilenced && !unit.IsStunned && unit.Definition?.Active is { } skill &&
                    (after ? unit.SkillCooldown <= 1 : unit.SkillCooldown == 0 && !unit.SkillUsed && skill.Cost <= mana))
                {
                    ++ready;
                    if (!after) ++fields[60 + hero];
                }
                if (!unit.IsSilenced && unit.CardId == "PF1_HERO_TEMPEST") fields[37] += unit.PassiveUses;
            }
            else
            {
                minionAttack += unit.Attack;
                minionHealth += unit.CurrentHealth;
                minionArmor += unit.Armor;
            }
            if (unit.HasDivineShield) ++fields[20];
            if (unit.HasQuickstrike) ++fields[21];
            if (unit.IsFeeble) ++fields[22];
            if (unit.IsSilenced) ++fields[23];
            ++actors;
            attack += unit.Attack;
            health += unit.CurrentHealth;
            int protection = after ? unit.Armor : unit.ArmorLeft;
            armor += protection;
            if (unit.CurrentHealth + protection > 3) ++fields[24];
            if (unit.CurrentHealth > 1) ++fields[25];
            if (unit.IsStunned) { ++stunned; continue; }
            activeAttack += unit.Attack;
            var target = state.Entities[state.CombatTarget(unit)];
            if (target.IsBase) face += unit.Attack;
            if (target.IsHero) hitHero += unit.Attack;
        }
        // Use the same material and resource features for both combat snapshots.
        fields[0] = hp; fields[1] = Math.Min(hp, 15); fields[2] = Math.Min(hp, 5);
        fields[3] = heroes; fields[4] = casters; fields[5] = actors; fields[6] = int.PopCount(colors);
        fields[7] = ready; fields[8] = stunned; fields[9] = attack; fields[10] = activeAttack;
        fields[11] = health; fields[12] = armor; fields[13] = minionAttack; fields[14] = minionHealth;
        fields[15] = minionArmor; fields[16] = face; fields[17] = hitHero;
        fields[18] = heroes == 0 ? 1 : 0; fields[19] = casters == 0 ? 1 : 0;
        fields[26] = hand; fields[27] = Math.Min(3, hand); fields[28] = Math.Min(1, hand);
        fields[29] = Math.Min(4, mana); fields[30] = mana;
        fields[31] = casters == 0 ? 0 : Math.Min(mana, hand * 2);
        fields[32] = casters == 0 ? 0 : Math.Min(mana, hand * 4);
        fields[33] = Math.Min(4, mana) * int.PopCount(colors);
        fields[34] = hand * int.PopCount(colors);
        fields[35] = Math.Max(0, casters - 1);
        fields[36] = actors == state.Slots[side].Length ? 1 : 0;
        if (after)
        {
            row[156] = state.Winner is int winner && winner == side ? 1 : 0;
            row[157] = state.Winner is string ? 1 : 0;
            row[158] = hp < 1 ? 1 : 0;
            row[159] = state.Round;
        }
        else
        {
            row[82] = state.Priority == side ? 1 : 0;
            row[83] = passed && state.Priority == side ? 1 : 0;
            row[84] = state.Initiative == side ? 1 : 0;
            row[85] = player.QuickReady ? 1 : 0;
            row[86] = player.TowerUses;
            row[87] = player.TowerUses == 0 && GameMatch.TowerCosts[player.TowerSkill] <= mana ? 1 : 0;
            row[94] = mana == 0 ? 1 : 0;
            row[95] = state.ProjectedDeckCounts![side];
        }
    }
}
