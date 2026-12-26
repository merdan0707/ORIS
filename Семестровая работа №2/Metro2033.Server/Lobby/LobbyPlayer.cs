using Metro2033.Server.Networking;

namespace Metro2033.Server.Lobby;

public sealed class LobbyPlayer
{
    public int PlayerId { get; }
    public string Nickname { get; private set; }
    public string Email { get; private set; }

    public string FactionId { get; set; } = string.Empty;
    public string HeroId { get; set; } = string.Empty;

    /// <summary>SourceId домашней станции для фигурки героя; пусто = первая домашняя.</summary>
    public string HomeStationSourceId { get; set; } = string.Empty;

    public bool IsReady { get; set; }
    public ClientConnection? Connection { get; set; }
    public string SessionTokenHash { get; private set; }
    public string SessionToken { get; private set; }
    public bool IsConnected { get; set; } = true;

    internal void RestoreSessionHash(string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("Хеш токена не может быть пустым.", nameof(tokenHash));
        SessionTokenHash = tokenHash;
    }

    public LobbyPlayer(
        int playerId,
        string nickname,
        string email,
        ClientConnection? connection,
        string sessionToken)
    {
        PlayerId = playerId;
        Nickname = string.IsNullOrWhiteSpace(nickname)
            ? throw new ArgumentException("Никнейм не может быть пустым.", nameof(nickname))
            : nickname;
        Email = email ?? string.Empty;
        Connection = connection;
        IsConnected = connection is not null;
        SessionToken = string.IsNullOrWhiteSpace(sessionToken)
            ? throw new ArgumentException("Токен сессии не может быть пустым.", nameof(sessionToken))
            : sessionToken;
        SessionTokenHash = Persistence.ServerSessionStore.HashToken(sessionToken);
    }
    
    /// <summary>Свободный слот занимается новым игроком: выбор сбрасывается, токен обновляется</summary>
    internal void Rebind(string nickname, string email, ClientConnection connection, string sessionToken)
    {
        Nickname = nickname;
        Email = email ?? string.Empty;
        Connection = connection;
        IsConnected = true;
        FactionId = string.Empty;
        HeroId = string.Empty;
        HomeStationSourceId = string.Empty;
        IsReady = false;
        SessionToken = sessionToken;
        SessionTokenHash = Persistence.ServerSessionStore.HashToken(sessionToken);
    }
}