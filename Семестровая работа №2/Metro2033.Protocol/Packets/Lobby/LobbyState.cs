using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public sealed class LobbyState
{
    [XField(1)]
    public List<LobbyPlayerInfo> Players = new();

    /// <summary>faction | hero | ready.</summary>
    [XField(2)]
    public string SelectionStage = "faction";

    [XField(3)]
    public int CurrentSelectionPlayerId;

    [XField(4)]
    public int StateVersion;
}