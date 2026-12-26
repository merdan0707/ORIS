using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Maui.Storage;
using Metro2033.Game.Serialization;
using Metro2033.Protocol;
using Metro2033.Protocol.Connections;
using Metro2033.Protocol.Packets.Common;
using Metro2033.Protocol.Packets.Connection;
using Metro2033.Protocol.Packets.Lobby;

namespace Metro2033.Client.Services;

public enum ClientStage { Offline, Lobby, Game }

/// <summary>Изменения между снимками - источник анимаций и звука.</summary>
public sealed class StatePulse
{
    public int Version { get; init; }
    public List<(int StationId, int? OwnerPlayerId)> Captures { get; } = new();
    public List<(int PlayerId, int FromStationId, int ToStationId)> Moves { get; } = new();
    public List<int> ArmyChanged { get; } = new();
    public bool BattleRevealed { get; set; }
    public bool BattleStarted { get; set; }
    public bool ThreatOpened { get; set; }
    public bool PhaseChanged { get; set; }
    public bool RoundChanged { get; set; }
    public bool Finished { get; set; }
    public bool Paused { get; set; }
}

/// <summary>
/// Единственный сетевой канал клиента. Каждый принятый снимок применяется
/// безусловно и повышает Revision - по нему экраны узнают, что пора перерисоваться.
/// </summary>
public sealed class GameClient : IAsyncDisposable
{
    private const string KeyTokenPrefix = "metro2033.session-token:";
    private const string KeyHost = "metro2033.host";
    private const string KeyPort = "metro2033.port";

    private static string TokenKey(string nickname) => KeyTokenPrefix + nickname.Trim().ToLowerInvariant();

    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private TcpClient? _tcp;
    private PacketConnection? _connection;
    private CancellationTokenSource? _loopCts;
    private int _nextActionId;
    private int _revision;

    public event Action? Changed;
    public event Action<string, string>? Toast;

    /// <summary>Счётчик применённых сообщений. Растёт при любом изменении состояния.</summary>
    public int Revision => Volatile.Read(ref _revision);

    public ClientStage Stage { get; private set; } = ClientStage.Offline;
    public bool IsConnected => _connection is not null;
    public bool IsBusy { get; private set; }
    public int PlayerId { get; private set; }
    public string StatusText { get; private set; } = "Нет подключения к серверу.";
    public string StatusKind { get; private set; } = "idle";
    public bool StaleGameDetected { get; private set; }

    public string Host { get; private set; } = Preferences.Get(KeyHost, "127.0.0.1");
    public int Port { get; private set; } = Preferences.Get(KeyPort, 5050);
    public string Nickname { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string SessionToken { get; private set; } = string.Empty;

    public LobbyState? Lobby { get; private set; }
    public GameState? State { get; private set; }
    public StatePulse Pulse { get; private set; } = new();
    public int PendingActions { get; private set; }

    public PlayerGameState? Me => State?.Players.FirstOrDefault(p => p.PlayerId == PlayerId);
    public LobbyPlayerInfo? MyLobby => Lobby?.Players.FirstOrDefault(p => p.PlayerId == PlayerId);
    public bool IsMyTurn => State?.CurrentPlayerId == PlayerId;

    public bool HasSavedSessionFor(string nickname) =>
        !string.IsNullOrWhiteSpace(nickname) && Preferences.ContainsKey(TokenKey(nickname));

    // Подключение

    public async Task<bool> ConnectAsync(string host, int port, string nickname, string email, bool requestFreshLobby = false)
    {
        await _lifecycle.WaitAsync();
        try
        {
            if (IsConnected) return true;
            if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535 ||
                string.IsNullOrWhiteSpace(nickname) || !IsValidEmail(email))
            {
                SetStatus("Проверьте адрес, порт, никнейм и почту.", "err");
                Bump();
                return false;
            }

            IsBusy = true;
            StaleGameDetected = false;
            SetStatus(requestFreshLobby ? "Сброс сохранённой партии и подключение…" : "Подключение к серверу…", "warn");
            Bump();

            var tcp = new TcpClient { NoDelay = true };
            try
            {
                string trimmedNick = nickname.Trim();
                string savedToken = requestFreshLobby ? string.Empty : Preferences.Get(TokenKey(trimmedNick), string.Empty);

                using var handshakeCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await tcp.ConnectAsync(host.Trim(), port, handshakeCts.Token);

                var connection = new PacketConnection(tcp.GetStream());
                await connection.SendMessageAsync(new ConnectRequest
                {
                    Nickname = trimmedNick,
                    Email = email.Trim(),
                    SessionToken = savedToken,
                    ProtocolVersion = ProtocolInfo.Version,
                    RequestFreshLobby = requestFreshLobby
                }, handshakeCts.Token);

                object response = await connection.ReceiveMessageAsync(handshakeCts.Token);
                if (response is ErrorMessage error)
                {
                    StaleGameDetected = error.ErrorCode == 4;
                    throw new InvalidOperationException(error.Message);
                }
                if (response is not ConnectAccepted accepted)
                    throw new InvalidDataException("Сервер прислал неожиданный ответ на подключение.");

                PlayerId = accepted.PlayerId;
                SessionToken = accepted.SessionToken;
                Host = host.Trim(); Port = port; Nickname = trimmedNick; Email = email.Trim();

                Preferences.Set(TokenKey(trimmedNick), SessionToken);
                Preferences.Set(KeyHost, Host);
                Preferences.Set(KeyPort, Port);

                _tcp = tcp;
                _connection = connection;
                _loopCts = new CancellationTokenSource();
                Stage = ClientStage.Lobby;
                IsBusy = false;
                SetStatus(accepted.Message, "ok");
                _ = ReceiveLoopAsync(connection, _loopCts.Token);
                Bump();
                return true;
            }
            catch (Exception exception)
            {
                tcp.Dispose();
                IsBusy = false;
                SetStatus(Friendly(exception), "err");
                Bump();
                return false;
            }
        }
        finally { _lifecycle.Release(); }
    }

