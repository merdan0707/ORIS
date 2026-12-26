using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class PendingBattleState
{
    public int AttackerPlayerId { get; set; }
    public int DefenderPlayerId { get; set; }
    public int TargetStationId { get; set; }
    public bool IsHeroTarget { get; set; }
    public string AttackerMode { get; set; } = "army";
    public string DefenderMode { get; set; } = "army";
    public bool DefenderMustChooseMode { get; set; }

    /// <summary>Участник, который сейчас объявляет модификаторы боя в окне W2.</summary>
    public int? CombatModifierChooserPlayerId { get; set; }
    public CombatType CombatType { get; set; }
    public int AttackerBaseStrength { get; set; }
    public int DefenderBaseStrength { get; set; }
    public BattleCardDeal Deal { get; set; } = new();

    // A battle may pause after the cards are revealed while a player chooses
    // equipment affected by the result. These fields keep that choice
    // authoritative on the server and synchronized to every client.
    public string? PendingEquipmentChoiceKind { get; set; }
    public bool PendingEquipmentChoiceOptional { get; set; }
    public int? PendingEquipmentChooserPlayerId { get; set; }
    public int? PendingEquipmentOwnerPlayerId { get; set; }
    public string? PendingTransferCardId { get; set; }
}
