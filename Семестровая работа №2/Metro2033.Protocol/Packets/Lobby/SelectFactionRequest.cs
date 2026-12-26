using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public sealed class SelectFactionRequest
{
    [XField(1)]
    public string FactionId = string.Empty;
}