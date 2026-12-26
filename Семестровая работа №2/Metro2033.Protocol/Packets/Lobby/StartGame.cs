using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public class StartGame
{
    [XField(1)]
    public int GameId;

    [XField(2)]
    public string Message = string.Empty;
}