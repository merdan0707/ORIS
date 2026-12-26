using Metro2033.Game.Enums;
using Metro2033.Game.Models;

namespace Metro2033.Game.Services;

/// <summary>
/// Геометрия поля: соседство, досягаемость армии, маршруты героя.
/// Все проверки учитывают выключенные территории.
/// Индекс поля строится один раз на вызов — это держит подсветку целей в UI быстрой.
/// </summary>
public sealed class MapService
{
    public bool AreStationsAdjacent(GameState state, int firstStationId, int secondStationId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (firstStationId == secondStationId) return false;
        if (!IsInPlay(state, firstStationId) || !IsInPlay(state, secondStationId)) return false;
        return state.Connections.Any(c =>
            (c.FromStationId == firstStationId && c.ToStationId == secondStationId) ||
            (c.FromStationId == secondStationId && c.ToStationId == firstStationId));
    }

    public List<int> GetAdjacentStationIds(GameState state, int stationId)
    {
        ArgumentNullException.ThrowIfNull(state);
        BoardIndex index = BoardIndex.Build(state);
        return index.Adjacency.TryGetValue(stationId, out List<int>? list) ? list.ToList() : new List<int>();
    }

    /// <summary>Армейская атака станции: цель обычная/домашняя/Полис, не своя, в игре.</summary>
    public bool CanArmyAttackStation(GameState state, int playerId, int targetStationId)
    {
        ArgumentNullException.ThrowIfNull(state);
        BoardIndex index = BoardIndex.Build(state);
        return CanArmyAttackStation(index, state, playerId, targetStationId);
    }

    /// <summary>
    /// Армейская атака героя: своя станция допустима (правила: «фишка стоит на вашей станции»),
    /// Ганза — нет, заброшенная — да. Проход через нейтральные Полис/Ганзу разрешён.
    /// </summary>
    public bool CanArmyAttackHero(GameState state, int playerId, int targetStationId)
    {
        ArgumentNullException.ThrowIfNull(state);
        BoardIndex index = BoardIndex.Build(state);
        if (!index.Stations.TryGetValue(targetStationId, out Station? target) || target.Type == StationType.Hansa)
            return false;
        HashSet<int> owned = OwnedStations(index, playerId);
        return CanReach(index, owned, targetStationId, targetIsHero: true);
    }

    /// <summary>Список допустимых целей армии — для панели действий клиента и ботов.</summary>
    public IReadOnlyList<int> GetArmyStationTargets(GameState state, int playerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        BoardIndex index = BoardIndex.Build(state);
        var result = new List<int>();
        foreach (int stationId in index.Stations.Keys.OrderBy(id => id))
            if (CanArmyAttackStation(index, state, playerId, stationId))
                result.Add(stationId);
        return result;
    }

    /// <summary>
    /// Станции, куда герой доходит за оставшуюся скорость, и кратчайший маршрут.
    /// У Анны переходы бесплатны. Текущая станция в результат не входит.
    /// </summary>
    public Dictionary<int, List<int>> GetHeroDestinations(GameState state, int playerId, int speed)
    {
        ArgumentNullException.ThrowIfNull(state);
        var result = new Dictionary<int, List<int>>();
        PlayerGameState? player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || speed < 0) return result;

        BoardIndex index = BoardIndex.Build(state);
        int start = player.Hero.CurrentStationId;
        if (!index.Stations.ContainsKey(start)) return result;

        var best = new Dictionary<int, int> { [start] = 0 };
        var paths = new Dictionary<int, List<int>> { [start] = new List<int>() };
        var queue = new Queue<int>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            int currentCost = best[current];
            if (!index.Adjacency.TryGetValue(current, out List<int>? neighbours)) continue;

