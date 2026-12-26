namespace Metro2033.Game.Models;

public sealed class PlayerMissionState
{
    public List<string> ActiveMissionCardIds { get; set; } = new();

    public List<string> CompletedMissionCardIds { get; set; } = new();
    
    public Dictionary<string, int> LastAbilityUsedRoundByCardId { get; set; } = new();
    
    public List<string> PendingCardIds { get; set; } = new();
}