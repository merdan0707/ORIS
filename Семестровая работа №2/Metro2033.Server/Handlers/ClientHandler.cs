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

/// <summary>
/// Обработчик команд. Синхронизация чисто событийная: любое изменение состояния
/// немедленно раскладывается в очереди ВСЕХ подключённых игроков. Таймеров нет.
/// Во время партии снимки лобби не рассылаются никогда.
/// </summary>
public sealed partial class ClientHandler
{
    private const int InvalidRequestError = 1;
    private const int LobbyFullError = 2;
    private const int GameStartError = 3;
    private const int StaleGameError = 4;

    private readonly ClientManager _clientManager;
    private readonly LoadedGameContent _content;
    private readonly GameInitializer _gameInitializer;
    private readonly GameActionProcessor _gameActionProcessor;
    private readonly GameStateStore _gameStateStore;
    private readonly ServerSessionStore _sessionStore;
    private readonly object _gameStateLock = new();
    private readonly object _lobbyLock = new();
    private readonly SemaphoreSlim _sessionPersistenceLock = new(1, 1);
    private readonly SemaphoreSlim _gameStatePersistenceLock = new(1, 1);
    private int _persistedStateVersion;
    private int _lobbyStateVersion;
    private int _stateVersion;
    private int _gameRunning;
    private GameState? _gameState;

    public ClientHandler(ClientManager clientManager, GameStateStore? gameStateStore = null,
        ServerSessionStore? sessionStore = null)
    {
        _clientManager = clientManager ?? throw new ArgumentNullException(nameof(clientManager));
        _content = new GameContentLoader().Load();
        _gameInitializer = new GameInitializer(_content);
        _gameActionProcessor = new GameActionProcessor(_content);
        _gameStateStore = gameStateStore ?? new GameStateStore();
        _sessionStore = sessionStore ??
                        new ServerSessionStore(Path.Combine(AppContext.BaseDirectory, "Saves", "active-game.json"));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        GameState? restored = await _gameStateStore.LoadAsync(cancellationToken);
        if (restored is null) return;

        // Завершённую партию восстанавливать незачем.
        if (restored.IsFinished)
        {
            Console.WriteLine($"Найдено сохранение завершённой партии {restored.GameId}  удаляю, лобби свободно.");
            await _gameStateStore.ClearAsync(cancellationToken);
            return;
        }

        IReadOnlyList<ServerSessionRecord> sessions;
        try
        {
            sessions = await _sessionStore.LoadAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            Console.Error.WriteLine(
                $"Файл сессий не читается ({exception.Message})  сохранение удалено, лобби свободно.");
            await _gameStateStore.ClearAsync(cancellationToken);
            return;
        }

        if (sessions.Count != restored.Players.Count)
        {
            Console.Error.WriteLine("Набор серверных сессий неполон сохранение удалено, лобби свободно.");
            await _gameStateStore.ClearAsync(cancellationToken);
            return;
        }

        _clientManager.RestoreGame(restored, sessions);
        int version;
        GameState snapshot;
        lock (_gameStateLock)
        {
            _gameState = restored;
            foreach (PlayerGameState player in _gameState.Players)
            {
                player.IsConnected = false;
                if (!_gameState.DisconnectedPlayerIds.Contains(player.PlayerId))
                    _gameState.DisconnectedPlayerIds.Add(player.PlayerId);
            }

            _gameState.IsPaused = true;
            _gameState.LastEventMessage =
                "Сервер восстановил сохранённую партию. Ожидается повторное подключение игроков.";
            Volatile.Write(ref _gameRunning, 1);
            version = ++_stateVersion;
            snapshot = CloneGameState(_gameState);
        }

        await SaveGameStateAsync(snapshot, version, cancellationToken);
        string roster = string.Join(", ", restored.Players.Select(p => p.Nickname));
        Console.WriteLine($"Восстановлена партия {restored.GameId}. Ждём игроков: {roster}.");
        Console.WriteLine(
            "Если это старая партия нажмите в клиенте «Сбросить сохранённую партию» либо запустите сервер с --fresh.");
    }

