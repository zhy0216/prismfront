using System.Text.Json.Serialization;

namespace Prismfront;

public sealed record RoundBuff(int Source, string Enchantment, HashSet<int> Recipients);

public sealed class Player(int baseId, string towerSkill = GameMatch.DefaultTowerSkill)
{
    public int BaseId { get; } = baseId;
    public int Crystals { get; set; }
    public int CrystalCap { get; set; }
    public int Fatigue { get; set; }
    public string TowerSkill { get; internal set; } = GameMatch.DeckTowerSkill(towerSkill);
    public int TowerUses { get; set; }
    public bool QuickReady { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RoundBuff>? RoundBuffs { get; internal set; }
}
