using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class HeroEquipmentService
{
    private static int GetMaxEquipmentCards(GameState gameState, PlayerGameState player)
    {
        ArgumentNullException.ThrowIfNull(gameState);

        int limit = gameState.CurrentStage switch
        {
            GameStage.First => 2,
            GameStage.Second => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(gameState.CurrentStage))
        };
        return limit + (player.Hero.HeroId == "melnik" ? 1 : 0);
    }

    private static bool TryDiscardEquipment(
        GameState gameState,
        PlayerGameState player,
        string equipmentCardId)
    {
        if (!player.EquipmentCardIds.Remove(equipmentCardId))
            return false;

        gameState.EquipmentDeck.DiscardPile.Insert(0, equipmentCardId);

        return true;
    }

    public bool TryAddEquipment(
        GameState gameState,
        PlayerGameState player,
        string equipmentCardId,
        string? equipmentCardIdToDiscard = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentException.ThrowIfNullOrWhiteSpace(equipmentCardId);

        int limit = GetMaxEquipmentCards(gameState, player);

        if (player.EquipmentCardIds.Count > limit ||
            player.EquipmentCardIds.Contains(equipmentCardId))
        {
            return false;
        }

        if (player.EquipmentCardIds.Count == limit)
        {
            if (string.IsNullOrWhiteSpace(equipmentCardIdToDiscard) ||
                equipmentCardIdToDiscard == equipmentCardId ||
                !player.EquipmentCardIds.Contains(equipmentCardIdToDiscard))
            {
                return false;
            }

            if (!TryDiscardEquipment(
                gameState,
                player,
                equipmentCardIdToDiscard))
            {
                return false;
            }
        }
        else if (equipmentCardIdToDiscard is not null)
        {
            return false;
        }

        player.EquipmentCardIds.Add(equipmentCardId);
        return true;
    }

    public bool TryRemoveEquipment(
        GameState gameState,
        PlayerGameState player,
        string equipmentCardId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentException.ThrowIfNullOrWhiteSpace(equipmentCardId);

        return TryDiscardEquipment(
            gameState,
            player,
            equipmentCardId);
    }

    public bool TryTransferEquipment(
        GameState gameState,
        PlayerGameState fromPlayer,
        PlayerGameState toPlayer,
        string equipmentCardId,
        string? equipmentCardIdToDiscard = null)
    {
        ArgumentNullException.ThrowIfNull(fromPlayer);
        ArgumentNullException.ThrowIfNull(toPlayer);
        ArgumentException.ThrowIfNullOrWhiteSpace(equipmentCardId);

        int limit = GetMaxEquipmentCards(gameState, toPlayer);

        if (fromPlayer.PlayerId == toPlayer.PlayerId ||
            !fromPlayer.EquipmentCardIds.Contains(equipmentCardId) ||
            toPlayer.EquipmentCardIds.Count > limit ||
            toPlayer.EquipmentCardIds.Contains(equipmentCardId))
        {
            return false;
        }

        if (toPlayer.EquipmentCardIds.Count == limit)
        {
            if (string.IsNullOrWhiteSpace(equipmentCardIdToDiscard) ||
                equipmentCardIdToDiscard == equipmentCardId ||
                !toPlayer.EquipmentCardIds.Contains(equipmentCardIdToDiscard))
            {
                return false;
            }

            if (!TryDiscardEquipment(
                gameState,
                toPlayer,
                equipmentCardIdToDiscard))
            {
                return false;
            }
        }
        else if (equipmentCardIdToDiscard is not null)
        {
            return false;
        }

        fromPlayer.EquipmentCardIds.Remove(equipmentCardId);
        toPlayer.EquipmentCardIds.Add(equipmentCardId);

        return true;
    }
}