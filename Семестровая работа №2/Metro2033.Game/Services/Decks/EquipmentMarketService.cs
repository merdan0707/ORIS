using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Services.Decks;

namespace Metro2033.Game.Services;

public sealed class EquipmentMarketService
{
    private readonly EquipmentDeckService _deckService;
    private readonly HeroEquipmentService _heroEquipmentService;

    public EquipmentMarketService(EquipmentDeckService deckService, HeroEquipmentService heroEquipmentService)
    {
        _deckService = deckService ?? throw new ArgumentNullException(nameof(deckService));
        _heroEquipmentService = heroEquipmentService ?? throw new ArgumentNullException(nameof(heroEquipmentService));
    }

    public bool TryInitializeMarket(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        if (gameState.EquipmentMarket.IsInitialized || gameState.EquipmentMarket.CardIds.Count != 0) return false;
        if (!_deckService.TryDrawCards(gameState.EquipmentDeck, 4, out List<string> initialCards)) return false;
        gameState.EquipmentMarket.CardIds.AddRange(initialCards);
        gameState.EquipmentMarket.IsInitialized = true;
        return true;
    }

    /// <summary>
    /// обновить рынок можно один раз за раунд НА ИГРОКА и только до покупок.
    /// Сессия покупки (IsBuyingEquipment) блокирует повторное обновление.
    /// </summary>
    public bool TryRefreshMarket(GameState gameState, PlayerGameState player)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(player);
        if (gameState.IsFinished ||
            gameState.CurrentPhase != GamePhase.HeroActions ||
            player.Hero.ActionUsed ||
            player.Hero.IsBuyingEquipment ||
            player.MarketRefreshedThisRound)
            return false;

        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay || !MissionService.CanTradeHere(player, station)) return false;
        if (player.Ammo < 1) return false;

        int available = gameState.EquipmentDeck.DrawPile.Count +
                        gameState.EquipmentDeck.DiscardPile.Count +
                        gameState.EquipmentMarket.CardIds.Count;
        if (available < 4) return false;

        gameState.EquipmentDeck.DiscardPile.InsertRange(0, gameState.EquipmentMarket.CardIds);
        gameState.EquipmentMarket.CardIds.Clear();
        if (!_deckService.TryDrawCards(gameState.EquipmentDeck, 4, out List<string> newCards)) return false;

        player.Ammo--;
        gameState.EquipmentMarket.CardIds = newCards;
        player.MarketRefreshedThisRound = true;
        return true;
    }

    public bool TryRefillMarket(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        int missing = 4 - gameState.EquipmentMarket.CardIds.Count;
        if (missing <= 0) return true;

        int available = gameState.EquipmentDeck.DrawPile.Count + gameState.EquipmentDeck.DiscardPile.Count;
        int toDraw = Math.Min(missing, available);
        if (toDraw == 0) return true;

        if (!_deckService.TryDrawCards(gameState.EquipmentDeck, toDraw, out List<string> newCards)) return false;
        gameState.EquipmentMarket.CardIds.AddRange(newCards);
        return true;
    }

    public bool TryBuyEquipment(
        GameState gameState, PlayerGameState player, string equipmentCardId, string? equipmentCardIdToDiscard = null)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentException.ThrowIfNullOrWhiteSpace(equipmentCardId);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions || player.Hero.ActionUsed)
            return false;

        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay || !MissionService.CanTradeHere(player, station)) return false;
        if (!gameState.EquipmentMarket.CardIds.Contains(equipmentCardId)) return false;
        if (player.Ammo < 1 || player.Mushrooms < 1) return false;

        int limit = (gameState.CurrentStage == GameStage.First ? 2 : 3) + (player.Hero.HeroId == "melnik" ? 1 : 0);
        if (player.EquipmentCardIds.Count > limit) return false;

        bool exceedsLimit = player.EquipmentCardIds.Count >= limit;
        if (exceedsLimit)
        {
            if (string.IsNullOrWhiteSpace(equipmentCardIdToDiscard) ||
                !player.EquipmentCardIds.Contains(equipmentCardIdToDiscard))
                return false;
        }
        else if (equipmentCardIdToDiscard is not null)
        {
            return false;
        }

        gameState.EquipmentMarket.CardIds.Remove(equipmentCardId);
        player.Ammo--;
        player.Mushrooms--;
        player.EquipmentCardIds.Add(equipmentCardId);

        if (exceedsLimit &&
            !_heroEquipmentService.TryRemoveEquipment(gameState, player, equipmentCardIdToDiscard!))
            throw new InvalidOperationException("Не удалось сбросить карту снаряжения.");

        return true;
    }

    public bool TryFinishPurchase(GameState gameState, PlayerGameState player)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(player);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions || player.Hero.ActionUsed)
            return false;

        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        if (station is null || !MissionService.CanTradeHere(player, station)) return false;
        if (!TryRefillMarket(gameState)) return false;

        player.Hero.ActionUsed = true;
        return true;
    }
}