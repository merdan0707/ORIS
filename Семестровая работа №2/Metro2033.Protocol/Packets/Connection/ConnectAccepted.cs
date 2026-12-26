using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Connection;

public class ConnectAccepted
{
    [XField(1)]
    public int PlayerId;

    [XField(2)]
    public string Message = string.Empty;

    [XField(3)]
    public string SessionToken = string.Empty;
}