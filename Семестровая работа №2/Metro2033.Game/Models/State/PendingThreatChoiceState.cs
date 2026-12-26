namespace Metro2033.Game.Models.State;

/// <summary>Серверное ожидание решения игрока при просмотре карт угроз перед атакой.</summary>
public sealed class PendingThreatChoiceState
{
    public int PlayerId { get; set; }
    public int StationId { get; set; }
    public string AttackMode { get; set; } = "hero";
    public string PaymentResource { get; set; } = "Ammo";
    public string ChoiceKind { get; set; } = string.Empty;
    public List<string> CandidateCardIds { get; set; } = new();
}
