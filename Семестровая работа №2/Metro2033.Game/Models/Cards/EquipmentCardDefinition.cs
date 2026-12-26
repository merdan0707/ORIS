namespace Metro2033.Game.Models;

public sealed class EquipmentCardDefinition
{
    public string CardId { get; set; } = string.Empty;
    public string BaseCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PropertyDescription { get; set; } = string.Empty;
    public int Strength { get; set; }
    public int Speed { get; set; }
    public string? BonusVsThreatType { get; set; }
    public int StrengthVsType { get; set; }
    public bool OneShot { get; set; }
}
