namespace Metro2033.Protocol.Enums;

public enum PacketType : byte
{
    Connection = 1,
    Lobby = 2,
    GameAction = 3,
    GameState = 4,
    Error = 5
}