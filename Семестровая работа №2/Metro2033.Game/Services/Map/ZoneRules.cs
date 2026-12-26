using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>
/// в игре участвуют только территории выбранных фракций и Полис.
/// Зона фракции выводится из её домашних станций (данные поля).
/// Заброшенные станции зон не имеют и участвуют всегда.
/// </summary>
public static class ZoneRules
{
    public const string PolisZone = "purple";

    public static HashSet<string> GetActiveZones(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { PolisZone };
        foreach (PlayerGameState player in state.Players)
        foreach (Station home in state.Stations.Where(s => s.IsHomeStation && s.FactionId == player.FactionId))
            active.UnionWith(home.Zones);
        return active;
    }

    public static void ApplyToBoard(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        HashSet<string> active = GetActiveZones(state);
        foreach (Station station in state.Stations)
            station.IsInPlay = station.Zones.Count == 0 || station.Zones.Any(active.Contains);
    }
}