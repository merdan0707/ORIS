using System.Text.Json;
using Metro2033.Game.Models;

namespace Metro2033.Game.Serialization;

/// <summary>
/// Единая точка JSON-сериализации игрового состояния для сетевых снимков
/// и внутренних копий состояния. Формат намеренно сохраняет настройки
/// JsonSerializer по умолчанию, чтобы не менять существующий wire-format.
/// </summary>
public static class GameStateSerializer
{
    public static byte[] Serialize(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.SerializeToUtf8Bytes(state);
    }

    public static GameState Deserialize(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
            throw new InvalidDataException("Получен пустой снимок игрового состояния.");

        return JsonSerializer.Deserialize<GameState>(payload)
            ?? throw new InvalidDataException("Не удалось прочитать снимок игрового состояния.");
    }
}
