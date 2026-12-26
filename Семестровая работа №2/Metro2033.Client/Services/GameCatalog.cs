using Metro2033.Game.Services;

namespace Metro2033.Client.Services;

/// <summary>
/// Неизменяемый игровой контент + справочные имена/цвета для интерфейса.
/// Загружается один раз; сервер остаётся единственным источником истины по состоянию.
/// </summary>
public sealed class GameCatalog
{
    public LoadedGameContent Content { get; }
    public MapService Map { get; } = new();

    public GameCatalog()
    {
        Content = new GameContentLoader().Load();
    }

    public IReadOnlyList<FactionCardData> Factions => Content.Catalog.Factions;
    public IReadOnlyList<HeroCardData> Heroes => Content.Catalog.Heroes;
    public IReadOnlyList<LawCardData> Laws => Content.Catalog.Laws;
    public IReadOnlyList<RoundCellData> Track => Content.Catalog.RoundTrack.Cycle;

    // Справочники
    public Station? Station(GameState? state, int id) =>
        state?.Stations.FirstOrDefault(s => s.StationId == id);

    public string StationName(GameState? state, int id) => Station(state, id)?.Name ?? $"#{id}";

    public PlayerGameState? Player(GameState? state, int? id) =>
        id is int value ? state?.Players.FirstOrDefault(p => p.PlayerId == value) : null;

    public LawCardData? Law(string? id) =>
        id is null ? null : Laws.FirstOrDefault(l => l.Id == id);

    public EquipmentCardDefinition? Equipment(string? id) =>
        id is not null && Content.Equipment.TryGetValue(id, out var card) ? card : null;

    public MissionCardDefinition? Mission(string? id) =>
        id is not null && Content.Missions.TryGetValue(id, out var card) ? card : null;

    public ThreatCardDefinition? Threat(string? id, GameStage stage) =>
        id is null ? null
        : (stage == GameStage.First ? Content.FirstStageThreats : Content.SecondStageThreats)
            .TryGetValue(id, out var card) ? card : null;

    public CombatCardData? CombatCard(string? id) =>
        id is null ? null : Content.Catalog.CombatCards.FirstOrDefault(c => c.Id == id);

    public FactionCardData? Faction(string? id) =>
        id is null ? null : Factions.FirstOrDefault(f => f.Id == id);

    public HeroCardData? Hero(string? id) =>
        id is null ? null : Heroes.FirstOrDefault(h => h.Id == id);

    public IReadOnlyList<Station> HomeStations(string factionId) =>
        Content.Factions.TryGetValue(factionId, out var faction)
            ? faction.HomeStationIds
                .Select(id => Content.Stations.First(s => s.StationId == id))
                .ToList()
            : Array.Empty<Station>();

    // ── Отображение ────────────────────────────────────────────────────────
    public static string FactionColor(string? id) => id switch
    {
        "arbat" => "#3E7BFA",
        "bandits" => "#F2C230",
        "bauman" => "#C0417A",
        "c1905" => "#F07A28",
        "redline" => "#E23B3B",
        "reich" => "#3FA65C",
        _ => "#7C8B98"
    };

    public static string LineColor(string? line) => line switch
    {
        "orange" => "#F58220",
        "red" => "#E32636",
        "purple" => "#9B59B6",
        "blue" => "#2C9CD4",
        "pink" => "#E86EA0",
        "green" => "#3FA65C",
        "gray" => "#8A97A3",
        "lime" => "#9BCB3B",
        "yellow" => "#F2C230",
        "ring" => "#A9742F",
        _ => "#7C8B98"
    };

    public static string ResourceName(ResourceType type) => type switch
    {
        ResourceType.Pigs => "Свиньи",
        ResourceType.Mushrooms => "Грибы",
        ResourceType.Ammo => "Патроны",
        _ => "—"
    };

    public static string ResourceShort(ResourceType type) => type switch
    {
        ResourceType.Pigs => "С",
        ResourceType.Mushrooms => "Г",
        ResourceType.Ammo => "П",
        _ => "?"
    };

    public static string ResourceColor(ResourceType type) => type switch
    {
        ResourceType.Pigs => "#E58FA0",
        ResourceType.Mushrooms => "#D2A24C",
        ResourceType.Ammo => "#79C7E8",
        _ => "#7C8B98"
    };

    public static ResourceType ParseResource(string text) => text.ToLowerInvariant() switch
    {
        "pig" or "pigs" => ResourceType.Pigs,
        "mushroom" or "mushrooms" => ResourceType.Mushrooms,
        _ => ResourceType.Ammo
    };

