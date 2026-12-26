using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class BattleCardSelectionService
{
    public bool TrySelectCard(
        BattleCardDeal deal,
        BattleSide side,
        string cardId)
    {
        ArgumentNullException.ThrowIfNull(deal);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        if (deal.AreCardsRevealed || !Enum.IsDefined(side))
            return false;

        List<BattleCard> hand = side switch
        {
            BattleSide.Attacker => deal.AttackerHand,
            BattleSide.Defender => deal.DefenderHand,
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };

        if (hand.All(card => card.CardId != cardId))
            return false;

        if (side == BattleSide.Attacker)
        {
            if (deal.AttackerSelectedCardId is not null)
                return false;

            deal.AttackerSelectedCardId = cardId;
        }
        else
        {
            if (deal.DefenderSelectedCardId is not null)
                return false;

            deal.DefenderSelectedCardId = cardId;
        }

        return true;
    }

    public bool TryRevealCards(
        BattleCardDeal deal,
        out BattleCardSelectionResult? result)
    {
        ArgumentNullException.ThrowIfNull(deal);

        result = null;

        if (deal.AreCardsRevealed ||
            deal.AttackerSelectedCardId is null ||
            deal.DefenderSelectedCardId is null)
        {
            return false;
        }

        BattleCard? attackerCard = deal.AttackerHand
            .FirstOrDefault(card =>
                card.CardId == deal.AttackerSelectedCardId);

        BattleCard? defenderCard = deal.DefenderHand
            .FirstOrDefault(card =>
                card.CardId == deal.DefenderSelectedCardId);

        if (attackerCard is null || defenderCard is null)
            return false;

        deal.AreCardsRevealed = true;

        result = new BattleCardSelectionResult
        {
            AttackerCard = attackerCard,
            DefenderCard = defenderCard
        };

        return true;
    }
}