    public async Task HandleAsync(ClientConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        int playerId = 0;
        bool registered = false;
        try
        {
            ConnectRequest request = await connection.ReceiveMessageAsync<ConnectRequest>(cancellationToken);

            if (request.ProtocolVersion != ProtocolInfo.Version)
            {
                await connection.SendMessageAsync(new ErrorMessage
                {
                    ErrorCode = InvalidRequestError,
                    Message =
                        $"Версия протокола не совпадает: сервер {ProtocolInfo.Version}, клиент {request.ProtocolVersion}. Пересоберите клиент и сервер."
                }, cancellationToken);
                return;
            }

            if (string.IsNullOrWhiteSpace(request.Nickname))
            {
                await connection.SendMessageAsync(
                    new ErrorMessage { ErrorCode = InvalidRequestError, Message = "Никнейм не может быть пустым." },
                    cancellationToken);
                return;
            }

            if (!IsValidEmail(request.Email))
            {
                await connection.SendMessageAsync(
                    new ErrorMessage
                    {
                        ErrorCode = InvalidRequestError,
                        Message = "Укажите корректный email (например, player@metro.ru)."
                    }, cancellationToken);
                return;
            }

            if (request.RequestFreshLobby) await TryResetStaleGameAsync(cancellationToken);

            string sessionToken;
            bool reconnected = _clientManager.TryReconnectClient(
                connection, request.Nickname, request.SessionToken, out playerId, out sessionToken, out string refusal);
            if (!reconnected && refusal.Length > 0)
            {
                await connection.SendMessageAsync(new ErrorMessage { ErrorCode = LobbyFullError, Message = refusal },
                    cancellationToken);
                return;
            }

            if (!reconnected)
            {
                if (!_clientManager.TryAddClient(connection, request.Nickname, request.Email.Trim(), out playerId,
                        out sessionToken))
                {
                    bool stale = Volatile.Read(ref _gameRunning) != 0;
                    string roster = string.Join(", ", _clientManager.GetPlayers().Select(p => p.Nickname));
                    await connection.SendMessageAsync(new ErrorMessage
                    {
                        ErrorCode = stale ? StaleGameError : LobbyFullError,
                        Message = stale
                            ? $"Сервер держит сохранённую партию (её игроки: {roster}). Войдите под одним из этих никнеймов либо нажмите «Сбросить сохранённую партию»."
                            : "Лобби заполнено: все 4 места заняты активными игроками. Дождитесь освобождения места."
                    }, cancellationToken);
                    return;
                }
            }

            registered = true;
            await SaveSessionsAsync(cancellationToken);

            await connection.SendMessageAsync(new ConnectAccepted
            {
                PlayerId = playerId,
                Message =
                    reconnected ? "Соединение восстановлено. Состояние партии сохранено." : "Подключение успешно.",
                SessionToken = sessionToken
            }, cancellationToken);

            if (Volatile.Read(ref _gameRunning) != 0)
                await ResumeGameForReconnectedPlayerAsync(connection, playerId, cancellationToken);
            else
                BroadcastLobbyState();

            await ProcessMessagesAsync(connection, playerId, cancellationToken);
        }
        finally
        {
            if (registered)
            {
                bool disconnected = await _clientManager.DisconnectClientAsync(playerId, connection);
                if (disconnected) await HandlePlayerDisconnectedAsync(playerId, cancellationToken);
            }
            else
            {
                await connection.DisposeAsync();
            }
        }
    }

    private async Task ProcessMessagesAsync(ClientConnection connection, int playerId,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                object message = await connection.ReceiveMessageAsync(cancellationToken);
                await HandleIncomingMessageAsync(connection, playerId, message, cancellationToken);
            }
            catch (IOException)
            {
                Console.WriteLine($"Игрок {playerId} отключился.");
                return;
            }
            catch (SocketException)
            {
                Console.WriteLine($"Игрок {playerId} отключился.");
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (InvalidDataException exception)
            {
                Console.WriteLine($"Игрок {playerId}: повреждённый кадр  {exception.Message}");
                return;
            }
        }
    }
}