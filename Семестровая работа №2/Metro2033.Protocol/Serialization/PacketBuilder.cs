using Metro2033.Protocol.Enums;
using Metro2033.Protocol.Packets;
using Metro2033.Protocol.Packets.Common;
using Metro2033.Protocol.Packets.Connection;
using Metro2033.Protocol.Packets.Game;
using Metro2033.Protocol.Packets.Lobby;

namespace Metro2033.Protocol.Serialization;

public static class PacketBuilder
{
    public static XPacket CreateConnectRequest(ConnectRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.Connection, PacketSubtype.Request, PacketCode.ConnectRequest);

    public static XPacket CreateConnectAccepted(ConnectAccepted message) =>
        XPacketConverter.ToPacket(message, PacketType.Connection, PacketSubtype.Response, PacketCode.ConnectAccepted);

    public static XPacket CreateSelectFactionRequest(SelectFactionRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Request, PacketCode.SelectFactionRequest);

    public static XPacket CreateSelectHeroRequest(SelectHeroRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Request, PacketCode.SelectHeroRequest);

    public static XPacket CreateFactionSelectionResult(FactionSelectionResult message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Response, PacketCode.FactionSelectionResult);

    public static XPacket CreatePlayerReady(PlayerReady message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Request, PacketCode.PlayerReady);

    public static XPacket CreateStartGameRequest(StartGameRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Request, PacketCode.StartGameRequest);

    public static XPacket CreateRestartGameRequest(RestartGameRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Request, PacketCode.RestartGameRequest);

    public static XPacket CreateStartGame(StartGame message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Event, PacketCode.StartGame);

    public static XPacket CreateGameActionRequest(GameActionRequest message) =>
        XPacketConverter.ToPacket(message, PacketType.GameAction, PacketSubtype.Request, PacketCode.GameActionRequest);

    public static XPacket CreateGameActionResult(GameActionResult message) =>
        XPacketConverter.ToPacket(message, PacketType.GameAction, PacketSubtype.Response, PacketCode.GameActionResult);

    public static XPacket CreateGameStateUpdate(GameStateUpdate message) =>
        XPacketConverter.ToPacket(message, PacketType.GameState, PacketSubtype.Event, PacketCode.GameStateUpdate);

    public static XPacket CreateErrorMessage(ErrorMessage message) =>
        XPacketConverter.ToPacket(message, PacketType.Error, PacketSubtype.Response, PacketCode.Error);

    public static XPacket CreateLobbyState(LobbyState message) =>
        XPacketConverter.ToPacket(message, PacketType.Lobby, PacketSubtype.Event, PacketCode.LobbyState);

    public static XPacket Create(object message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message switch
        {
            ConnectRequest value => CreateConnectRequest(value),
            ConnectAccepted value => CreateConnectAccepted(value),
            SelectFactionRequest value => CreateSelectFactionRequest(value),
            SelectHeroRequest value => CreateSelectHeroRequest(value),
            FactionSelectionResult value => CreateFactionSelectionResult(value),
            PlayerReady value => CreatePlayerReady(value),
            StartGameRequest value => CreateStartGameRequest(value),
            RestartGameRequest value => CreateRestartGameRequest(value),
            StartGame value => CreateStartGame(value),
            GameActionRequest value => CreateGameActionRequest(value),
            GameActionResult value => CreateGameActionResult(value),
            GameStateUpdate value => CreateGameStateUpdate(value),
            ErrorMessage value => CreateErrorMessage(value),
            LobbyState value => CreateLobbyState(value),
            _ => throw new NotSupportedException($"Тип сообщения {message.GetType().Name} не поддерживается.")
        };
    }
}