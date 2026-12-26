namespace Metro2033.Game.Models;

public sealed class BattleCardDeal
{
    public List<BattleCard> AttackerHand { get; set; } = new();

    public List<BattleCard> DefenderHand { get; set; } = new();

    public BattleCard HiddenCard { get; set; } = new();
    
    public string? AttackerSelectedCardId { get; set; }
    public string? DefenderSelectedCardId { get; set; }

    public bool AreCardsRevealed { get; set; }
}