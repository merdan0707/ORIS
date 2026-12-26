using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

/// <summary>Публичная карточка игрока в списке подключённых.</summary>
public sealed class LobbyPlayerInfo
{
    [XField(1)]
    public int PlayerId;

    [XField(2)]
    public string Nickname = string.Empty;

    [XField(3)]
    public string FactionId = string.Empty;

    [XField(4)]
    public string HeroId = string.Empty;

    [XField(5)]
    public bool IsReady;

    [XField(6)]
    public string Email = string.Empty;
}