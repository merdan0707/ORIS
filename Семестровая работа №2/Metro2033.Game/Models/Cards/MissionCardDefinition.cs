namespace Metro2033.Game.Models;

public sealed class MissionCardDefinition
{
    public string CardId { get; set; } = string.Empty;
    public string BaseCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ConditionDescription { get; set; } = string.Empty;
    public string AbilityDescription { get; set; } = string.Empty;
    public int VictoryPoints { get; set; } = 1;
}
