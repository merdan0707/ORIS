using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class BattleCardBonusService
{
    public int GetBonus(
        BattleCard selectedCard,
        BattleCard opponentCard)
    {
        ArgumentNullException.ThrowIfNull(selectedCard);
        ArgumentNullException.ThrowIfNull(opponentCard);

        if (!Enum.IsDefined(selectedCard.Type) ||
            !Enum.IsDefined(opponentCard.Type))
        {
            throw new ArgumentException(
                "Invalid battle card type.");
        }

        return opponentCard.Type switch
        {
            BattleCardType.Attack =>
                selectedCard.BonusAgainstAttack ?? selectedCard.Bonus,

            BattleCardType.Defense =>
                selectedCard.BonusAgainstDefense ?? selectedCard.Bonus,

            BattleCardType.Maneuver =>
                selectedCard.Bonus,

            _ => throw new ArgumentOutOfRangeException()
        };
    }
}