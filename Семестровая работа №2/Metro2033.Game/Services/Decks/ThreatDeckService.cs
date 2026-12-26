
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class ThreatDeckService
{
    public const int ExpectedThreatCardCountPerStage = 18;

    private readonly Random _random;

    public ThreatDeckService(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }
    
    public bool TryInitializeDeck(
        GameState gameState,
        IReadOnlyDictionary<string, ThreatCardDefinition> definitions,
        ThreatCatalogService catalogService,
        bool secondStage)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        ThreatDeckState deck = secondStage
            ? gameState.SecondStageThreatDeck
            : gameState.ThreatDeck;

        return TryInitializeDeck(deck, definitions, catalogService);
    }
    
    public bool TryInitializeDeck(
        ThreatDeckState deck,
        IReadOnlyDictionary<string, ThreatCardDefinition> definitions,
        ThreatCatalogService catalogService)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(catalogService);

        if (!catalogService.IsValid(definitions))
            return false;

        return TryInitializeDeck(deck, definitions.Keys.ToList());
    }
    
    public bool TryInitializeDeck(
        ThreatDeckState deck,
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

        if (cardIds.Count != ExpectedThreatCardCountPerStage ||
            cardIds.Any(string.IsNullOrWhiteSpace) ||
            cardIds.Distinct().Count() != ExpectedThreatCardCountPerStage)
        {
            return false;
        }

        List<string> cards = cardIds.ToList();

        Shuffle(cards);

        deck.DrawPile.AddRange(cards);

        return true;
    }

    public bool TryDrawTop(
        ThreatDeckState deck,
        out string? cardId)
    {
        ArgumentNullException.ThrowIfNull(deck);

        cardId = null;

        if (deck.DrawPile.Count == 0 && deck.DiscardPile.Count > 0)
        {
            deck.DrawPile.AddRange(deck.DiscardPile);
            deck.DiscardPile.Clear();
            Shuffle(deck.DrawPile);
        }

        if (deck.DrawPile.Count == 0)
            return false;

        cardId = deck.DrawPile[0];
        deck.DrawPile.RemoveAt(0);

        return true;
    }

    public void ReturnToTop(
        ThreatDeckState deck,
        string cardId)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        deck.DrawPile.Insert(0, cardId);
    }

    public void ReturnToBottom(
        ThreatDeckState deck,
        string cardId)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);

        deck.DrawPile.Add(cardId);
    }

    private void Shuffle(List<string> cards)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);

            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
    
    public bool TryInitializeBothStages(
        GameState gameState,
        IReadOnlyDictionary<string, ThreatCardDefinition> firstStageDefinitions,
        IReadOnlyDictionary<string, ThreatCardDefinition> secondStageDefinitions,
        ThreatCatalogService catalogService)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(firstStageDefinitions);
        ArgumentNullException.ThrowIfNull(secondStageDefinitions);
        ArgumentNullException.ThrowIfNull(catalogService);

        if (gameState.ThreatDeck is null ||
            gameState.SecondStageThreatDeck is null)
        {
            return false;
        }

        if (!catalogService.IsValidPair(
                firstStageDefinitions,
                secondStageDefinitions))
        {
            return false;
        }

        if (gameState.ThreatDeck.DrawPile is null ||
            gameState.ThreatDeck.DiscardPile is null ||
            gameState.SecondStageThreatDeck.DrawPile is null ||
            gameState.SecondStageThreatDeck.DiscardPile is null)
        {
            return false;
        }

        if (gameState.ThreatDeck.DrawPile.Count != 0 ||
            gameState.ThreatDeck.DiscardPile.Count != 0 ||
            gameState.SecondStageThreatDeck.DrawPile.Count != 0 ||
            gameState.SecondStageThreatDeck.DiscardPile.Count != 0)
        {
            return false;
        }

        bool firstInitialized = TryInitializeDeck(
            gameState.ThreatDeck,
            firstStageDefinitions,
            catalogService);

        if (!firstInitialized)
            return false;

        return TryInitializeDeck(
            gameState.SecondStageThreatDeck,
            secondStageDefinitions,
            catalogService);
    }
}
