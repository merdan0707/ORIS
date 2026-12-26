using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Metro2033.Protocol.Serialization;

/// <summary>Кодирование примитивов фиксированной ширины (LE), строк UTF-8, сложных типов JSON.</summary>
public static class XPacketSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IncludeFields = true
    };

    public static byte[] Serialize<T>(T value)
    {
        return Serialize((object?)value ?? throw new ArgumentNullException(nameof(value)));
    }

    public static byte[] Serialize(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Type type = value.GetType();

        if (type.IsEnum)
        {
            byte[] enumBytes = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(enumBytes, Convert.ToInt32(value));
            return enumBytes;
        }

        switch (value)
        {
            case byte[] bytes:
                return bytes.ToArray();
            case string text:
                return Encoding.UTF8.GetBytes(text);
            case byte number:
                return new[] { number };
            case int number:
                byte[] intBytes = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(intBytes, number);
                return intBytes;
            case long number:
                byte[] longBytes = new byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(longBytes, number);
                return longBytes;
            case bool boolean:
                return new[] { boolean ? (byte)1 : (byte)0 };
            case float number:
                byte[] floatBytes = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(floatBytes, BitConverter.SingleToInt32Bits(number));
                return floatBytes;
            case double number:
                byte[] doubleBytes = new byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(doubleBytes, BitConverter.DoubleToInt64Bits(number));
                return doubleBytes;
            default:
                return JsonSerializer.SerializeToUtf8Bytes(value, type, JsonOptions);
        }
    }

    public static T Deserialize<T>(byte[] data)
    {
        return (T)Deserialize(typeof(T), data);
    }

    public static object Deserialize(Type type, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(data);

        if (type == typeof(byte[]))
            return data.ToArray();
        if (type == typeof(byte))
        {
            if (data.Length != 1) throw new ArgumentException("Для byte требуется 1 байт.");
            return data[0];
        }
        if (type == typeof(int))
        {
            if (data.Length != 4) throw new ArgumentException("Для int требуется 4 байта.");
            return BinaryPrimitives.ReadInt32LittleEndian(data);
        }
        if (type == typeof(long))
        {
            if (data.Length != 8) throw new ArgumentException("Для long требуется 8 байт.");
            return BinaryPrimitives.ReadInt64LittleEndian(data);
        }
        if (type == typeof(bool))
        {
            if (data.Length != 1 || data[0] > 1) throw new ArgumentException("Некорректное значение bool.");
            return data[0] == 1;
        }
        if (type.IsEnum)
        {
            if (data.Length != 4) throw new ArgumentException("Для enum требуется 4 байта.");
            int enumValue = BinaryPrimitives.ReadInt32LittleEndian(data);
            object converted = Convert.ChangeType(enumValue, Enum.GetUnderlyingType(type));
            return Enum.ToObject(type, converted);
        }
        if (type == typeof(string))
            return Encoding.UTF8.GetString(data);
        if (type == typeof(float))
        {
            if (data.Length != 4) throw new ArgumentException("Для float требуется 4 байта.");
            return BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data));
        }
        if (type == typeof(double))
        {
            if (data.Length != 8) throw new ArgumentException("Для double требуется 8 байт.");
            return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(data));
        }

        return JsonSerializer.Deserialize(data, type, JsonOptions)
            ?? throw new JsonException($"Не удалось десериализовать тип {type.Name}.");
    }
}