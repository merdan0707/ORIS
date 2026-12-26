using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Lobby;

public sealed class SelectHeroRequest
{
    [XField(1)]
    public string HeroId = string.Empty;

    /// <summary>SourceId домашней станции для фигурки героя; пусто = первая домашняя.</summary>
    [XField(2)]
    public string StationSourceId = string.Empty;
}