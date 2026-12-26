namespace Metro2033.Protocol.Enums;

/// <summary>Коды сообщений протокола (14)</summary>
public enum PacketCode : byte
{
    ConnectRequest = 1,
    ConnectAccepted = 2,
    LobbyState = 3,
    SelectFactionRequest = 4,
    FactionSelectionResult = 5,
    PlayerReady = 6,
    StartGame = 7,
    GameActionRequest = 8,
    GameActionResult = 9,
    GameStateUpdate = 10,
    StartGameRequest = 11,
    SelectHeroRequest = 12,
    RestartGameRequest = 14,
    Error = 255
}