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
    private static void BeginStationCaptureDecision(
        GameState state, PlayerGameState attacker, Station target, string attackMode, bool wasNeutral)
    {
        state.PendingStationCapture = new PendingStationCaptureState
        {
            AttackerPlayerId = attacker.PlayerId,
            TargetStationId = target.StationId,
            PreviousOwnerPlayerId = wasNeutral ? null : target.OwnerPlayerId,
            AttackMode = attackMode,
            WasNeutral = wasNeutral
        };
        state.CurrentPlayerId = attacker.PlayerId;
    }

    private bool TryResolveStationCapture(GameState state, PlayerGameState player, bool accept, out string message)
    {
        PendingStationCaptureState? pending = state.PendingStationCapture;
        if (pending is null || pending.AttackerPlayerId != player.PlayerId || state.CurrentPlayerId != player.PlayerId)
            return Fail("Сейчас вы не принимаете решение о захвате станции.", out message);

        Station? target = state.Stations.FirstOrDefault(x => x.StationId == pending.TargetStationId);
        if (target is null) return Fail("Станция для захвата больше не найдена.", out message);

        if (accept)
        {
            if (!CanPayCapture(player, target, state))
                return Fail("Недостаточно ресурсов для захвата. Можно отказаться.", out message);
            if (!_stationControl.TryCaptureStation(state, player.PlayerId, target.StationId))
                return Fail("Захват не выполнен: состояние станции изменилось.", out message);

            TryCompleteCaptureMission(state, player, target, pending.AttackMode, pending.WasNeutral);
            message = "Станция захвачена: ресурсы списаны, очко победы начислено.";
        }
        else
        {
            if (pending.PreviousOwnerPlayerId.HasValue)
                _stationControl.TryLoseStation(state, pending.PreviousOwnerPlayerId.Value, target.StationId);
            message = pending.WasNeutral
                ? "Вы отказались от захвата. Станция осталась нейтральной."
                : "Вы отказались от захвата. Станция стала нейтральной.";
        }

        state.PendingStationCapture = null;
        if (pending.AttackMode == "army")
        {
            player.ArmyActionUsed = true;
            state.CurrentPlayerId = player.PlayerId;
            AdvanceTurn(state, GamePhase.ArmyActions);
        }
        else
        {
            player.Hero.ActionUsed = true;
            state.CurrentPlayerId = player.PlayerId;
        }
        return true;
    }

    private void TryCompleteCaptureMission(
        GameState state, PlayerGameState player, Station target, string attackMode, bool wasNeutral)
    {
        if (target.Type == StationType.Polis)
        {
            TryCompleteMission(state, player, "new_order");
            return;
        }
        if (wasNeutral) TryCompleteMission(state, player, attackMode == "army" ? "expansion" : "recon_in_force");
        else TryCompleteMission(state, player, attackMode == "army" ? "best_defense" : "lone_wolf");
    }

    private bool CanPayCapture(PlayerGameState player, Station station, GameState state)
    {
        int mushrooms = 1;
        int pigs = station.OwnerPlayerId is null ? 1 : 0;
        int ammo = state.ActiveLawId == "expansion_limit" ? 1 : 0;
        return player.Mushrooms >= mushrooms && player.Pigs >= pigs && player.Ammo >= ammo;
    }
}