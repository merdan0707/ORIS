using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>Захват и потеря станций, включая правило минимума в 3 станции.</summary>
public sealed class StationControlService
{
    public bool TryCaptureStation(GameState gameState, int playerId, int stationId, bool chargeResources = true)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == stationId);
        if (player is null || station is null || !station.IsInPlay) return false;
        if (station.Type is StationType.Hansa or StationType.Abandoned) return false;
        if (station.OwnerPlayerId == playerId) return false;

        bool isNeutral = station.OwnerPlayerId is null;
        int expansionAmmoCost = chargeResources && gameState.ActiveLawId == "expansion_limit" ? 1 : 0;
        if (chargeResources &&
            (player.Mushrooms < 1 || (isNeutral && player.Pigs < 1) || player.Ammo < expansionAmmoCost))
            return false;

        PlayerGameState? previousOwner = null;
        if (!isNeutral)
        {
            previousOwner = gameState.Players.FirstOrDefault(p => p.PlayerId == station.OwnerPlayerId);
            if (previousOwner is null) return false;
        }

        if (chargeResources)
        {
            player.Mushrooms--;
            if (isNeutral) player.Pigs--;
            player.Ammo -= expansionAmmoCost;
        }

        int previousOwnerStationCount = previousOwner is null
            ? 0
            : gameState.Stations.Count(s => s.OwnerPlayerId == previousOwner.PlayerId);

        station.OwnerPlayerId = playerId;
        if (previousOwner is not null && previousOwnerStationCount == 3)
            RestoreMinimumStationCount(gameState, previousOwner);

        VictoryService.SynchronizePlayerScores(gameState);
        return true;
    }

    public bool TryLoseStation(GameState gameState, int playerId, int stationId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == stationId);
        if (player is null || station is null || station.OwnerPlayerId != playerId) return false;

        int ownedStations = gameState.Stations.Count(s => s.OwnerPlayerId == playerId);
        Station? replacement = null;
        if (ownedStations == 3)
        {
            replacement = FindRecoveryStation(gameState, player, stationId, factionZonesOnly: true)
                          ?? FindRecoveryStation(gameState, player, stationId, factionZonesOnly: false);
            // подходящих нейтральных станций нет — игрок остаётся с двумя.
        }

        station.OwnerPlayerId = null;
        if (replacement is not null) replacement.OwnerPlayerId = playerId;

        VictoryService.SynchronizePlayerScores(gameState);
        return true;
    }

    private static void RestoreMinimumStationCount(GameState gameState, PlayerGameState player)
    {
        Station? replacement = FindRecoveryStation(gameState, player, null, factionZonesOnly: true)
                               ?? FindRecoveryStation(gameState, player, null, factionZonesOnly: false);
        if (replacement is not null) replacement.OwnerPlayerId = player.PlayerId;
    }

    private static Station? FindRecoveryStation(
        GameState gameState, PlayerGameState player, int? excludedStationId, bool factionZonesOnly)
    {
        HashSet<string> factionZones = gameState.Stations
            .Where(s => s.IsHomeStation && s.FactionId == player.FactionId)
            .SelectMany(s => s.Zones)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return gameState.Stations.FirstOrDefault(s =>
            s.StationId != excludedStationId &&
            s.IsInPlay &&
            s.OwnerPlayerId is null &&
            s.Type == StationType.Regular &&
            (!factionZonesOnly || s.Zones.Any(factionZones.Contains)));
    }
}