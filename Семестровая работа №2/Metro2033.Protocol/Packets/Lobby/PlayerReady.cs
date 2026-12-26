using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public class PlayerReady
{
    [XField(1)]
    public bool IsReady;
}