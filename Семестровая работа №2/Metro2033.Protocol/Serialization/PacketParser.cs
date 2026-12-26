using Metro2033.Protocol.Enums;
using Metro2033.Protocol.Packets;
using Metro2033.Protocol.Packets.Common;
using Metro2033.Protocol.Packets.Connection;
using Metro2033.Protocol.Packets.Game;
using Metro2033.Protocol.Packets.Lobby;

namespace Metro2033.Protocol.Serialization;

public static class PacketParser
{
    public static object Parse(XPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return packet.PacketCode switch
        {
            PacketCode.ConnectRequest => ParseMessage<ConnectRequest>(packet, PacketType.Connection, PacketSubtype.Request),
            PacketCode.ConnectAccepted => ParseMessage<ConnectAccepted>(packet, PacketType.Connection, PacketSubtype.Response),
            PacketCode.SelectFactionRequest => ParseMessage<SelectFactionRequest>(packet, PacketType.Lobby, PacketSubtype.Request),
            PacketCode.SelectHeroRequest => ParseMessage<SelectHeroRequest>(packet, PacketType.Lobby, PacketSubtype.Request),
            PacketCode.FactionSelectionResult => ParseMessage<FactionSelectionResult>(packet, PacketType.Lobby, PacketSubtype.Response),
            PacketCode.PlayerReady => ParseMessage<PlayerReady>(packet, PacketType.Lobby, PacketSubtype.Request),
            PacketCode.StartGameRequest => ParseMessage<StartGameRequest>(packet, PacketType.Lobby, PacketSubtype.Request),
            PacketCode.RestartGameRequest => ParseMessage<RestartGameRequest>(packet, PacketType.Lobby, PacketSubtype.Request),
            PacketCode.StartGame => ParseMessage<StartGame>(packet, PacketType.Lobby, PacketSubtype.Event),
            PacketCode.GameActionRequest => ParseMessage<GameActionRequest>(packet, PacketType.GameAction, PacketSubtype.Request),
            PacketCode.GameActionResult => ParseMessage<GameActionResult>(packet, PacketType.GameAction, PacketSubtype.Response),
            PacketCode.GameStateUpdate => ParseMessage<GameStateUpdate>(packet, PacketType.GameState, PacketSubtype.Event),
            PacketCode.Error => ParseMessage<ErrorMessage>(packet, PacketType.Error, PacketSubtype.Response),
            PacketCode.LobbyState => ParseMessage<LobbyState>(packet, PacketType.Lobby, PacketSubtype.Event),
            _ => throw new InvalidDataException($"Неизвестный код пакета: {packet.PacketCode}.")
        };
    }

    private static T ParseMessage<T>(XPacket packet, PacketType expectedType, PacketSubtype expectedSubtype)
        where T : new()
    {
        if (packet.PacketType != expectedType)
            throw new InvalidDataException($"Неверный тип пакета: {packet.PacketType}.");
        if (packet.PacketSubtype != expectedSubtype)
            throw new InvalidDataException($"Неверный подтип пакета: {packet.PacketSubtype}.");
        return XPacketConverter.FromPacket<T>(packet);
    }
}