using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

public sealed class ScoutService
{
    private readonly ThreatDeckService _threatDeckService;

    public ScoutService(ThreatDeckService threatDeckService)
    {
        _threatDeckService = threatDeckService ?? throw new ArgumentNullException(nameof(threatDeckService));
    }

    /// <summary>разведка — на нейтральной обычной/домашней станции или в нейтральном Полисе.</summary>
    public bool TryScout(GameState gameState, int playerId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        if (gameState.IsFinished || gameState.CurrentPhase != GamePhase.HeroActions) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || player.Hero.ActionUsed || player.Scout.IsAvailable) return false;

        Station? station = gameState.Stations.FirstOrDefault(s => s.StationId == player.Hero.CurrentStationId);
        if (station is null || !station.IsInPlay || station.OwnerPlayerId is not null ||
            station.Type is StationType.Hansa or StationType.Abandoned)
            return false;

        if (!_threatDeckService.TryDrawTop(gameState.ThreatDeck, out string? cardId)) return false;

        player.Scout.ThreatCardId = cardId;
        player.Scout.ScoutedRound = gameState.RoundNumber;
        player.Hero.ActionUsed = true;
        return true;
    }

    public bool TryDrawThreatForAttack(GameState gameState, int playerId, int targetStationId, out string? threatCardId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        threatCardId = null;
        if (gameState.IsFinished) return false;
        if (gameState.CurrentPhase is not GamePhase.ArmyActions and not GamePhase.HeroActions) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        Station? target = gameState.Stations.FirstOrDefault(s => s.StationId == targetStationId);
        if (player is null || target is null || !target.IsInPlay || target.OwnerPlayerId is not null ||
            target.Type is StationType.Polis or StationType.Hansa or StationType.Abandoned)
            return false;

        // Разведанная карта действует только в следующем раунде.
        if (player.Scout.IsAvailable && player.Scout.ScoutedRound + 1 == gameState.RoundNumber)
        {
            threatCardId = player.Scout.ThreatCardId;
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
            return true;
        }

        if (player.Scout.IsAvailable && player.Scout.ScoutedRound < gameState.RoundNumber - 1)
        {
            _threatDeckService.ReturnToBottom(gameState.ThreatDeck, player.Scout.ThreatCardId!);
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
        }

        return _threatDeckService.TryDrawTop(gameState.ThreatDeck, out threatCardId);
    }

    public void ExpireScoutedCards(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        foreach (PlayerGameState player in gameState.Players)
        {
            if (!player.Scout.IsAvailable) continue;
            if (player.Scout.ScoutedRound >= gameState.RoundNumber) continue;
            _threatDeckService.ReturnToBottom(gameState.ThreatDeck, player.Scout.ThreatCardId!);
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
        }
    }
}