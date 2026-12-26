namespace Metro2033.Game.Models.State;

/// <summary>Server-authoritative decision offered after a successful station attack.</summary>
public sealed class PendingStationCaptureState
{
    public int AttackerPlayerId { get; set; }
    public int TargetStationId { get; set; }
    public int? PreviousOwnerPlayerId { get; set; }
    public string AttackMode { get; set; } = "army";
    public bool WasNeutral { get; set; }
}
