using Metro2033.Game.Enums;

namespace Metro2033.Game.Models.Map;

public sealed class StationConnection
{
    public int FromStationId { get; set; }

    public int ToStationId { get; set; }

    public StationConnectionType Type { get; set; }
}