using Metro2033.Game.Services;

namespace Metro2033.Client.Services;

/// <summary>Общее состояние выбора цели: его читают поле и панель действий.</summary>
public sealed class ActionContext
{
    public BoardMode Mode { get; set; } = BoardMode.None;
    public int? Selected { get; set; }
    public string DefenseMode { get; set; } = "army";
    public string Payment { get; set; } = "Ammo";
    public bool UseGrenade { get; set; }

    public void Reset()
    {
        Mode = BoardMode.None;
        Selected = null;
        UseGrenade = false;
    }
}

/// <summary>
/// Клиентские подсказки по правилам. Тяжёлые вычисления (обход поля, резерв)
/// кэшируются по ссылке на снимок: новый снимок — новый объект, кэш сбрасывается сам.
/// </summary>
public static class ActionRules
{
    private static GameState? _supplyState;
    private static readonly int[] SupplyCache = new int[4];

    private static GameState? _targetsState;
    private static int _targetsPlayer;
    private static IReadOnlyList<int> _targets = Array.Empty<int>();

    private static GameState? _routesState;
    private static int _routesPlayer, _routesSpeed;
    private static Dictionary<int, List<int>> _routes = new();

    private static readonly MapService Map = new();
    private static readonly ResourceSupplyService SupplyService = new();

    public static int[] TurnOrder(GameState state)
    {
        var ordered = state.Players.OrderBy(p => p.PlayerId).ToArray();
        if (ordered.Length == 0) return Array.Empty<int>();
        int first = Array.FindIndex(ordered, p => p.PlayerId == state.FirstPlayerId);
        if (first < 0) first = 0;
        return Enumerable.Range(0, ordered.Length).Select(i => ordered[(first + i) % ordered.Length].PlayerId).ToArray();
    }

    public static int ExpectedVoter(GameState state) =>
        state.PendingLawId is null ? 0 : TurnOrder(state).FirstOrDefault(id => !state.LawVotes.ContainsKey(id));

    public static int NextThreatDeclarer(GameState state) =>
        state.ThreatTargetPlayerIds.FirstOrDefault(id => !state.ThreatDefenseSelections.ContainsKey(id));

    public static int NextPolisStation(GameState state) =>
        state.PendingPolisStationIds.FirstOrDefault(id => !state.PolisProductionChoices.ContainsKey(id));

    public static bool HasEventDecision(GameState state, int playerId)
    {
        if (state.PendingThreatRewards.Count > 0) return state.PendingThreatRewards[0].PlayerId == playerId;
        if (state.IsRoundThreatPending)
            return state.PendingThreatCardId is null
                ? NextThreatDeclarer(state) == playerId
                : state.ThreatModifierChooserPlayerId == playerId;
        if (NextPolisStation(state) is int polis && polis != 0)
            return state.Stations.FirstOrDefault(s => s.StationId == polis)?.OwnerPlayerId == playerId;
        if (state.PendingTaxationPlayerIds.Count > 0) return state.PendingTaxationPlayerIds[0] == playerId;
        if (state.PendingColonizationPlayerIds.Count > 0) return state.PendingColonizationPlayerIds[0] == playerId;
        if (state.PendingLawChooserPlayerId == playerId) return true;
        return ExpectedVoter(state) == playerId && playerId != 0;
    }

    public static (int Pigs, int Mushrooms, int Ammo) CaptureCost(GameState state, Station target) =>
        (target.OwnerPlayerId is null ? 1 : 0, 1, state.ActiveLawId == "expansion_limit" ? 1 : 0);

    public static bool CanPayCapture(GameState state, PlayerGameState player, Station target)
    {
        var cost = CaptureCost(state, target);
        return player.Pigs >= cost.Pigs && player.Mushrooms >= cost.Mushrooms && player.Ammo >= cost.Ammo;
    }

    public static (int Upkeep, int Recruits, int Conversion) MobilizeCost(GameState state, PlayerGameState player, int desired)
    {
        int upkeep = Math.Max(0, Math.Min(player.ArmyStrength, desired) - 5);
        int recruits = Math.Max(0, desired - player.ArmyStrength);
        return (upkeep, recruits, state.ActiveLawId == "conversion" ? recruits : 0);
    }

    public static bool CanAffordMobilize(GameState state, PlayerGameState player, int desired)
    {
        var cost = MobilizeCost(state, player, desired);
        return player.Pigs >= cost.Upkeep + cost.Recruits &&
               player.Ammo >= cost.Recruits &&
               player.Mushrooms >= cost.Conversion;
    }

    public static bool NeedsPactPayment(GameState state, Station target, int attackerId) =>
        state.ActiveLawId == "non_aggression" && target.OwnerPlayerId.HasValue && target.OwnerPlayerId != attackerId;

    public static IReadOnlyList<ResourceType> CellResources(GameState state, GameCatalog catalog) =>
        state.RoundTrackIndex == 0
            ? new[] { ResourceType.Pigs, ResourceType.Mushrooms, ResourceType.Ammo }
            : catalog.Track.FirstOrDefault(c => c.Index == state.RoundTrackIndex)?.Resources
                .Select(GameCatalog.ParseResource).Distinct().ToArray()
              ?? Array.Empty<ResourceType>();

    /// <summary>Остаток общего резерва. Считается один раз на снимок состояния.</summary>
    public static int Supply(GameState state, ResourceType resource)
    {
        if (!ReferenceEquals(_supplyState, state))
        {
            SupplyCache[(int)ResourceType.Pigs] = SupplyService.GetAvailable(state, ResourceType.Pigs);
            SupplyCache[(int)ResourceType.Mushrooms] = SupplyService.GetAvailable(state, ResourceType.Mushrooms);
            SupplyCache[(int)ResourceType.Ammo] = SupplyService.GetAvailable(state, ResourceType.Ammo);
            _supplyState = state;
        }
        return SupplyCache[(int)resource];
    }

    /// <summary>Досягаемые армией станции. Обход поля выполняется один раз на снимок и игрока.</summary>
    public static IReadOnlyList<int> ArmyTargets(GameState state, int playerId)
    {
        if (ReferenceEquals(_targetsState, state) && _targetsPlayer == playerId) return _targets;
        _targets = Map.GetArmyStationTargets(state, playerId);
        _targetsState = state;
        _targetsPlayer = playerId;
        return _targets;
    }

    /// <summary>Маршруты героя. Поиск в ширину выполняется один раз на снимок, игрока и скорость.</summary>
    public static Dictionary<int, List<int>> HeroRoutes(GameState state, int playerId, int speed)
    {
        if (ReferenceEquals(_routesState, state) && _routesPlayer == playerId && _routesSpeed == speed) return _routes;
        _routes = Map.GetHeroDestinations(state, playerId, speed);
        _routesState = state;
        _routesPlayer = playerId;
        _routesSpeed = speed;
        return _routes;
    }

    public static bool CanArmyReachHero(GameState state, int playerId, int stationId) =>
        Map.CanArmyAttackHero(state, playerId, stationId);

    public static List<int>? PathToHansa(GameState state, int fromStationId) =>
        Map.GetPathToNearestHansa(state, fromStationId);
}