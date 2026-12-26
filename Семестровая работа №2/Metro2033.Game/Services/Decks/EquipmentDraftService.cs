
using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class EquipmentDraftService
{
    private readonly EquipmentDeckService _equipmentDeckService;
    private readonly HeroEquipmentService _heroEquipmentService;

    public EquipmentDraftService(
        EquipmentDeckService equipmentDeckService,
        HeroEquipmentService heroEquipmentService)
    {
        ArgumentNullException.ThrowIfNull(equipmentDeckService);
        ArgumentNullException.ThrowIfNull(heroEquipmentService);

        _equipmentDeckService = equipmentDeckService;
        _heroEquipmentService = heroEquipmentService;
    }

    public bool TryCreateDrafts(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        if (gameState.IsFinished ||
            gameState.CurrentPhase != GamePhase.RoundEnd ||
            gameState.CurrentStage != GameStage.First ||
            gameState.PendingEquipmentDrafts.Count > 0 ||
            gameState.Players.Count is < 2 or > 6)
        {
            return false;
        }

        // Единый порядок во всех последовательных действиях партии:
        // по PlayerId, начиная с FirstPlayerId. Не полагаемся на порядок
        // элементов в Players после загрузки сохранённого состояния.
        PlayerGameState[] orderedPlayers = gameState.Players
            .OrderBy(player => player.PlayerId)
            .ToArray();

        if (orderedPlayers.Select(player => player.PlayerId).Distinct().Count() !=
            orderedPlayers.Length)
        {
            return false;
        }

        int firstPlayerIndex = Array.FindIndex(
            orderedPlayers,
            player => player.PlayerId == gameState.FirstPlayerId);

        if (firstPlayerIndex < 0)
            return false;

        int availableCards =
            gameState.EquipmentDeck.DrawPile.Count +
            gameState.EquipmentDeck.DiscardPile.Count;

        if (availableCards < gameState.Players.Count * 2)
            return false;

        if (!_equipmentDeckService.TryDrawCards(
                gameState.EquipmentDeck,
                gameState.Players.Count * 2,
                out List<string> cards))
        {
            return false;
        }

        // Формируем порядок от первого игрока
        for (int i = 0; i < orderedPlayers.Length; i++)
        {
            int playerIndex =
                (firstPlayerIndex + i) % orderedPlayers.Length;

            PlayerGameState player = orderedPlayers[playerIndex];

            gameState.PendingEquipmentDrafts.Add(
                new EquipmentDraft
                {
                    PlayerId = player.PlayerId,
                    CardIds = cards
                        .Skip(i * 2)
                        .Take(2)
                        .ToList()
                });
        }

        return true;
    }
    
    public bool TryChooseCard(
        GameState gameState,
        int playerId,
        string selectedCardId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedCardId);

        if (gameState.IsFinished ||
            gameState.CurrentPhase != GamePhase.RoundEnd ||
            gameState.CurrentStage != GameStage.Second)
        {
            return false;
        }

        EquipmentDraft? draft =
            gameState.PendingEquipmentDrafts.FirstOrDefault();

        if (draft is null ||
            draft.CardIds is null ||
            draft.CardIds.Count != 2 ||
            draft.CardIds.Any(string.IsNullOrWhiteSpace) ||
            draft.CardIds.Distinct(StringComparer.Ordinal).Count() != 2 ||
            draft.PlayerId != playerId ||
            !draft.CardIds.Contains(selectedCardId, StringComparer.Ordinal))
        {
            return false;
        }

        PlayerGameState? player = gameState.Players
            .FirstOrDefault(p => p.PlayerId == playerId);

        if (player is null)
            return false;

        string discardedCardId = draft.CardIds
            .First(cardId => cardId != selectedCardId);

        if (!_heroEquipmentService.TryAddEquipment(
                gameState,
                player,
                selectedCardId))
        {
            return false;
        }

        _equipmentDeckService.Discard(
            gameState.EquipmentDeck,
            discardedCardId);

        gameState.PendingEquipmentDrafts.Remove(draft);

        return true;
    }
}
