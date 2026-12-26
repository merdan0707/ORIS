using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services.Heroes;

/// <summary>Ранение героя: перемещение и блокировка ближайшего ещё не начавшегося хода.</summary>
public sealed class HeroWoundService
{
    public bool TryWoundHero(GameState gameState, int playerId, int destinationStationId)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        if (gameState.IsFinished) return false;

        PlayerGameState? player = gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null) return false;

        // Куда идти решает вызывающая сторона: своя домашняя → любая своя → остаться на месте.
        Station? destination = gameState.Stations.FirstOrDefault(s =>
            s.StationId == destinationStationId && s.IsInPlay && s.OwnerPlayerId == player.PlayerId);

        player.Hero.IsWounded = true;
        player.Hero.HasMoved = false;
        player.Hero.IsBuyingEquipment = false;
        if (destination is not null) player.Hero.CurrentStationId = destination.StationId;

        // Хантер не тратит следующую фазу героя на лечение.
        if (string.Equals(player.Hero.HeroId, "hunter", StringComparison.OrdinalIgnoreCase))
        {
            player.Hero.SkipNextHeroActions = false;
            player.Hero.IsSkippingHeroActions = false;
            return true;
        }

        if (gameState.CurrentPhase == GamePhase.HeroActions && !player.Hero.ActionUsed)
        {
            player.Hero.ActionUsed = true;
            player.Hero.IsSkippingHeroActions = true;
            player.Hero.SkipNextHeroActions = false;
        }
        else
        {
            player.Hero.SkipNextHeroActions = true;
        }
        return true;
    }
}