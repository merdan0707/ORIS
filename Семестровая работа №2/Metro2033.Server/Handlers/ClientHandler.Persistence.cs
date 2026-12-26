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
    private async Task SaveSessionsAsync(CancellationToken cancellationToken)
    {
        await _sessionPersistenceLock.WaitAsync(cancellationToken);
        try
        {
            ServerSessionRecord[] records = _clientManager.GetSessionRecords();
            await _sessionStore.SaveAsync(records, cancellationToken);
        }
        finally
        {
            _sessionPersistenceLock.Release();
        }
    }

    private async Task SaveGameStateAsync(GameState snapshot, int version, CancellationToken cancellationToken)
    {
        await _gameStatePersistenceLock.WaitAsync(cancellationToken);
        try
        {
            if (version <= _persistedStateVersion) return;
            await _gameStateStore.SaveAsync(snapshot, cancellationToken);
            _persistedStateVersion = version;
        }
        finally
        {
            _gameStatePersistenceLock.Release();
        }
    }

    public async Task PrepareForShutdownAsync()
    {
        GameState? snapshot = null;
        int version = 0;
        lock (_gameStateLock)
        {
            if (_gameState is null) return;
            foreach (LobbyPlayer lobbyPlayer in _clientManager.GetPlayers())
            {
                PlayerGameState? player = _gameState.Players.FirstOrDefault(p => p.PlayerId == lobbyPlayer.PlayerId);
                if (player is null) continue;
                player.IsConnected = false;
                if (!_gameState.DisconnectedPlayerIds.Contains(player.PlayerId))
                    _gameState.DisconnectedPlayerIds.Add(player.PlayerId);
            }

            if (!_gameState.IsFinished)
            {
                _gameState.IsPaused = _gameState.DisconnectedPlayerIds.Count > 0;
                if (_gameState.IsPaused)
                    _gameState.LastEventMessage =
                        "Сервер остановлен. Партия сохранена и ожидает восстановления подключений.";
            }

            version = ++_stateVersion;
            snapshot = CloneGameState(_gameState);
        }

        await SaveGameStateAsync(snapshot!, version, CancellationToken.None);
        await SaveSessionsAsync(CancellationToken.None);
    }
}