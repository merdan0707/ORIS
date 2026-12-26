using System.Net.Sockets;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Data;
using Metro2033.Game.Services.Gameplay;
using Metro2033.Game.Serialization;
using Metro2033.Protocol;
using Metro2033.Protocol.Packets.Common;
using Metro2033.Protocol.Packets.Connection;
using Metro2033.Protocol.Packets.Lobby;
using Metro2033.Protocol.Packets.Game;
using Metro2033.Server.Lobby;
using Metro2033.Server.Networking;
using Metro2033.Server.Persistence;

namespace Metro2033.Server.Handlers;

public sealed partial class ClientHandler
{
    /// <summary>Снимок лобби всем игрокам. Во время партии не вызывается.</summary>
    private void BroadcastLobbyState()
    {
        if (Volatile.Read(ref _gameRunning) != 0) return;

        LobbyState snapshot;
        lock (_lobbyLock)
        {
            snapshot = new LobbyState
            {
                Players = _clientManager.GetPlayers().Select(player => new LobbyPlayerInfo
                {
                    PlayerId = player.PlayerId,
                    Nickname = player.Nickname,
                    Email = player.Email,
                    FactionId = player.FactionId,
                    HeroId = player.HeroId,
                    IsReady = player.IsReady
                }).ToList(),
                SelectionStage = _clientManager.SelectionStage,
                CurrentSelectionPlayerId = _clientManager.CurrentSelectionPlayerId,
                StateVersion = ++_lobbyStateVersion
            };
        }

        int delivered = 0;
        foreach (LobbyPlayer player in _clientManager.GetPlayers())
        {
            if (player.Connection is null) continue;
            player.Connection.Post(snapshot);
            delivered++;
        }

        Console.WriteLine(
            $"Лобби v{snapshot.StateVersion} → {delivered}; этап {snapshot.SelectionStage}, выбирает #{snapshot.CurrentSelectionPlayerId}");
    }

    /// <summary>Персональный снимок партии всем игрокам. Не блокирует.</summary>
    private void BroadcastGameState(GameState snapshot, int version)
    {
        int delivered = 0;
        foreach (LobbyPlayer player in _clientManager.GetPlayers())
        {
            if (player.Connection is null) continue;
            var update = new GameStateUpdate
            {
                StateVersion = version,
                Payload = GameStateSerializer.Serialize(CreatePlayerView(snapshot, player.PlayerId))
            };
            player.Connection.Post(update);
            delivered++;
        }

        Console.WriteLine(
            $"Состояние v{version} → {delivered}; фаза {snapshot.CurrentPhase}, ход #{snapshot.CurrentPlayerId}");
    }
    
    private static GameState CreatePlayerView(GameState source, int viewerPlayerId)
    {
        GameState view = CloneGameState(source);
        view.LawDrawPile.Clear();
        view.ThreatDeck.DrawPile.Clear();
        view.SecondStageThreatDeck.DrawPile.Clear();
        view.EquipmentDeck.DrawPile.Clear();
        view.MissionDeck.DrawPile.Clear();

        if (view.PendingLawChooserPlayerId != viewerPlayerId) view.PendingLawCardIds.Clear();

        foreach (PlayerGameState player in view.Players)
        {
            if (player.PlayerId == viewerPlayerId) continue;
            player.Missions.ActiveMissionCardIds.Clear();
            player.Missions.PendingCardIds.Clear();
            player.Missions.LastAbilityUsedRoundByCardId.Clear();
            player.Scout.ThreatCardId = null;
            player.Scout.ScoutedRound = 0;
        }

        if (view.PendingThreatChoice is { } threatChoice && threatChoice.PlayerId != viewerPlayerId)
            threatChoice.CandidateCardIds.Clear();

        foreach (EquipmentDraft draft in view.PendingEquipmentDrafts)
            if (draft.PlayerId != viewerPlayerId)
                draft.CardIds.Clear();

        if (view.PendingBattle is { } battle)
        {
            bool isAttacker = battle.AttackerPlayerId == viewerPlayerId;
            bool isDefender = battle.DefenderPlayerId == viewerPlayerId;
            if (!battle.Deal.AreCardsRevealed)
            {
                if (!isAttacker)
                {
                    battle.Deal.AttackerHand.Clear();
                    battle.Deal.AttackerSelectedCardId = null;
                }

                if (!isDefender)
                {
                    battle.Deal.DefenderHand.Clear();
                    battle.Deal.DefenderSelectedCardId = null;
                }
            }
            else
            {
                string? attackerSelected = battle.Deal.AttackerSelectedCardId;
                string? defenderSelected = battle.Deal.DefenderSelectedCardId;
                battle.Deal.AttackerHand = battle.Deal.AttackerHand.Where(c => c.CardId == attackerSelected).ToList();
                battle.Deal.DefenderHand = battle.Deal.DefenderHand.Where(c => c.CardId == defenderSelected).ToList();
            }

            battle.Deal.HiddenCard = new BattleCard();
        }

        return view;
    }
    
    private static GameState CloneGameState(GameState state) =>
        GameStateSerializer.Deserialize(GameStateSerializer.Serialize(state));
    
    /// <summary>
    /// Сброс зависшей сохранённой партии по просьбе подключающегося клиента.
    /// Возможен только когда в партии никого нет на связи — активную игру не сорвать.
    /// </summary>
    private async Task<bool> TryResetStaleGameAsync(CancellationToken cancellationToken)
    {
        lock (_gameStateLock)
        {
            if (_gameState is not null && !_gameState.IsFinished &&
                _gameState.Players.Any(p => p.IsConnected))
                return false;
            _gameState = null;
            Volatile.Write(ref _gameRunning, 0);
        }
        if (!await _clientManager.TryResetStaleLobbyAsync()) return false;
        await _gameStateStore.ClearAsync(cancellationToken);
        await SaveSessionsAsync(cancellationToken);
        Console.WriteLine("Сохранённая партия сброшена по запросу клиента — лобби свободно.");
        return true;
    }
    
    private bool IsHomeStationOfFaction(string factionId, string stationSourceId)
    {
        if (!_content.Factions.TryGetValue(factionId, out FactionDefinition? faction)) return false;
        return faction.HomeStationIds.Any(id =>
            _content.Stations.Any(s =>
                s.StationId == id && string.Equals(s.SourceId, stationSourceId, StringComparison.Ordinal)));
    }

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254) return false;
        int at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 3 &&
               email.IndexOf('.', at) > at + 1 && !email.Any(char.IsWhiteSpace);
    }
}