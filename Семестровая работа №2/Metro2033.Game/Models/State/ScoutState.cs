namespace Metro2033.Game.Models;

public sealed class ScoutState
{
    public string? ThreatCardId { get; set; }

    public int ScoutedRound { get; set; }

    public bool IsAvailable =>
        ThreatCardId is not null;
}