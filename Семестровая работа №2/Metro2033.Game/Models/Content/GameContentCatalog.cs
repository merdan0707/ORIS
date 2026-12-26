using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metro2033.Game.Models.Content;

public sealed class GameContentCatalog
{
    [JsonPropertyName("meta")] public JsonElement Meta { get; set; }
    [JsonPropertyName("constants")] public Dictionary<string, JsonElement> Constants { get; set; } = new();
    [JsonPropertyName("round_track")] public RoundTrackData RoundTrack { get; set; } = new();
    [JsonPropertyName("factions")] public List<FactionCardData> Factions { get; set; } = new();
    [JsonPropertyName("heroes")] public List<HeroCardData> Heroes { get; set; } = new();
    [JsonPropertyName("laws")] public List<LawCardData> Laws { get; set; } = new();
    [JsonPropertyName("combat_cards")] public List<CombatCardData> CombatCards { get; set; } = new();
    [JsonPropertyName("equipment")] public List<EquipmentCardData> Equipment { get; set; } = new();
    [JsonPropertyName("quests")] public List<QuestCardData> Quests { get; set; } = new();
    [JsonPropertyName("threats")] public ThreatStagesData Threats { get; set; } = new();
}

public sealed class RoundTrackData
{
    [JsonPropertyName("start_cell")] public StartCellData StartCell { get; set; } = new();
    [JsonPropertyName("cycle")] public List<RoundCellData> Cycle { get; set; } = new();
    [JsonPropertyName("note")] public string Note { get; set; } = string.Empty;
}
public sealed class StartCellData { [JsonPropertyName("produce")] public Dictionary<string, int> Produce { get; set; } = new(); }
public sealed class RoundCellData
{
    [JsonPropertyName("index")] public int Index { get; set; }
    [JsonPropertyName("resources")] public List<string> Resources { get; set; } = new();
    [JsonPropertyName("law")] public bool Law { get; set; }
    [JsonPropertyName("threat")] public bool Threat { get; set; }
}
public sealed class FactionCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("ability")] public string Ability { get; set; } = string.Empty;
    [JsonPropertyName("start_bonus")] public JsonElement StartBonus { get; set; }
    [JsonPropertyName("home_stations")] public List<HomeStationData> HomeStations { get; set; } = new();
}
public sealed class HomeStationData
{
    [JsonPropertyName("station_id")] public string StationId { get; set; } = string.Empty;
    [JsonPropertyName("resource")] public string Resource { get; set; } = string.Empty;
}
public sealed class HeroCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("speed")] public int Speed { get; set; }
    [JsonPropertyName("strength")] public int Strength { get; set; }
    [JsonPropertyName("ability")] public string Ability { get; set; } = string.Empty;
}
public sealed class LawCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
}
public sealed class CombatCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("bonus")] public int Bonus { get; set; }
    [JsonPropertyName("bonus_vs_type")] public string? BonusVsType { get; set; }
    [JsonPropertyName("bonus_vs")] public int? BonusVs { get; set; }
}
public sealed class EquipmentCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("strength")] public int Strength { get; set; }
    [JsonPropertyName("speed")] public int Speed { get; set; }
    [JsonPropertyName("bonus_vs_threat_type")] public string? BonusVsThreatType { get; set; }
    [JsonPropertyName("strength_vs_type")] public int StrengthVsType { get; set; }
    [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
    [JsonPropertyName("one_shot")] public bool OneShot { get; set; }
}
public sealed class QuestCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("condition")] public string Condition { get; set; } = string.Empty;
    [JsonPropertyName("special_property")] public string SpecialProperty { get; set; } = string.Empty;
    [JsonPropertyName("victory_points")] public int VictoryPoints { get; set; }
}
public sealed class ThreatStagesData
{
    [JsonPropertyName("stage1")] public List<ThreatCardData> Stage1 { get; set; } = new();
    [JsonPropertyName("stage2")] public List<ThreatCardData> Stage2 { get; set; } = new();
}
public sealed class ThreatCardData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("strength")] public int Strength { get; set; }
    [JsonPropertyName("bonus_strength")] public int? BonusStrength { get; set; }
    [JsonPropertyName("bonus_if_station_has_transfer")] public bool? BonusIfStationHasTransfer { get; set; }
    [JsonPropertyName("reward")] public JsonElement Reward { get; set; }
    [JsonPropertyName("count")] public int Count { get; set; }
}
public sealed class BoardData
{
    [JsonPropertyName("zones")] public List<string> Zones { get; set; } = new();
    [JsonPropertyName("polis_stations")] public List<PolisStationData> PolisStations { get; set; } = new();
    [JsonPropertyName("stations")] public List<BoardStationData> Stations { get; set; } = new();
}
public sealed class PolisStationData
{
    [JsonPropertyName("station_id")] public string StationId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("line_color")] public string LineColor { get; set; } = string.Empty;
}
public sealed class BoardStationData
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("line_color")] public string LineColor { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;
    [JsonPropertyName("home_of")] public string? HomeOf { get; set; }
    [JsonPropertyName("resource")] public string? Resource { get; set; }
    [JsonPropertyName("is_simple")] public bool IsSimple { get; set; }
    [JsonPropertyName("is_terminal")] public bool IsTerminal { get; set; }
    [JsonPropertyName("transfers")] public List<string> Transfers { get; set; } = new();
    [JsonPropertyName("links")] public List<string> Links { get; set; } = new();
    [JsonPropertyName("ring_links")] public List<string> RingLinks { get; set; } = new();
    [JsonPropertyName("zones")] public List<string> Zones { get; set; } = new();
}