    public static string PhaseName(GamePhase phase) => phase switch
    {
        GamePhase.Events => "События",
        GamePhase.Mobilization => "Мобилизация",
        GamePhase.ArmyActions => "Действия армии",
        GamePhase.HeroActions => "Действия героя",
        GamePhase.RoundEnd => "Конец раунда",
        _ => "—"
    };

    public static string PhaseShort(GamePhase phase) => phase switch
    {
        GamePhase.Events => "I",
        GamePhase.Mobilization => "II",
        GamePhase.ArmyActions => "III",
        GamePhase.HeroActions => "IV",
        GamePhase.RoundEnd => "V",
        _ => "?"
    };

    public static string ThreatTypeName(ThreatType type) => type switch
    {
        ThreatType.Physical => "физическая",
        ThreatType.Biological => "биологическая",
        ThreatType.Radiation => "радиационная",
        _ => "—"
    };

    public static string ThreatTypeColor(ThreatType type) => type switch
    {
        ThreatType.Physical => "#E24B36",
        ThreatType.Biological => "#57E39B",
        ThreatType.Radiation => "#A97BFF",
        _ => "#7C8B98"
    };

    public static string BattleTypeName(BattleCardType type) => type switch
    {
        BattleCardType.Attack => "атака",
        BattleCardType.Defense => "защита",
        BattleCardType.Maneuver => "манёвры",
        _ => "—"
    };

    public static string StationTypeName(StationType type) => type switch
    {
        StationType.Polis => "Полис",
        StationType.Hansa => "Ганза",
        StationType.Abandoned => "Заброшенная",
        _ => "Станция"
    };

    public string FactionName(string? id) => Faction(id)?.Name ?? "Фракция не выбрана";
    public string HeroName(string? id) => Hero(id)?.Name ?? "Герой не выбран";

    /// <summary>Свойство задания меняет силу армии или героя — используется панелью действий.</summary>
    public static bool IsArmyModifier(string baseCardId) =>
        baseCardId is "best_defense" or "expansion" or "pig_trader" or "mushroom_supplier";

    public static bool IsHeroModifier(string baseCardId) =>
        baseCardId is "recon_in_force" or "lone_wolf" or "pig_master" or "honorary_farmer";

    public static bool IsTeleport(string baseCardId) => baseCardId is "bounty_hunter" or "arsenal_guard";

    public static bool IsAttackPermission(string baseCardId) => baseCardId is "new_order" or "arms_dealer";

    public int EquipmentLimit(GameState state, PlayerGameState player) =>
        (state.CurrentStage == GameStage.First ? 2 : 3) + (player.Hero.HeroId == "melnik" ? 1 : 0);

    public int EffectiveSpeed(PlayerGameState player)
    {
        int speed = player.Hero.Speed;
        foreach (string id in player.EquipmentCardIds)
            speed += Equipment(id)?.Speed ?? 0;
        return Math.Max(0, speed);
    }

    public int HeroStrength(PlayerGameState player, ThreatType? threatType = null)
    {
        int strength = Math.Max(0, player.Hero.Strength + player.PendingHeroCombatModifier);
        foreach (string id in player.EquipmentCardIds)
        {
            var card = Equipment(id);
            if (card is null) continue;
            strength += card.Strength;
            if (threatType.HasValue && card.BonusVsThreatType is not null &&
                string.Equals(card.BonusVsThreatType, threatType.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                strength += card.StrengthVsType - card.Strength;
        }
        return Math.Max(0, strength);
    }

    public bool HasEquipment(PlayerGameState player, string baseCardId) =>
        player.EquipmentCardIds.Any(id => Equipment(id)?.BaseCardId == baseCardId);

    public bool IsOwnFactionStation(PlayerGameState player, Station station) =>
        station.FactionId == player.FactionId ||
        HasEquipment(player, "draisine") && player.Hero.CurrentStationId == station.StationId;

    public bool CanTradeHere(PlayerGameState player, Station station) =>
        station.Type == StationType.Hansa ||
        player.Hero.HeroId == "khan" && IsOwnFactionStation(player, station);
    
    /// <summary>Стартовый бонус фракции</summary>
    public string StartBonusText(System.Text.Json.JsonElement bonus)
    {
        if (bonus.ValueKind != System.Text.Json.JsonValueKind.Object) return "—";
        string type = bonus.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
        int amount = bonus.TryGetProperty("amount", out var a) && a.TryGetInt32(out int n) ? n : 1;
        return type switch
        {
            "resource" => $"{amount} × {ResourceName(ParseResource(bonus.TryGetProperty("resource", out var r) ? r.GetString() ?? "" : ""))}",
            "army_strength" => $"армия силой {bonus.GetProperty("value").GetInt32()}",
            "equipment_card" => "1 карта снаряжения",
            "quest_card" => "1 карта задания",
            _ => "—"
        };
    }
}