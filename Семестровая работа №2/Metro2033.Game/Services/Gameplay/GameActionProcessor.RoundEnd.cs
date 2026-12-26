using System.Text;
using System.Text.Json;
using Metro2033.Game.Data;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.Content;
using Metro2033.Game.Models.State;
using Metro2033.Game.Services.Decks;
using Metro2033.Game.Services.Heroes;

namespace Metro2033.Game.Services.Gameplay;

public sealed partial class GameActionProcessor
{
    public void BeginNextRound(GameState state) => CompleteRoundIfReady(state);
    
    /// <summary>
    /// строго по порядку: победа → жетон первого игрока → дорожка раундов →
    /// проверка 2-го этапа → выбор снаряжения → фаза событий нового раунда.
    /// Флаг RoundEndAdvanced защищает от повторной передачи жетона после драфта.
    /// </summary>
    public void CompleteRoundIfReady(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsFinished || state.IsPaused || state.CurrentPhase != GamePhase.RoundEnd) return;
        if (state.PendingEquipmentDrafts.Count > 0) return;

        if (!state.RoundEndAdvanced)
        {
            if (_victory.CheckWinner(state) is not null) return;

            _scout.ExpireScoutedCards(state);
            _roundService.AdvanceRoundTokenAndTrack(state);

            bool shouldAdvanceStage = state.CurrentStage == GameStage.First &&
                                      state.Players.Any(p => p.VictoryPoints >= GameStageService.SecondStageVictoryPointThreshold);
            if (shouldAdvanceStage)
            {
                _gameStage.TryAdvanceToSecondStage(state);
                if (state.PendingEquipmentDrafts.Count > 0) return;   // ждём выбор всех игроков
            }
        }

        state.RoundEndAdvanced = false;
        state.CurrentPhase = GamePhase.Events;
        state.CurrentPlayerId = state.FirstPlayerId;
        ApplyRoundEvents(state);
    }

    private bool TryChooseStageEquipment(GameState state, PlayerGameState player, byte[] payload, out string message)
    {
        string cardId = Encoding.UTF8.GetString(payload);
        if (state.CurrentPhase != GamePhase.RoundEnd || !_equipmentDrafts.TryChooseCard(state, player.PlayerId, cardId))
            return Fail("Сейчас нельзя выбрать эту карту снаряжения.", out message);

        if (state.PendingEquipmentDrafts.Count == 0) CompleteRoundIfReady(state);
        message = "Карта снаряжения выбрана.";
        return true;
    }
}