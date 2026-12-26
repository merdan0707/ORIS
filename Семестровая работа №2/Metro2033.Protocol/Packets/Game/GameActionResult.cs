using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Game;

public class GameActionResult
{
    [XField(1)]
    public int ActionId;

    [XField(2)]
    public bool Success;

    [XField(3)]
    public string Message = string.Empty;
}