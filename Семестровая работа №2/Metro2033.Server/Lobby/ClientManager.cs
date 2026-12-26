using Metro2033.Server.Networking;
using Metro2033.Server.Persistence;
using Metro2033.Game.Models;

namespace Metro2033.Server.Lobby;

/// <summary>
/// Лобби на четыре фиксированных места. Отключившийся игрок сохраняет слот,
/// фракцию и героя: место можно занять заново тем же токеном либо освободить
/// для нового игрока. Активную сессию перехватить нельзя.
/// </summary>
public sealed class ClientManager : IAsyncDisposable
{
    public const int RequiredPlayers = 4;

    private readonly Dictionary<int, LobbyPlayer> _players = new();
    private readonly object _lock = new();
    private int _nextPlayerId;
    private int _nextGameId;
    private bool _gameStarted;

    public bool HasActiveGame { get { lock (_lock) return _gameStarted; } }
    public int Count { get { lock (_lock) return _players.Count; } }

    public bool CanStartGame
    {
        get
        {
            lock (_lock)
            {
                return !_gameStarted &&
                    _players.Count == RequiredPlayers &&
                    _players.Values.All(p => p.IsConnected && p.IsReady &&
                        !string.IsNullOrWhiteSpace(p.FactionId) &&
                        !string.IsNullOrWhiteSpace(p.HeroId)) &&
                    _players.Values.Select(p => p.FactionId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == _players.Count &&
                    _players.Values.Select(p => p.HeroId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == _players.Count;
            }
        }
    }

    public void RestoreGame(GameState state, IReadOnlyCollection<ServerSessionRecord> sessions)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sessions);
        lock (_lock)
        {
            if (_players.Count != 0)
                throw new InvalidOperationException("Нельзя восстановить игроков в непустой менеджер.");

            foreach (PlayerGameState gamePlayer in state.Players.OrderBy(p => p.PlayerId))
            {
                ServerSessionRecord? session = sessions.FirstOrDefault(item =>
                    item.PlayerId == gamePlayer.PlayerId &&
                    string.Equals(item.Nickname, gamePlayer.Nickname, StringComparison.Ordinal))
                    ?? throw new InvalidDataException($"Для игрока {gamePlayer.PlayerId} отсутствует серверная сессия.");

                if (!string.Equals(session.FactionId, gamePlayer.FactionId, StringComparison.Ordinal) ||
                    !string.Equals(session.HeroId, gamePlayer.Hero.HeroId, StringComparison.Ordinal) ||
                    !session.IsReady)
                    throw new InvalidDataException($"Серверная сессия игрока {gamePlayer.PlayerId} не соответствует сохранённой партии.");

                var player = new LobbyPlayer(gamePlayer.PlayerId, gamePlayer.Nickname, session.Email, null, "restored-placeholder")
                {
                    FactionId = gamePlayer.FactionId,
                    HeroId = gamePlayer.Hero.HeroId,
                    HomeStationSourceId = session.HomeStationSourceId,
                    IsReady = true,
                    IsConnected = false
                };
                player.RestoreSessionHash(session.TokenHash);
                _players.Add(player.PlayerId, player);
                _nextPlayerId = Math.Max(_nextPlayerId, player.PlayerId);
            }
            _gameStarted = true;
            _nextGameId = state.GameId;
        }
    }

    public ServerSessionRecord[] GetSessionRecords()
    {
        lock (_lock)
        {
            return _players.Values.Select(player => new ServerSessionRecord
            {
                PlayerId = player.PlayerId,
                Nickname = player.Nickname,
                Email = player.Email,
                TokenHash = player.SessionTokenHash,
                FactionId = player.FactionId,
                HeroId = player.HeroId,
                HomeStationSourceId = player.HomeStationSourceId,
                IsReady = player.IsReady
            }).ToArray();
        }
    }

    /// <summary>Новый игрок занимает свободный слот отключившегося, иначе создаёт новый.</summary>
    public bool TryAddClient(ClientConnection connection, string nickname, string email, out int playerId, out string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (string.IsNullOrWhiteSpace(nickname))
            throw new ArgumentException("Никнейм не может быть пустым.", nameof(nickname));

        lock (_lock)
        {
            playerId = 0;
            sessionToken = string.Empty;
            if (_gameStarted) return false;

            if (_players.Values.Any(p => p.IsConnected &&
                    string.Equals(p.Nickname, nickname, StringComparison.Ordinal)))
                return false;   // такой игрок уже в лобби

            LobbyPlayer? vacant = _players.Values
                .Where(p => !p.IsConnected)
                .OrderBy(p => p.PlayerId)
                .FirstOrDefault();

            string token = Guid.NewGuid().ToString("N");
            if (vacant is not null)
            {
                vacant.Rebind(nickname, email, connection, token);
                playerId = vacant.PlayerId;
                sessionToken = token;
                return true;
            }

            if (_players.Count >= RequiredPlayers) return false;
            playerId = ++_nextPlayerId;
            _players.Add(playerId, new LobbyPlayer(playerId, nickname, email, connection, token));
            sessionToken = token;
            return true;
        }
    }

