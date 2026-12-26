using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Common;

public class ErrorMessage
{
    [XField(1)]
    public int ErrorCode;

    [XField(2)]
    public string Message = string.Empty;
}