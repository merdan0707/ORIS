using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>Производство ресурсов станциями в порядке хода.</summary>
public sealed class StationProductionService
{
    public void ProduceResources(
        GameState gameState,
        IReadOnlyCollection<ResourceType> availableResources,
        IReadOnlyDictionary<int, ResourceType>? polisChoices = null,
        int multiplier = 1,
        bool homeStationsOnly = false)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(availableResources);
        if (multiplier < 1) throw new ArgumentOutOfRangeException(nameof(multiplier));

        var supply = new ResourceSupplyService();
        foreach (PlayerGameState player in GetPlayersInTurnOrder(gameState))
        {
            foreach (Station station in gameState.Stations
                         .Where(s => s.OwnerPlayerId == player.PlayerId && s.IsInPlay)
                         .OrderBy(s => s.StationId))
            {
                if (homeStationsOnly && !station.IsHomeStation) continue;
                ResourceType? resource = GetProducedResource(station, availableResources, polisChoices);
                if (resource is null) continue;
                supply.TryAdd(gameState, player, resource.Value, multiplier);
            }
        }
    }

    private static ResourceType? GetProducedResource(
        Station station,
        IReadOnlyCollection<ResourceType> availableResources,
        IReadOnlyDictionary<int, ResourceType>? polisChoices)
    {
        if (station.Type == StationType.Abandoned) return null;

        if (station.Type == StationType.Polis)
        {
            if (availableResources.Count == 0) return null;
            if (availableResources.Count == 1) return availableResources.First();
            if (polisChoices is null || !polisChoices.TryGetValue(station.StationId, out ResourceType choice))
                throw new InvalidOperationException($"Не выбран ресурс для станции Полиса {station.StationId}.");
            if (!availableResources.Contains(choice))
                throw new InvalidOperationException("Выбранный ресурс недоступен на текущем делении раунда.");
            return choice;
        }

        return station.ProducedResource is ResourceType produced && availableResources.Contains(produced)
            ? produced
            : null;
    }

    private static List<PlayerGameState> GetPlayersInTurnOrder(GameState state)
    {
        // Единый порядок во всей игре: по PlayerId, начиная с первого игрока.
        PlayerGameState[] ordered = state.Players.OrderBy(p => p.PlayerId).ToArray();
        int firstIndex = Array.FindIndex(ordered, p => p.PlayerId == state.FirstPlayerId);
        if (firstIndex < 0)
            throw new InvalidOperationException("Первый игрок отсутствует в составе партии.");
        return Enumerable.Range(0, ordered.Length)
            .Select(offset => ordered[(firstIndex + offset) % ordered.Length])
            .ToList();
    }
}