    /// <summary>Повторное подключение только в свободный (отключённый) слот без перехвата активной сессии.</summary>
    public bool TryReconnectClient(
        ClientConnection connection, string nickname, string sessionToken,
        out int playerId, out string issuedToken, out string refusal)
    {
        ArgumentNullException.ThrowIfNull(connection);
        playerId = 0;
        issuedToken = string.Empty;
        refusal = string.Empty;
        if (string.IsNullOrWhiteSpace(nickname) || string.IsNullOrWhiteSpace(sessionToken)) return false;

        ClientConnection? previous;
        lock (_lock)
        {
            LobbyPlayer? player = _players.Values.FirstOrDefault(item =>
                string.Equals(item.Nickname, nickname, StringComparison.Ordinal) &&
                string.Equals(item.SessionTokenHash, ServerSessionStore.HashToken(sessionToken), StringComparison.Ordinal));
            if (player is null) return false;

            if (player.IsConnected && player.Connection is not null && player.Connection.IsAlive)
            {
                refusal = "Этот игрок уже подключён. Запустите клиента под другим никнеймом.";
                return false;
            }

            previous = player.Connection;
            player.Connection = connection;
            player.IsConnected = true;
            playerId = player.PlayerId;
            issuedToken = sessionToken;
        }
        if (previous is not null && !ReferenceEquals(previous, connection))
            _ = previous.DisposeAsync().AsTask();
        return true;
    }

    public bool TryGetPlayer(int playerId, out LobbyPlayer? player)
    {
        lock (_lock) return _players.TryGetValue(playerId, out player);
    }

    public LobbyPlayer[] GetPlayers() { lock (_lock) return _players.Values.ToArray(); }
    public LobbyPlayer[] GetConnectedPlayers() { lock (_lock) return _players.Values.Where(p => p.IsConnected).ToArray(); }

    public bool TryStartGame(out int gameId, out LobbyPlayer[] players)
    {
        lock (_lock)
        {
            if (!CanStartGameLocked())
            {
                gameId = 0;
                players = Array.Empty<LobbyPlayer>();
                return false;
            }
            _gameStarted = true;
            gameId = ++_nextGameId;
            players = _players.Values.OrderBy(p => p.PlayerId).ToArray();
            return true;
        }
    }

