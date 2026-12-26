using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class HeroMovementService
{
    private readonly MapService _mapService;

    public HeroMovementService(MapService mapService)
    {
        _mapService = mapService ?? throw new ArgumentNullException(nameof(mapService));
    }

    public bool TryMoveHero(GameState gameState, int playerId, IReadOnlyList<int> path)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(path);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return false;
        HeroState hero = player.Hero;
        if (hero.HasMoved || hero.ActionUsed) return false;
        if (path.Count == 0 || path.Count > gameState.Stations.Count) return false;

        int currentStationId = hero.CurrentStationId;
        int movementCost = 0;
        foreach (int nextStationId in path)
        {
            Station? next = gameState.Stations.FirstOrDefault(s => s.StationId == nextStationId);
            if (next is null || !next.IsInPlay) return false;      // заваленные туннели
            if (!_mapService.AreStationsAdjacent(gameState, currentStationId, nextStationId)) return false;

            StationConnectionType type = gameState.Connections.First(c =>
                (c.FromStationId == currentStationId && c.ToStationId == nextStationId) ||
                (c.FromStationId == nextStationId && c.ToStationId == currentStationId)).Type;

            if (!(hero.HeroId == "anna" && type == StationConnectionType.Transition))
                movementCost++;
            currentStationId = nextStationId;
        }

        if (movementCost > hero.Speed) return false;
        hero.CurrentStationId = currentStationId;
        hero.HasMoved = true;
        return true;
    }
}