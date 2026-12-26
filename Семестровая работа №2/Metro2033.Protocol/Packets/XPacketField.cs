namespace Metro2033.Protocol.Packets;

public class XPacketField
{
    public byte FieldId { get; set; }
    public int FieldSize { get; set; }
    public byte[] Contents { get; set; } = Array.Empty<byte>();
}