    private bool CanStartGameLocked() =>
        !_gameStarted &&
        _players.Count == RequiredPlayers &&
        _players.Values.All(p => p.IsConnected && p.IsReady &&
            !string.IsNullOrWhiteSpace(p.FactionId) && !string.IsNullOrWhiteSpace(p.HeroId)) &&
        _players.Values.Select(p => p.FactionId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == _players.Count &&
        _players.Values.Select(p => p.HeroId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == _players.Count;

    public bool TryRestartGame()
    {
        lock (_lock)
        {
            if (!_gameStarted) return false;
            _gameStarted = false;
            foreach (LobbyPlayer player in _players.Values) player.IsReady = false;
            return true;
        }
    }

    /// <summary>Слот сохраняется всегда: и в лобби, и в партии.</summary>
    public void MarkDisconnected(int playerId)
    {
        lock (_lock)
        {
            if (_players.TryGetValue(playerId, out LobbyPlayer? player)) player.IsConnected = false;
        }
    }

    public async Task<bool> DisconnectClientAsync(int playerId, ClientConnection connection)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out LobbyPlayer? player) || !ReferenceEquals(player.Connection, connection))
                return false;
            player.IsConnected = false;
        }
        await connection.DisposeAsync();
        return true;
    }

    public string SelectionStage
    {
        get
        {
            lock (_lock)
            {
                if (_players.Values.Any(p => string.IsNullOrWhiteSpace(p.FactionId))) return "faction";
                if (_players.Values.Any(p => string.IsNullOrWhiteSpace(p.HeroId))) return "hero";
                return "ready";
            }
        }
    }

    public int CurrentSelectionPlayerId
    {
        get
        {
            lock (_lock)
            {
                LobbyPlayer? player = _players.Values
                    .Where(p => string.IsNullOrWhiteSpace(p.FactionId))
                    .OrderBy(p => p.PlayerId).FirstOrDefault();
                if (player is not null) return player.PlayerId;
                player = _players.Values
                    .Where(p => string.IsNullOrWhiteSpace(p.HeroId))
                    .OrderByDescending(p => p.PlayerId).FirstOrDefault();
                return player?.PlayerId ?? 0;
            }
        }
    }

    public bool TrySelectFaction(int playerId, string factionId)
    {
        if (string.IsNullOrWhiteSpace(factionId)) return false;
        lock (_lock)
        {
            if (_gameStarted || !_players.TryGetValue(playerId, out LobbyPlayer? player) || !player.IsConnected) return false;
            LobbyPlayer? expected = _players.Values
                .Where(p => string.IsNullOrWhiteSpace(p.FactionId))
                .OrderBy(p => p.PlayerId).FirstOrDefault();
            if (expected?.PlayerId != playerId ||
                !string.IsNullOrWhiteSpace(player.FactionId) ||
                !string.IsNullOrWhiteSpace(player.HeroId)) return false;

            string[] valid = ["arbat", "bandits", "bauman", "c1905", "redline", "reich"];
            if (!valid.Contains(factionId, StringComparer.Ordinal)) return false;
            if (_players.Values.Any(o => o.PlayerId != playerId &&
                    string.Equals(o.FactionId, factionId, StringComparison.Ordinal))) return false;
            if (!IsFactionSelectionAllowed(factionId)) return false;

            player.FactionId = factionId;
            player.IsReady = false;
            return true;
        }
    }

    public bool TrySelectHero(int playerId, string heroId, string homeStationSourceId)
    {
        if (string.IsNullOrWhiteSpace(heroId)) return false;
        lock (_lock)
        {
            if (_gameStarted || !_players.TryGetValue(playerId, out LobbyPlayer? player) || !player.IsConnected) return false;
            if (_players.Values.Any(p => string.IsNullOrWhiteSpace(p.FactionId))) return false;
            LobbyPlayer? expected = _players.Values
                .Where(p => string.IsNullOrWhiteSpace(p.HeroId))
                .OrderByDescending(p => p.PlayerId).FirstOrDefault();
            if (expected?.PlayerId != playerId ||
                string.IsNullOrWhiteSpace(player.FactionId) ||
                !string.IsNullOrWhiteSpace(player.HeroId)) return false;

            string[] valid = ["artyom", "khan", "melnik", "sasha", "anna", "hunter"];
            if (!valid.Contains(heroId, StringComparer.Ordinal)) return false;
            if (_players.Values.Any(o => o.PlayerId != playerId &&
                    string.Equals(o.HeroId, heroId, StringComparison.Ordinal))) return false;

            player.HeroId = heroId;
            player.HomeStationSourceId = homeStationSourceId ?? string.Empty;
            player.IsReady = false;
            return true;
        }
    }

    public bool TrySetReady(int playerId, bool isReady)
    {
        lock (_lock)
        {
            if (_gameStarted || !_players.TryGetValue(playerId, out LobbyPlayer? player) || !player.IsConnected) return false;
            if (isReady && (string.IsNullOrEmpty(player.FactionId) || string.IsNullOrEmpty(player.HeroId))) return false;
            player.IsReady = isReady;
            return true;
        }
    }
    
    /// <summary>Приводит флаг подключения к реальному состоянию сокетов (для heartbeat).</summary>
    public void RefreshConnectionStates()
    {
        lock (_lock)
        {
            foreach (LobbyPlayer player in _players.Values)
                player.IsConnected = player.Connection is { IsAlive: true };
        }
    }
    
    /// <summary>
    /// Полностью освобождает лобби от зарезервированных мест сохранённой партии.
    /// Отказывается, если хоть один игрок сейчас на связи.
    /// </summary>
    public async Task<bool> TryResetStaleLobbyAsync()
    {
        LobbyPlayer[] players;
        lock (_lock)
        {
            if (_players.Values.Any(player => player.IsConnected)) return false;
            players = _players.Values.ToArray();
            _players.Clear();
            _gameStarted = false;
            _nextPlayerId = 0;
        }
        foreach (LobbyPlayer player in players)
            if (player.Connection is not null) await player.Connection.DisposeAsync();
        return true;
    }

    /// <summary>достоверные пары соседства из примеров правил; Бандиты и Бауманский не ограничены.</summary>
    private bool IsFactionSelectionAllowed(string factionId)
    {
        LobbyPlayer[] selected = _players.Values.Where(p => !string.IsNullOrWhiteSpace(p.FactionId)).ToArray();
        if (selected.Length == 0) return true;
        if (factionId is "bandits" or "bauman" || selected.Any(p => p.FactionId is "bandits" or "bauman")) return true;
        string[] neighbours = factionId switch
        {
            "c1905" => ["reich", "arbat"],
            "reich" => ["c1905", "redline"],
            "arbat" => ["c1905"],
            "redline" => ["reich"],
            _ => Array.Empty<string>()
        };
        return selected.Any(p => neighbours.Contains(p.FactionId, StringComparer.Ordinal));
    }

    public async ValueTask DisposeAsync()
    {
        LobbyPlayer[] players;
        lock (_lock) { players = _players.Values.ToArray(); _players.Clear(); }
        foreach (LobbyPlayer player in players)
            if (player.Connection is not null) await player.Connection.DisposeAsync();
    }
}