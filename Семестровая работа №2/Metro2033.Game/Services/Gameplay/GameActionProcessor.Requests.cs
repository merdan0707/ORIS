
namespace Metro2033.Game.Services.Gameplay;

// Контракты payload (JSON). Совпадают с описанием в GameActionTypes.

public sealed partial class GameActionProcessor
{
    private sealed class PurchaseRequest
    {
        public string CardId { get; set; } = string.Empty;
        public string? DiscardCardId { get; set; }
    }

    private sealed class MissionAbilityRequest
    {
        public string CardId { get; set; } = string.Empty;
        public int TargetPlayerId { get; set; }
        public int TargetStationId { get; set; }
    }

    private sealed class AttackHeroRequest
    {
        public int TargetPlayerId { get; set; }
        public string PaymentResource { get; set; } = "Ammo";
    }

    private sealed class ExchangeRequest
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public int Amount { get; set; }
    }

    private sealed class AttackRequest
    {
        public int StationId { get; set; }
        public string Mode { get; set; } = "army";
        public string Defense { get; set; } = "army";
        public string PaymentResource { get; set; } = "Ammo";
        public bool UseGrenade { get; set; }
    }

    private sealed class ThreatDefenseRequest
    {
        public int StationId { get; set; }
        public string DefenseMode { get; set; } = "army";
    }

    private sealed class PolisProductionRequest
    {
        public int StationId { get; set; }
        public string Resource { get; set; } = string.Empty;
    }

    private sealed class ThreatRewardRequest
    {
        public string Resource { get; set; } = "Ammo";
        public int OpponentPlayerId { get; set; }
        public int StationId { get; set; }
        public string Choice { get; set; } = string.Empty;
        public string CardId { get; set; } = string.Empty;
        public string? DiscardCardId { get; set; }
    }
}