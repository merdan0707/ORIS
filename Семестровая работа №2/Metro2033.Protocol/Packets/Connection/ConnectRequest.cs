using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Connection;

/// <summary>Handshake. SessionToken непустой только при повторном подключении.</summary>
public class ConnectRequest
{
    [XField(1)]
    public string Nickname = string.Empty;

    [XField(2)]
    public string Email = string.Empty;

    [XField(3)]
    public string SessionToken = string.Empty;

    [XField(4)]
    public int ProtocolVersion;

    /// <summary>
    /// Просьба сбросить зависшую сохранённую партию и открыть чистое лобби.
    /// Удовлетворяется только если в партии нет ни одного подключённого игрока.
    /// </summary>
    [XField(5)]
    public bool RequestFreshLobby;
}