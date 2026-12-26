using System.Buffers.Binary;
using Metro2033.Protocol.Enums;
using Metro2033.Protocol.Serialization;

namespace Metro2033.Protocol.Packets;

/// <summary>
/// Бинарный пакет XProtocol:
/// [AF AA AF][type:1][subtype:1][code:1]{[fieldId:1][size:4 BE][bytes]}…[FF 00].
/// Поля сортируются по FieldId; парсинг строгий (дубликаты и обрывы отклоняются).
/// </summary>
public class XPacket
{
    private static readonly byte[] Header = [0xAF, 0xAA, 0xAF];
    private static readonly byte[] Ending = [0xFF, 0x00];

    public PacketType PacketType { get; private set; }
    public PacketSubtype PacketSubtype { get; private set; }
    public PacketCode PacketCode { get; private set; }
    public List<XPacketField> Fields { get; set; } = new();

    private XPacket() { }

    public static XPacket Create(PacketType type, PacketSubtype subtype, PacketCode code)
    {
        return new XPacket
        {
            PacketType = type,
            PacketSubtype = subtype,
            PacketCode = code
        };
    }

    public byte[] ToPacket()
    {
        using var packet = new MemoryStream();
        packet.Write(Header);
        packet.WriteByte((byte)PacketType);
        packet.WriteByte((byte)PacketSubtype);
        packet.WriteByte((byte)PacketCode);

        foreach (var field in Fields.OrderBy(field => field.FieldId))
        {
            if (field.Contents is null)
                throw new InvalidOperationException($"Поле {field.FieldId} не содержит данных.");

            int fieldSize = field.Contents.Length;
            if (fieldSize > ProtocolLimits.MaxFieldSize)
                throw new InvalidOperationException($"Поле {field.FieldId} превышает допустимый размер.");

            packet.WriteByte(field.FieldId);
            byte[] sizeBytes = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(sizeBytes, fieldSize);
            packet.Write(sizeBytes);
            packet.Write(field.Contents);
        }

        packet.Write(Ending);
        byte[] result = packet.ToArray();
        if (result.Length > ProtocolLimits.MaxPacketSize)
            throw new InvalidOperationException("Размер пакета превышает допустимый предел.");

        return result;
    }

    public static XPacket? Parse(byte[] packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        if (packet.Length < ProtocolLimits.MinPacketSize || packet.Length > ProtocolLimits.MaxPacketSize)
            return null;
        if (packet[0] != 0xAF || packet[1] != 0xAA || packet[2] != 0xAF)
            return null;

        int endingIndex = packet.Length - 2;
        if (packet[endingIndex] != 0xFF || packet[endingIndex + 1] != 0x00)
            return null;

        PacketType type = (PacketType)packet[3];
        PacketSubtype subtype = (PacketSubtype)packet[4];
        PacketCode code = (PacketCode)packet[5];
        if (!Enum.IsDefined(typeof(PacketType), type) ||
            !Enum.IsDefined(typeof(PacketSubtype), subtype) ||
            !Enum.IsDefined(typeof(PacketCode), code))
            return null;

        var xPacket = Create(type, subtype, code);
        var fieldIds = new HashSet<byte>();
        int position = 6;

        while (position < endingIndex)
        {
            if (position + 5 > endingIndex)
                return null;

            byte id = packet[position];
            if (!fieldIds.Add(id))
                return null;

            int size = BinaryPrimitives.ReadInt32BigEndian(packet.AsSpan(position + 1, 4));
            position += 5;
            if (size < 0 || size > ProtocolLimits.MaxFieldSize)
                return null;
            if (position + size > endingIndex)
                return null;

            xPacket.Fields.Add(new XPacketField
            {
                FieldId = id,
                FieldSize = size,
                Contents = packet.AsSpan(position, size).ToArray()
            });
            position += size;
        }

        return xPacket;
    }

    public void AddField<T>(byte fieldId, T value)
    {
        byte[] contents = XPacketSerializer.Serialize(value);
        if (contents.Length > ProtocolLimits.MaxFieldSize)
            throw new ArgumentException("Поле слишком большое.");
        Fields.Add(new XPacketField
        {
            FieldId = fieldId,
            FieldSize = contents.Length,
            Contents = contents
        });
    }

    public T GetField<T>(byte fieldId)
    {
        XPacketField? field = Fields.FirstOrDefault(f => f.FieldId == fieldId)
            ?? throw new InvalidOperationException($"Поле с ID {fieldId} не найдено.");
        return XPacketSerializer.Deserialize<T>(field.Contents);
    }
}