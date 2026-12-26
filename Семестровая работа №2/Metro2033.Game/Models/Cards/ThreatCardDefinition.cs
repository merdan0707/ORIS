using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class ThreatCardDefinition
{
    public string CardId { get; set; } = string.Empty;
    public string BaseCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ThreatType Type { get; set; }
    public int Strength { get; set; }
    public int? BonusStrength { get; set; }
    public bool? BonusIfStationHasTransfer { get; set; }
    public string RewardDescription { get; set; } = string.Empty;
}
