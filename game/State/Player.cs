namespace Prismfront;

public sealed class Player(int baseId)
{
    public int BaseId { get; } = baseId;
    public int Crystals { get; set; }
    public int CrystalCap { get; set; }
    public int Fatigue { get; set; }
    public Dictionary<string, int> TowerUses { get; } = [];
    public bool QuickReady { get; set; }
}
