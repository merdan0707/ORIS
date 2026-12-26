using System.Reflection;
using Metro2033.Protocol.Attributes;
using Metro2033.Protocol.Enums;
using Metro2033.Protocol.Packets;

namespace Metro2033.Protocol.Serialization;

/// <summary>Отражение по [XField]: модель ↔ пакет. Строгий режим требует все поля.</summary>
public static class XPacketConverter
{
    private static (FieldInfo Field, byte Id)[] GetSerializableFields(Type type)
    {
        return type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Select(field => (Field: field, Attribute: field.GetCustomAttribute<XFieldAttribute>()))
            .Where(item => item.Attribute is not null)
            .Select(item => (Field: item.Field, Id: item.Attribute!.FieldId))
            .ToArray();
    }

    public static XPacket ToPacket(object obj, PacketType type, PacketSubtype subtype, PacketCode code, bool strict = true)
    {
        ArgumentNullException.ThrowIfNull(obj);
        var fields = GetSerializableFields(obj.GetType());

        if (strict)
        {
            var duplicate = fields.GroupBy(field => field.Id).FirstOrDefault(group => group.Count() > 1);
            if (duplicate is not null)
                throw new InvalidOperationException($"ID поля {duplicate.Key} используется несколько раз.");
        }

        XPacket packet = XPacket.Create(type, subtype, code);
        foreach (var item in fields)
        {
            object? value = item.Field.GetValue(obj)
                ?? throw new InvalidOperationException($"Поле {item.Field.Name} не может быть null.");
            byte[] contents = XPacketSerializer.Serialize(value);
            if (contents.Length > ProtocolLimits.MaxFieldSize)
                throw new InvalidOperationException($"Поле {item.Field.Name} слишком большое.");
            packet.Fields.Add(new XPacketField
            {
                FieldId = item.Id,
                FieldSize = contents.Length,
                Contents = contents
            });
        }
        return packet;
    }

    public static T FromPacket<T>(XPacket packet, bool strict = true) where T : new()
    {
        ArgumentNullException.ThrowIfNull(packet);
        var fields = GetSerializableFields(typeof(T));

        if (strict)
        {
            var duplicateModelId = fields.GroupBy(field => field.Id).FirstOrDefault(group => group.Count() > 1);
            if (duplicateModelId is not null)
                throw new InvalidOperationException($"ID поля {duplicateModelId.Key} используется несколько раз в модели.");
            var duplicatePacketId = packet.Fields.GroupBy(field => field.FieldId).FirstOrDefault(group => group.Count() > 1);
            if (duplicatePacketId is not null)
                throw new InvalidOperationException($"Пакет содержит повторяющийся ID {duplicatePacketId.Key}.");
        }

        T obj = new();
        foreach (var item in fields)
        {
            XPacketField? packetField = packet.Fields.FirstOrDefault(field => field.FieldId == item.Id);
            if (packetField is null)
            {
                if (strict)
                    throw new InvalidOperationException($"В пакете отсутствует поле {item.Field.Name} (ID {item.Id}).");
                continue;
            }
            object value = XPacketSerializer.Deserialize(item.Field.FieldType, packetField.Contents);
            item.Field.SetValue(obj, value);
        }
        return obj;
    }
}