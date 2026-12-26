using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public class FactionSelectionResult
{
    [XField(1)]
    public bool Success;

    [XField(2)]
    public string Message = string.Empty;
}