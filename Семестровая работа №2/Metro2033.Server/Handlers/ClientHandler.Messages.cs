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
    private async Task HandleIncomingMessageAsync(ClientConnection connection, int playerId, object message,
        CancellationToken cancellationToken)
    {
        switch (message)
        {
            case SelectFactionRequest request:
            {
                bool success = _clientManager.TrySelectFaction(playerId, request.FactionId);
                connection.Post(new FactionSelectionResult
                {
                    Success = success,
                    Message = success
                        ? "Фракция выбрана. Теперь выбор героев идёт в обратном порядке."
                        : "Выбор отклонён: проверьте очередь, уникальность фракции и ограничения соседства территорий."
                });
                if (success) BroadcastLobbyState();
                break;
            }
            case SelectHeroRequest request:
            {
                string homeStation = request.StationSourceId ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(homeStation))
                {
                    if (!_clientManager.TryGetPlayer(playerId, out LobbyPlayer? selecting) || selecting is null ||
                        !IsHomeStationOfFaction(selecting.FactionId, homeStation))
                    {
                        connection.Post(new FactionSelectionResult
                            { Success = false, Message = "Домашняя станция не принадлежит вашей фракции." });
                        break;
                    }
                }

                bool success = _clientManager.TrySelectHero(playerId, request.HeroId, homeStation);
                connection.Post(new FactionSelectionResult
                {
                    Success = success,
                    Message = success ? "Герой выбран." : "Сейчас не ваша очередь выбора героя или герой уже занят."
                });
                if (success) BroadcastLobbyState();
                break;
            }
            case PlayerReady request:
            {
                if (!_clientManager.TrySetReady(playerId, request.IsReady))
                {
                    connection.Post(new ErrorMessage
                        { ErrorCode = InvalidRequestError, Message = "Сначала выберите фракцию и героя." });
                    break;
                }

                BroadcastLobbyState();
                if (_clientManager.CanStartGame) await HandleStartGameRequestAsync(connection, cancellationToken);
                break;
            }
            case StartGameRequest:
                await HandleStartGameRequestAsync(connection, cancellationToken);
                break;
            case RestartGameRequest:
                await HandleRestartGameRequestAsync(connection, cancellationToken);
                break;
            case GameActionRequest actionRequest:
                await HandleGameActionAsync(connection, playerId, actionRequest, cancellationToken);
                break;
            default:
                Console.WriteLine($"Игрок {playerId}: неизвестное сообщение {message.GetType().Name}");
                break;
        }
    }

    private async Task HandleStartGameRequestAsync(ClientConnection requester, CancellationToken cancellationToken)
    {
        if (!_clientManager.TryStartGame(out int gameId, out LobbyPlayer[] players))
        {
            requester.Post(new ErrorMessage
            {
                ErrorCode = GameStartError,
                Message =
                    "Невозможно начать игру. Для запуска нужны ровно 4 игрока, выбравших разные фракции и героев и подтвердивших готовность."
            });
            return;
        }

        GameState snapshot;
        int version;
        lock (_gameStateLock)
        {
            _gameState = _gameInitializer.Create(gameId, players.Select(player =>
                (player.PlayerId, player.Nickname, player.Email, player.FactionId, player.HeroId,
                    player.HomeStationSourceId)).ToArray());
            foreach (LobbyPlayer lobbyPlayer in players)
            {
                PlayerGameState? gamePlayer =
                    _gameState.Players.FirstOrDefault(p => p.PlayerId == lobbyPlayer.PlayerId);
                if (gamePlayer is null) continue;
                gamePlayer.IsConnected = lobbyPlayer.IsConnected;
                if (!lobbyPlayer.IsConnected) _gameState.DisconnectedPlayerIds.Add(lobbyPlayer.PlayerId);
            }

            _gameState.IsPaused = _gameState.DisconnectedPlayerIds.Count > 0;
            if (_gameState.IsPaused)
                _gameState.LastEventMessage =
                    "Игрок отключился во время запуска. Партия приостановлена до восстановления соединения.";
            Volatile.Write(ref _gameRunning, 1);
            version = ++_stateVersion;
            snapshot = CloneGameState(_gameState);
        }

        var startGame = new StartGame { GameId = gameId, Message = "Игра началась!" };
        foreach (LobbyPlayer player in players) player.Connection?.Post(startGame);
        BroadcastGameState(snapshot, version);

        await SaveGameStateAsync(snapshot, version, cancellationToken);
        await SaveSessionsAsync(cancellationToken);
    }

    private async Task HandleRestartGameRequestAsync(ClientConnection requester, CancellationToken cancellationToken)
    {
        lock (_gameStateLock)
        {
            if (_gameState is not { IsFinished: true })
            {
                requester.Post(new ErrorMessage
                    { ErrorCode = GameStartError, Message = "Реванш доступен только после завершения партии." });
                return;
            }

            _gameState = null;
            Volatile.Write(ref _gameRunning, 0);
        }

        if (!_clientManager.TryRestartGame())
        {
            requester.Post(new ErrorMessage { ErrorCode = GameStartError, Message = "Не удалось сбросить партию." });
            return;
        }

        await _gameStateStore.ClearAsync(cancellationToken);
        await SaveSessionsAsync(cancellationToken);
        BroadcastLobbyState();
    }

    private async Task HandleGameActionAsync(ClientConnection connection, int playerId, GameActionRequest request,
        CancellationToken cancellationToken)
    {
        bool success;
        string message;
        GameState? snapshot = null;
        int version = 0;

        lock (_gameStateLock)
        {
            if (_gameState is null)
            {
                success = false;
                message = "Партия ещё не создана.";
            }
            else if (_gameState.IsPaused)
            {
                success = false;
                message = "Партия приостановлена: ожидается восстановление соединения всех игроков.";
            }
            else
            {
                success = _gameActionProcessor.TryProcess(_gameState, playerId, request.ActionType, request.Payload,
                    out message);
                if (success && _gameState.CurrentPhase == GamePhase.RoundEnd && !_gameState.IsFinished)
                    _gameActionProcessor.BeginNextRound(_gameState);
                if (success)
                {
                    version = ++_stateVersion;
                    snapshot = CloneGameState(_gameState);
                }
            }
        }

        connection.Post(new GameActionResult { ActionId = request.ActionId, Success = success, Message = message });
        if (!success || snapshot is null) return;

        // Сначала мгновенная рассылка всем, затем запись на диск.
        BroadcastGameState(snapshot, version);
        await SaveGameStateAsync(snapshot, version, cancellationToken);
    }

    private async Task HandlePlayerDisconnectedAsync(int playerId, CancellationToken cancellationToken)
    {
        GameState? snapshot = null;
        int version = 0;
        bool hasGame;
        lock (_gameStateLock)
        {
            hasGame = _gameState is not null;
            if (_gameState is not null)
            {
                PlayerGameState? player = _gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
                if (player is not null)
                {
                    player.IsConnected = false;
                    if (!_gameState.DisconnectedPlayerIds.Contains(playerId))
                        _gameState.DisconnectedPlayerIds.Add(playerId);
                    if (!_gameState.IsFinished)
                    {
                        _gameState.IsPaused = _gameState.DisconnectedPlayerIds.Count > 0;
                        _gameState.LastEventMessage =
                            $"Игрок {player.Nickname} отключился. Партия приостановлена до восстановления соединения.";
                    }

                    version = ++_stateVersion;
                    snapshot = CloneGameState(_gameState);
                }
            }
        }

        if (hasGame && snapshot is not null)
        {
            BroadcastGameState(snapshot, version);
            await SaveGameStateAsync(snapshot, version, cancellationToken);
        }
        else if (!hasGame)
        {
            BroadcastLobbyState();
        }

        await SaveSessionsAsync(cancellationToken);
    }

    private async Task ResumeGameForReconnectedPlayerAsync(ClientConnection connection, int playerId,
        CancellationToken cancellationToken)
    {
        GameState? snapshot = null;
        int version = 0;
        lock (_gameStateLock)
        {
            if (_gameState is null) return;
            PlayerGameState? player = _gameState.Players.FirstOrDefault(p => p.PlayerId == playerId);
            if (player is null) return;
            player.IsConnected = true;
            _gameState.DisconnectedPlayerIds.Remove(playerId);
            if (!_gameState.IsFinished)
            {
                _gameState.IsPaused = _gameState.DisconnectedPlayerIds.Count > 0;
                _gameState.LastEventMessage = _gameState.IsPaused
                    ? "Соединение одного из игроков всё ещё отсутствует. Партия остаётся на паузе."
                    : "Все игроки снова подключены. Партия продолжена.";
            }

            version = ++_stateVersion;
            snapshot = CloneGameState(_gameState);
        }

        if (snapshot is null) return;
        connection.Post(new StartGame
        {
            GameId = snapshot.GameId,
            Message = snapshot.IsPaused ? "Партия остаётся на паузе." : "Партия восстановлена."
        });
        BroadcastGameState(snapshot, version);
        await SaveGameStateAsync(snapshot, version, cancellationToken);
    }
}