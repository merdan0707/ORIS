using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>
/// Переходы фаз и «конец раунда». Порядок шагов строго соблюдается:
/// победа → жетон первого игрока → дорожка раундов → проверка 2-го этапа.
/// Оркестрацией владеет GameActionProcessor (он же ждёт выбор снаряжения).
/// </summary>
public sealed class GameRoundService
{
    /// <summary>сброс флагов. Фаза остаётся RoundEnd.</summary>
    public void AdvanceRoundTokenAndTrack(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        if (gameState.Players.Count < RuleOptions.MinPlayers || gameState.Players.Count > RuleOptions.MaxPlayers)
            throw new InvalidOperationException("Недопустимое число игроков для продолжения партии.");

        PlayerGameState[] ordered = gameState.Players.OrderBy(p => p.PlayerId).ToArray();
        int currentIndex = Array.FindIndex(ordered, p => p.PlayerId == gameState.FirstPlayerId);
        if (currentIndex < 0) throw new InvalidOperationException("Первый игрок не найден.");

        gameState.FirstPlayerId = ordered[(currentIndex + 1) % ordered.Length].PlayerId;
        gameState.CurrentPlayerId = gameState.FirstPlayerId;
        gameState.RoundNumber++;
        gameState.RoundTrackIndex = gameState.RoundTrackIndex % 9 + 1;
        gameState.RoundEndAdvanced = true;

        gameState.RoundThreatResolved = false;
        gameState.PendingThreatCardId = null;
        gameState.IsRoundThreatPending = false;
        gameState.PendingPolisStationIds.Clear();
        gameState.PolisProductionChoices.Clear();
        gameState.ThreatTargetPlayerIds.Clear();
        gameState.ThreatDefenseSelections.Clear();
        gameState.ThreatModifierChooserPlayerId = null;

        foreach (PlayerGameState player in gameState.Players)
        {
            player.ArmyActionUsed = false;
            player.MobilizationCompleted = false;
            player.ThreatDefenseCompleted = false;
            player.HasQuestThisRound = false;
            player.MarketRefreshedThisRound = false;
            player.ArmyCanAttackAnyStationThisRound = false;
            player.PendingArmyCombatModifier = 0;
            player.PendingHeroCombatModifier = 0;
            player.Hero.HasMoved = false;
            player.Hero.ActionUsed = false;
            player.Hero.IsBuyingEquipment = false;
        }
    }

    /// <summary>Вход в фазу действий героя: применение блокировок ранения.</summary>
    public void EnterHeroActions(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        gameState.CurrentPhase = GamePhase.HeroActions;
        foreach (PlayerGameState player in gameState.Players)
        {
            player.Hero.HasMoved = false;
            player.Hero.IsSkippingHeroActions = player.Hero.SkipNextHeroActions;
            player.Hero.ActionUsed = player.Hero.IsSkippingHeroActions;
            player.Hero.SkipNextHeroActions = false;
        }
        gameState.CurrentPlayerId = gameState.FirstPlayerId;
    }

    /// <summary>Выход из фазы героя: блокировки ранения сняты.</summary>
    public void FinishHeroActions(GameState gameState)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        foreach (PlayerGameState player in gameState.Players)
        {
            if (player.Hero.IsSkippingHeroActions) player.Hero.IsWounded = false;
            player.Hero.IsSkippingHeroActions = false;
        }
        gameState.CurrentPhase = GamePhase.RoundEnd;
        gameState.RoundEndAdvanced = false;
    }
}