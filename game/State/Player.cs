namespace Prismfront;

public sealed class Player(int baseId)
{
    public int BaseId { get; } = baseId;
    public int Crystals { get; set; }
    public int CrystalCap { get; set; }
    public int Fatigue { get; set; }
    public bool Shifted { get; set; }
}
