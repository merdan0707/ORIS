using System.Reflection;
using System.Text.Json;
using Metro2033.Game.Enums;
using Metro2033.Game.Models;
using Metro2033.Game.Models.Content;
using Metro2033.Game.Models.Map;
using Metro2033.Game.Services;

namespace Metro2033.Game.Data;

/// <summary>Загружает неизменяемые игровые данные из встроенных JSON-ресурсов.</summary>
public sealed class GameContentLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public LoadedGameContent Load()
    {
        GameContentCatalog catalog = ReadResource<GameContentCatalog>("metro2033_seed.json");
        BoardData stationData = ReadResource<BoardData>("metro2033_stations.json");
        ValidateCatalog(catalog, stationData);

        Dictionary<string, int> stationIds = stationData.Stations
            .Select((station, index) => (SourceId: station.Id, NumericId: index + 1))
            .ToDictionary(x => x.SourceId, x => x.NumericId);

        List<Station> stations = stationData.Stations.Select(source => new Station
        {
            StationId = stationIds[source.Id],
            SourceId = source.Id,
            Name = source.Name,
            Type = source.Kind switch
            {
                "polis" => StationType.Polis,
                "hansa" => StationType.Hansa,
                "abandoned" => StationType.Abandoned,
                _ => StationType.Regular
            },
            IsHomeStation = !string.IsNullOrWhiteSpace(source.HomeOf),
            FactionId = source.HomeOf ?? string.Empty,
            ProducedResource = ParseResource(source.Resource),
            LineColor = source.LineColor,
            IsSimple = source.IsSimple,
            IsTerminal = source.IsTerminal,
            Zones = source.Zones.ToList(),
            IsInPlay = true
        }).ToList();

        List<StationConnection> connections = BuildConnections(stationData, stationIds);

        Dictionary<string, FactionDefinition> factions = catalog.Factions
            .ToDictionary(f => f.Id, f => CreateFactionDefinition(f, stationIds));
        Dictionary<string, EquipmentCardDefinition> equipment = ExpandEquipment(catalog.Equipment);
        Dictionary<string, MissionCardDefinition> missions = ExpandMissions(catalog.Quests);
        Dictionary<string, ThreatCardDefinition> firstThreats = ExpandThreats(catalog.Threats.Stage1);
        Dictionary<string, ThreatCardDefinition> secondThreats = ExpandThreats(catalog.Threats.Stage2);

        if (!new FactionDefinitionService().AreValid(factions) ||
            !new EquipmentCatalogService().IsValid(equipment) ||
            !new MissionCatalogService().IsValid(missions) ||
            !new ThreatCatalogService().IsValidPair(firstThreats, secondThreats))
            throw new InvalidDataException("Один из игровых каталогов не прошёл проверку целостности.");

        return new LoadedGameContent(catalog, stations, connections, factions,
            equipment, missions, firstThreats, secondThreats, stationIds);
    }

    private static T ReadResource<T>(string fileName)
    {
        string resourceName = $"Metro2033.Game.Data.{fileName}";
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден встроенный игровой файл {fileName}.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
               ?? throw new InvalidDataException($"Не удалось прочитать {fileName}.");
    }

    private static void ValidateCatalog(GameContentCatalog catalog, BoardData stations)
    {
        if (catalog.Factions.Count != 6 || catalog.Heroes.Count != 6 || catalog.Laws.Count != 7 ||
            catalog.CombatCards.Count != 7 || catalog.Equipment.Sum(x => x.Count) != 18 ||
            catalog.Quests.Sum(x => x.Count) != 18 || catalog.Threats.Stage1.Sum(x => x.Count) != 18 ||
            catalog.Threats.Stage2.Sum(x => x.Count) != 18)
            throw new InvalidDataException("Игровой каталог не соответствует количеству карт из правил.");

        if (stations.Stations.Count != 77 || stations.Stations.Select(x => x.Id).Distinct().Count() != 77)
            throw new InvalidDataException("Каталог поля должен содержать 77 уникальных станций.");

        HashSet<string> stationIds = stations.Stations.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (FactionCardData faction in catalog.Factions)
        {
            if (faction.HomeStations.Count != 3 ||
                faction.HomeStations.Select(x => x.StationId).Distinct().Count() != 3 ||
                faction.HomeStations.Any(x => !stationIds.Contains(x.StationId)))
                throw new InvalidDataException($"У фракции {faction.Id} должны быть три корректные домашние станции.");
        }

        HashSet<string> zoneIds = stations.Zones.ToHashSet(StringComparer.Ordinal);
        if (zoneIds.Count != stations.Zones.Count || zoneIds.Count == 0)
            throw new InvalidDataException("Каталог территорий содержит пустые или повторяющиеся идентификаторы.");

        foreach (BoardStationData station in stations.Stations)
        {
            if (string.IsNullOrWhiteSpace(station.Id) || string.IsNullOrWhiteSpace(station.Name))
                throw new InvalidDataException("У станции отсутствует идентификатор или название.");
            if (station.Zones.Any(zone => !zoneIds.Contains(zone)) ||
                station.Zones.Distinct(StringComparer.Ordinal).Count() != station.Zones.Count)
                throw new InvalidDataException($"Станция {station.Id} содержит неизвестную или повторяющуюся территорию.");
            foreach (string adjacentId in station.Transfers.Concat(station.Links).Concat(station.RingLinks))
                if (!stationIds.Contains(adjacentId))
                    throw new InvalidDataException($"Станция {station.Id} ссылается на неизвестную станцию {adjacentId}.");
        }
    }

    private static List<StationConnection> BuildConnections(BoardData board, IReadOnlyDictionary<string, int> ids)
    {
        var edges = new Dictionary<(int First, int Second), StationConnectionType>();

        foreach (BoardStationData station in board.Stations)
        {
            Add(station.Transfers, StationConnectionType.Transition);
            Add(station.Links, StationConnectionType.Tunnel);
            Add(station.RingLinks, StationConnectionType.Tunnel);

            void Add(IEnumerable<string> adjacent, StationConnectionType type)
            {
                foreach (string targetId in adjacent)
                {
                    int firstId = ids[station.Id];
                    int secondId = ids[targetId];
                    var key = (Math.Min(firstId, secondId), Math.Max(firstId, secondId));
                    if (edges.TryGetValue(key, out StationConnectionType existing) && existing != type)
                        throw new InvalidDataException($"Связь {station.Id} — {targetId} имеет противоречивые типы.");
                    edges[key] = type;
                }
            }
        }

        // правила разрешают атаку Чеховская → Площадь Революции через Полис,
        // чего нет в исходной схеме. Перегон добавляется симметрично.
        if (RuleOptions.AddChekhovskayaBorovitskayaTunnel &&
            ids.TryGetValue("chekhovskaya", out int chekhovskaya) &&
            ids.TryGetValue("borovitskaya", out int borovitskaya))
        {
            var key = (Math.Min(chekhovskaya, borovitskaya), Math.Max(chekhovskaya, borovitskaya));
            if (!edges.ContainsKey(key))
                edges[key] = StationConnectionType.Tunnel;
        }

        return edges.Select(edge => new StationConnection
        {
            FromStationId = edge.Key.First,
            ToStationId = edge.Key.Second,
            Type = edge.Value
        }).ToList();
    }

    private static FactionDefinition CreateFactionDefinition(
        FactionCardData faction, IReadOnlyDictionary<string, int> stationIds)
    {
        var result = new FactionDefinition
        {
            FactionId = faction.Id,
            Name = faction.Name,
            HomeStationIds = faction.HomeStations.Select(home => stationIds[home.StationId]).ToList()
        };

        JsonElement bonus = faction.StartBonus;
        string type = bonus.TryGetProperty("type", out JsonElement typeValue)
            ? typeValue.GetString() ?? string.Empty
            : string.Empty;

        if (type == "resource")
        {
            ResourceType? resource = ParseResource(bonus.GetProperty("resource").GetString());
            if (resource.HasValue)
                result.StartingResources[resource.Value] = bonus.GetProperty("amount").GetInt32();
        }
        else if (type == "army_strength")
        {
            result.StartingArmyBonus = Math.Max(0, bonus.GetProperty("value").GetInt32() - 2);
        }
        else if (type == "equipment_card")
        {
            result.StartingEquipmentCardIds.Add("__draw_one__");
        }
        else if (type == "quest_card")
        {
            result.StartingMissionCardIds.Add("__draw_one__");
        }

        return result;
    }

    private static Dictionary<string, EquipmentCardDefinition> ExpandEquipment(IEnumerable<EquipmentCardData> source)
    {
        var result = new Dictionary<string, EquipmentCardDefinition>(StringComparer.Ordinal);
        foreach (EquipmentCardData card in source)
            for (int copy = 1; copy <= card.Count; copy++)
            {
                string id = $"{card.Id}_{copy:00}";
                result.Add(id, new EquipmentCardDefinition
                {
                    CardId = id,
                    BaseCardId = card.Id,
                    Name = card.Name,
                    PropertyDescription = card.Text,
                    Strength = card.Strength,
                    Speed = card.Speed,
                    BonusVsThreatType = card.BonusVsThreatType,
                    StrengthVsType = card.StrengthVsType,
                    OneShot = card.OneShot
                });
            }
        return result;
    }

    private static Dictionary<string, MissionCardDefinition> ExpandMissions(IEnumerable<QuestCardData> source)
    {
        var result = new Dictionary<string, MissionCardDefinition>(StringComparer.Ordinal);
        foreach (QuestCardData card in source)
            for (int copy = 1; copy <= card.Count; copy++)
            {
                string id = $"{card.Id}_{copy:00}";
                result.Add(id, new MissionCardDefinition
                {
                    CardId = id,
                    BaseCardId = card.Id,
                    Name = card.Name,
                    ConditionDescription = card.Condition,
                    AbilityDescription = card.SpecialProperty,
                    VictoryPoints = card.VictoryPoints
                });
            }
        return result;
    }

    private static Dictionary<string, ThreatCardDefinition> ExpandThreats(IEnumerable<ThreatCardData> source)
    {
        var result = new Dictionary<string, ThreatCardDefinition>(StringComparer.Ordinal);
        foreach (ThreatCardData card in source)
            for (int copy = 1; copy <= card.Count; copy++)
            {
                string id = $"{card.Id}_{copy:00}";
                result.Add(id, new ThreatCardDefinition
                {
                    CardId = id,
                    BaseCardId = card.Id,
                    Name = card.Name,
                    Type = Enum.Parse<ThreatType>(card.Type, true),
                    Strength = card.Strength,
                    BonusStrength = card.BonusStrength,
                    BonusIfStationHasTransfer = card.BonusIfStationHasTransfer,
                    RewardDescription = card.Reward.GetRawText()
                });
            }
        return result;
    }

    public static ResourceType? ParseResource(string? value) => value?.ToLowerInvariant() switch
    {
        "pig" => ResourceType.Pigs,
        "mushroom" => ResourceType.Mushrooms,
        "ammo" => ResourceType.Ammo,
        _ => null
    };
}

public sealed record LoadedGameContent(
    GameContentCatalog Catalog,
    IReadOnlyList<Station> Stations,
    IReadOnlyList<StationConnection> Connections,
    IReadOnlyDictionary<string, FactionDefinition> Factions,
    IReadOnlyDictionary<string, EquipmentCardDefinition> Equipment,
    IReadOnlyDictionary<string, MissionCardDefinition> Missions,
    IReadOnlyDictionary<string, ThreatCardDefinition> FirstStageThreats,
    IReadOnlyDictionary<string, ThreatCardDefinition> SecondStageThreats,
    IReadOnlyDictionary<string, int> StationIds);