            foreach (int next in neighbours)
            {
                StationConnectionType type = index.Edges[EdgeKey(current, next)];
                int step = player.Hero.HeroId == "anna" && type == StationConnectionType.Transition ? 0 : 1;
                int cost = currentCost + step;
                if (cost > speed) continue;
                if (best.TryGetValue(next, out int known) && known <= cost) continue;
                best[next] = cost;
                paths[next] = new List<int>(paths[current]) { next };
                queue.Enqueue(next);
            }
        }

        foreach ((int stationId, List<int> path) in paths)
            if (stationId != start)
                result[stationId] = path;
        return result;
    }

    /// <summary>Кратчайший путь героя до ближайшей станции Ганзы (без учёта скорости).</summary>
    public List<int>? GetPathToNearestHansa(GameState state, int fromStationId)
    {
        ArgumentNullException.ThrowIfNull(state);
        BoardIndex index = BoardIndex.Build(state);
        if (!index.Stations.ContainsKey(fromStationId)) return null;

        var previous = new Dictionary<int, int> { [fromStationId] = fromStationId };
        var queue = new Queue<int>();
        queue.Enqueue(fromStationId);
        int? found = null;

        while (queue.Count > 0 && found is null)
        {
            int current = queue.Dequeue();
            if (!index.Adjacency.TryGetValue(current, out List<int>? neighbours)) continue;
            foreach (int next in neighbours)
            {
                if (previous.ContainsKey(next)) continue;
                previous[next] = current;
                if (index.Stations[next].Type == StationType.Hansa) { found = next; break; }
                queue.Enqueue(next);
            }
        }

        if (found is not int goal) return null;
        var path = new List<int>();
        int cursor = goal;
        while (cursor != fromStationId)
        {
            path.Add(cursor);
            cursor = previous[cursor];
        }
        path.Reverse();
        return path;
    }

    // ───────────────────────── внутреннее ─────────────────────────

    private bool CanArmyAttackStation(BoardIndex index, GameState state, int playerId, int targetStationId)
    {
        PlayerGameState? player = state.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player is null || !index.Stations.TryGetValue(targetStationId, out Station? target)) return false;
        if (target.OwnerPlayerId == playerId || target.Type is StationType.Hansa or StationType.Abandoned) return false;

        // Свойство задания снимает только требование соседства.
        if (player.ArmyCanAttackAnyStationThisRound) return true;
        return CanReach(index, OwnedStations(index, playerId), targetStationId, targetIsHero: false);
    }

    private static HashSet<int> OwnedStations(BoardIndex index, int playerId) =>
        index.Stations.Values.Where(s => s.OwnerPlayerId == playerId).Select(s => s.StationId).ToHashSet();

    /// <summary>
    /// Обход от всех своих станций. Промежуточные узлы — только нейтральные Полис и Ганза.
    /// Лимит считается по кольцевым перегонам Ганзы.
    /// </summary>
    private static bool CanReach(BoardIndex index, HashSet<int> owned, int targetStationId, bool targetIsHero)
    {
        if (owned.Count == 0) return false;
        if (targetIsHero && owned.Contains(targetStationId)) return true;

        var queue = new Queue<(int StationId, int RingTunnels)>();
        var visited = new HashSet<(int, int)>();
        foreach (int stationId in owned)
        {
            queue.Enqueue((stationId, 0));
            visited.Add((stationId, 0));
        }

        while (queue.Count > 0)
        {
            (int currentId, int ringUsed) = queue.Dequeue();
            if (!index.Adjacency.TryGetValue(currentId, out List<int>? neighbours)) continue;

            foreach (int nextId in neighbours)
            {
                Station next = index.Stations[nextId];
                int ring = ringUsed + (IsRingTunnel(index, currentId, nextId) ? 1 : 0);
                if (ring > RuleOptions.MaxHansaRingTunnelsPerArmyRoute) continue;

                if (nextId == targetStationId) return true;
                if (owned.Contains(nextId)) continue;              // свои — только источники
                if (next.OwnerPlayerId.HasValue) continue;         // чужие не проходим
                if (next.Type is not StationType.Polis and not StationType.Hansa) continue;

                if (visited.Add((nextId, ring))) queue.Enqueue((nextId, ring));
            }
        }
        return false;
    }

    private static bool IsRingTunnel(BoardIndex index, int first, int second) =>
        index.Stations[first].Type == StationType.Hansa &&
        index.Stations[second].Type == StationType.Hansa &&
        index.Edges[EdgeKey(first, second)] == StationConnectionType.Tunnel;

    private static long EdgeKey(int first, int second) =>
        first < second ? ((long)first << 32) | (uint)second : ((long)second << 32) | (uint)first;

    private static bool IsInPlay(GameState state, int stationId) =>
        state.Stations.Any(s => s.StationId == stationId && s.IsInPlay);

    /// <summary>Индекс поля: только станции в игре, списки соседства и типы рёбер.</summary>
    private sealed class BoardIndex
    {
        public Dictionary<int, Station> Stations { get; } = new();
        public Dictionary<int, List<int>> Adjacency { get; } = new();
        public Dictionary<long, StationConnectionType> Edges { get; } = new();

        public static BoardIndex Build(GameState state)
        {
            var index = new BoardIndex();
            foreach (Station station in state.Stations)
                if (station.IsInPlay)
                    index.Stations[station.StationId] = station;

            foreach (var connection in state.Connections)
            {
                if (!index.Stations.ContainsKey(connection.FromStationId) ||
                    !index.Stations.ContainsKey(connection.ToStationId))
                    continue;

                Add(index.Adjacency, connection.FromStationId, connection.ToStationId);
                Add(index.Adjacency, connection.ToStationId, connection.FromStationId);
                index.Edges[EdgeKey(connection.FromStationId, connection.ToStationId)] = connection.Type;
            }
            return index;
        }

        private static void Add(Dictionary<int, List<int>> map, int key, int value)
        {
            if (!map.TryGetValue(key, out List<int>? list))
            {
                list = new List<int>();
                map[key] = list;
            }
            if (!list.Contains(value)) list.Add(value);
        }
    }
}