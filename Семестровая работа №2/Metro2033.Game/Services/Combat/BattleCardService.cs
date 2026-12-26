using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class BattleCardService
{
    public BattleCardDeal Deal(IReadOnlyCollection<BattleCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        if (cards.Count != 7)
        {
            throw new ArgumentException(
                "Боевая колода должна содержать ровно 7 карт.",
                nameof(cards));
        }

        if (cards.Any(card =>
                card is null ||
                string.IsNullOrWhiteSpace(card.CardId)))
        {
            throw new ArgumentException(
                "В колоде содержится недопустимая карта.",
                nameof(cards));
        }

        if (cards.Select(card => card.CardId).Distinct().Count() != 7)
        {
            throw new ArgumentException(
                "Идентификаторы боевых карт должны быть уникальными.",
                nameof(cards));
        }

        List<BattleCard> shuffledCards = cards.ToList();

        for (int i = shuffledCards.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);

            (shuffledCards[i], shuffledCards[j]) =
                (shuffledCards[j], shuffledCards[i]);
        }

        return new BattleCardDeal
        {
            AttackerHand = shuffledCards.Take(3).ToList(),
            DefenderHand = shuffledCards.Skip(3).Take(3).ToList(),
            HiddenCard = shuffledCards[6]
        };
    }
}