    public Task<bool> ReconnectAsync() => ConnectAsync(Host, Port, Nickname, Email);

    public async Task DisconnectAsync()
    {
        await _lifecycle.WaitAsync();
        try { await CloseAsync("Соединение закрыто.", "idle"); }
        finally { _lifecycle.Release(); }
    }

    private async Task CloseAsync(string status, string kind)
    {
        _loopCts?.Cancel();
        if (_connection is not null) await _connection.DisposeAsync();
        _tcp?.Dispose();
        _connection = null;
        _tcp = null;
        _loopCts = null;
        Lobby = null;
        State = null;
        PendingActions = 0;
        Stage = ClientStage.Offline;
        IsBusy = false;
        SetStatus(status, kind);
        Bump();
    }

    private async Task ReceiveLoopAsync(PacketConnection connection, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                object message = await connection.ReceiveMessageAsync(token);
                Handle(message);
                Bump();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (token.IsCancellationRequested) return;
            _connection = null;
            _tcp?.Dispose();
            _tcp = null;
            IsBusy = false;
            PendingActions = 0;
            SetStatus($"Связь потеряна: {Friendly(exception)}", "err");
            Notify("err", "Соединение с сервером прервано. Нажмите «Переподключиться».");
            Bump();
        }
    }

    private void Handle(object message)
    {
        switch (message)
        {
            case LobbyState lobby:
                // Порог по версии убран: сервер авторитетен, применяется каждый снимок.
                Lobby = lobby;
                if (Stage == ClientStage.Game)
                {
                    Stage = ClientStage.Lobby;
                    State = null;
                    Notify("info", "Партия сброшена. Готовьтесь к реваншу.");
                }
                break;

            case FactionSelectionResult result:
                SetStatus(result.Message, result.Success ? "ok" : "err");
                if (!result.Success) Notify("err", result.Message);
                break;

            case StartGame start:
                Stage = ClientStage.Game;
                SetStatus(start.Message, "ok");
                Notify("ok", $"Партия №{start.GameId}.");
                break;

            case GameActionResult actionResult:
                PendingActions = Math.Max(0, PendingActions - 1);
                SetStatus(actionResult.Message, actionResult.Success ? "ok" : "err");
                if (!actionResult.Success) Notify("err", actionResult.Message);
                break;

            case GameStateUpdate update:
                try
                {
                    GameState next = GameStateSerializer.Deserialize(update.Payload);
                    Pulse = Diff(State, next, update.StateVersion);
                    State = next;
                    Stage = ClientStage.Game;
                }
                catch (Exception exception)
                {
                    SetStatus($"Не удалось прочитать состояние: {exception.Message}", "err");
                }
                break;

            case ErrorMessage error:
                StaleGameDetected = error.ErrorCode == 4;
                SetStatus(error.Message, "err");
                Notify("err", error.Message);
                break;
        }
    }

    private static StatePulse Diff(GameState? before, GameState after, int version)
    {
        var pulse = new StatePulse { Version = version, Finished = after.IsFinished, Paused = after.IsPaused };
        if (before is null) return pulse;

        foreach (Station station in after.Stations)
        {
            Station? old = before.Stations.FirstOrDefault(s => s.StationId == station.StationId);
            if (old is not null && old.OwnerPlayerId != station.OwnerPlayerId)
                pulse.Captures.Add((station.StationId, station.OwnerPlayerId));
        }
        foreach (PlayerGameState player in after.Players)
        {
            PlayerGameState? old = before.Players.FirstOrDefault(p => p.PlayerId == player.PlayerId);
            if (old is null) continue;
            if (old.Hero.CurrentStationId != player.Hero.CurrentStationId)
                pulse.Moves.Add((player.PlayerId, old.Hero.CurrentStationId, player.Hero.CurrentStationId));
            if (old.ArmyStrength != player.ArmyStrength) pulse.ArmyChanged.Add(player.PlayerId);
        }
        pulse.BattleStarted = before.PendingBattle is null && after.PendingBattle is not null;
        pulse.BattleRevealed = before.PendingBattle?.Deal.AreCardsRevealed == false &&
                               after.PendingBattle?.Deal.AreCardsRevealed == true;
        pulse.ThreatOpened = before.PendingThreatCardId is null && after.PendingThreatCardId is not null;
        pulse.PhaseChanged = before.CurrentPhase != after.CurrentPhase;
        pulse.RoundChanged = before.RoundNumber != after.RoundNumber;
        return pulse;
    }

    // Команды

    public Task SelectFactionAsync(string factionId) => SendAsync(new SelectFactionRequest { FactionId = factionId });
    public Task SelectHeroAsync(string heroId, string stationSourceId) =>
        SendAsync(new SelectHeroRequest { HeroId = heroId, StationSourceId = stationSourceId });
    public Task SetReadyAsync(bool ready) => SendAsync(new PlayerReady { IsReady = ready });
    public Task StartGameAsync() => SendAsync(new StartGameRequest());
    public Task RestartGameAsync() => SendAsync(new RestartGameRequest());

    public Task ActionAsync(string type) => ActionAsync(type, Array.Empty<byte>());
    public Task ActionTextAsync(string type, string value) => ActionAsync(type, Encoding.UTF8.GetBytes(value));
    public Task ActionJsonAsync<T>(string type, T value) => ActionAsync(type, JsonSerializer.SerializeToUtf8Bytes(value));

    public async Task ActionAsync(string type, byte[] payload)
    {
        if (Stage != ClientStage.Game || !IsConnected)
        {
            Notify("err", "Партия ещё не запущена или нет связи с сервером.");
            return;
        }
        PendingActions++;
        Bump();
        bool sent = await SendAsync(new GameActionRequest
        {
            ActionId = Interlocked.Increment(ref _nextActionId),
            ActionType = type,
            Payload = payload
        });
        if (!sent) { PendingActions = Math.Max(0, PendingActions - 1); Bump(); }
    }

    private async Task<bool> SendAsync(object message)
    {
        PacketConnection? connection = _connection;
        if (connection is null) { Notify("err", "Нет подключения к серверу."); return false; }
        try { await connection.SendMessageAsync(message); return true; }
        catch (Exception exception)
        {
            SetStatus(Friendly(exception), "err");
            Notify("err", Friendly(exception));
            Bump();
            return false;
        }
    }

    // Служебное

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254) return false;
        int at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 3 &&
               email.IndexOf('.', at) > at + 1 && !email.Any(char.IsWhiteSpace);
    }

    private static string Friendly(Exception exception) => exception switch
    {
        OperationCanceledException => "Сервер не ответил вовремя.",
        SocketException socket => $"Сеть недоступна: {socket.SocketErrorCode}.",
        _ => exception.Message
    };

    private void SetStatus(string text, string kind) { StatusText = text; StatusKind = kind; }
    public void Notify(string kind, string text) => Toast?.Invoke(kind, text);

    /// <summary>Повышает счётчик и уведомляет подписчиков. Никогда не бросает.</summary>
    private void Bump()
    {
        Interlocked.Increment(ref _revision);
        try { Changed?.Invoke(); } catch { /* сбой одного подписчика не рвёт приём */ }
    }

    public async ValueTask DisposeAsync()
    {
        _loopCts?.Cancel();
        if (_connection is not null) await _connection.DisposeAsync();
        _tcp?.Dispose();
        _loopCts?.Dispose();
        _lifecycle.Dispose();
    }
}