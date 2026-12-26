using Metro2033.Game.Enums;

namespace Metro2033.Game.Models;

public sealed class Station
{
    public int StationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public string LineColor { get; set; } = string.Empty;
    public bool IsSimple { get; set; }
    public bool IsTerminal { get; set; }
    public StationType Type { get; set; }
    public bool IsHomeStation { get; set; }
    public string FactionId { get; set; } = string.Empty;

    /// <summary>Территории станции; пересадочные узлы входят в несколько зон.</summary>
    public List<string> Zones { get; set; } = new();

    /// <summary>
    /// территория невыбранной фракции выключена — туннели завалены.
    /// Такая станция недоступна для движения, атак, захвата и восстановления.
    /// </summary>
    public bool IsInPlay { get; set; } = true;

    public int? OwnerPlayerId { get; set; }
    public ResourceType? ProducedResource { get; set; }
}