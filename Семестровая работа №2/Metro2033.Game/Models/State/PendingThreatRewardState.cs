namespace Metro2033.Game.Models.State;

public sealed class PendingThreatRewardState
{
    public int PlayerId { get; set; }
    public string RewardType { get; set; } = string.Empty;
    public int Amount { get; set; } = 1;
}
