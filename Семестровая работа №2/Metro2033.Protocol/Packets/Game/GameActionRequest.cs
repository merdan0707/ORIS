using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Game;

/// <summary>Команда игрока. Отправитель определяется сервером по соединению, не по payload.</summary>
public class GameActionRequest
{
    /// <summary>Идентификатор команды для сопоставления ответа.</summary>
    [XField(1)]
    public int ActionId;

    /// <summary>Тип команды из <see cref="GameActionTypes"/>.</summary>
    [XField(2)]
    public string ActionType = string.Empty;

    /// <summary>Данные команды: UTF-8 строка или JSON UTF-8 (контракт в GameActionTypes).</summary>
    [XField(3)]
    public byte[] Payload = Array.Empty<byte>();
}