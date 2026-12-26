using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class MissionDeckService
{
    private readonly Random _random;

    public MissionDeckService(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public bool TryInitializeDeck(
        GameState gameState,
        IReadOnlyDictionary<string, MissionCardDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        return TryInitializeDeck(gameState.MissionDeck, catalog);
    }

    public bool TryInitializeDeck(
        MissionDeckState deck,
        IReadOnlyDictionary<string, MissionCardDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(catalog);

        if (deck.DrawPile is null ||
            deck.DiscardPile is null ||
            deck.DrawPile.Count > 0 ||
            deck.DiscardPile.Count > 0)
        {
            return false;
        }

        var catalogService = new MissionCatalogService();

        if (!catalogService.IsValid(catalog))
        {
            return false;
        }

        var cards = catalog.Keys.ToList();

        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }

        deck.DrawPile.AddRange(cards);

        return true;
    }

    public bool TryDrawCards(
        MissionDeckState deck,
        int count,
        out List<string> cards)
    {
        ArgumentNullException.ThrowIfNull(deck);

        cards = new();

        if (count <= 0)
            return false;

        // Mission rules allow drawing fewer than two cards when the deck
        // and discard pile together contain only one available card.
        while (cards.Count < count)
        {
            if (deck.DrawPile.Count == 0)
                ShuffleDiscardIntoDrawPile(deck);

            if (deck.DrawPile.Count == 0)
                break;

            string cardId = deck.DrawPile[0];
            deck.DrawPile.RemoveAt(0);
            cards.Add(cardId);
        }

        return cards.Count > 0;
    }

    public void Discard(MissionDeckState deck, string cardId)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        deck.DiscardPile.Insert(0, cardId);
    }

    public void ShuffleDiscardIntoDrawPile(MissionDeckState deck)
    {
        ArgumentNullException.ThrowIfNull(deck);

        deck.DrawPile.AddRange(deck.DiscardPile);
        deck.DiscardPile.Clear();

        for (int i = deck.DrawPile.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);

            (deck.DrawPile[i], deck.DrawPile[j]) =
                (deck.DrawPile[j], deck.DrawPile[i]);
        }
    }
}
