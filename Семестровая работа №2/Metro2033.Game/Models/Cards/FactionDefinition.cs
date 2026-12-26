using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class FactionDefinition
{
    public string FactionId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public List<int> HomeStationIds { get; set; } = new();

    public int StartingArmyBonus { get; set; }

    public Dictionary<ResourceType, int> StartingResources { get; set; } = new();

    public List<string> StartingEquipmentCardIds { get; set; } = new();

    public List<string> StartingMissionCardIds { get; set; } = new();
}