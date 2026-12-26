
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class EquipmentDeckService
{
    public const int ExpectedEquipmentCardCount = 18;

    private readonly Random _random;

    public EquipmentDeckService(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }
    
    public bool TryInitializeDeck(
        GameState gameState,
        IReadOnlyDictionary<string, EquipmentCardDefinition> definitions,
        EquipmentCatalogService catalogService)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        return TryInitializeDeck(
            gameState.EquipmentDeck,
            definitions,
            catalogService);
    }

    public bool TryInitializeDeck(
        EquipmentDeckState deck,
        IReadOnlyDictionary<string, EquipmentCardDefinition> definitions,
        EquipmentCatalogService catalogService)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(catalogService);

        if (!catalogService.IsValid(definitions))
            return false;

        return TryInitializeDeck(deck, definitions.Keys.ToList());
    }


    public bool TryInitializeDeck(
        GameState gameState,
        IReadOnlyCollection<string> cardIds)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        return TryInitializeDeck(gameState.EquipmentDeck, cardIds);
    }

    public bool TryInitializeDeck(
        EquipmentDeckState deck,
        IReadOnlyCollection<string> cardIds)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(cardIds);

        if (deck.DrawPile is null ||
            deck.DiscardPile is null ||
            deck.DrawPile.Count != 0 ||
            deck.DiscardPile.Count != 0)
        {
            return false;
        }

        if (cardIds.Count != ExpectedEquipmentCardCount ||
            cardIds.Any(string.IsNullOrWhiteSpace) ||
            cardIds.Distinct().Count() != ExpectedEquipmentCardCount)
        {
            return false;
        }

        List<string> cards = cardIds.ToList();

        Shuffle(cards);

        deck.DrawPile.AddRange(cards);

        return true;
    }

    public bool TryDrawTop(
        EquipmentDeckState deck,
        out string? cardId)
    {
        bool success = TryDrawCards(deck, 1, out List<string> cards);

        cardId = success ? cards[0] : null;

        return success;
    }

    public bool TryDrawCards(
        EquipmentDeckState deck,
        int count,
        out List<string> cards)
    {
        ArgumentNullException.ThrowIfNull(deck);

        cards = new List<string>();

        if (count <= 0 ||
            deck.DrawPile.Count + deck.DiscardPile.Count < count)
        {
            return false;
        }

        while (cards.Count < count)
        {
            if (deck.DrawPile.Count == 0)
                ShuffleDiscardIntoDrawPile(deck);

            if (deck.DrawPile.Count == 0)
                return false;

            string cardId = deck.DrawPile[0];

            deck.DrawPile.RemoveAt(0);
            cards.Add(cardId);
        }

        return true;
    }

    public void Discard(EquipmentDeckState deck, string cardId)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        deck.DiscardPile.Insert(0, cardId);
    }

    public void ShuffleDiscardIntoDrawPile(EquipmentDeckState deck)
    {
        ArgumentNullException.ThrowIfNull(deck);

        if (deck.DiscardPile.Count == 0)
            return;

        deck.DrawPile.AddRange(deck.DiscardPile);
        deck.DiscardPile.Clear();

        Shuffle(deck.DrawPile);
    }

    private void Shuffle(List<string> cards)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);

            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}
