using Metro2033.Game.Services;

namespace Metro2033.Client.Services;

/// <summary>Режим подсветки поля.</summary>
public enum BoardMode { None, Move, AttackArmy, AttackHero, Defend, Colonize, Teleport, EnemyStation }

public readonly record struct BoardPoint(double X, double Y);

/// <summary>
/// Схема строится из графа: кольцо Ганзы — окружность, Полис — ядро,
/// остальные станции — радиальные ветки наружу. Сектор ветки пропорционален
/// числу станций в ней, поэтому густые линии получают больше места.
/// Холст крупный, стартовый зум приближен: перегоны и подписи читаемы сразу.
/// </summary>
public sealed class BoardLayout
{
    public const double CanvasWidth = 2200;
    public const double CanvasHeight = 1800;
    public const double DefaultZoom = 1.85;

    private const double Pad = 130;
    private const double RingR = 500;
    private const double StepR = 190;
    private const double PolisR = 215;

    private readonly Dictionary<int, BoardPoint> _positions = new();
    private readonly Dictionary<int, double> _angles = new();
    private readonly List<int> _ringOrder = new();
    private readonly HashSet<long> _ringEdges = new();

    public IReadOnlyDictionary<int, BoardPoint> Positions => _positions;
    public IReadOnlyList<int> RingOrder => _ringOrder;
    public BoardPoint Center { get; private set; }
    public double RingRadius { get; private set; }

    public BoardLayout(LoadedGameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var byId = content.Stations.ToDictionary(s => s.StationId);
        var adjacency = new Dictionary<int, List<int>>();
        foreach (var c in content.Connections)
        {
            Link(c.FromStationId, c.ToStationId);
            Link(c.ToStationId, c.FromStationId);
        }
        void Link(int a, int b)
        {
            if (!adjacency.TryGetValue(a, out var list)) adjacency[a] = list = new List<int>();
            if (!list.Contains(b)) list.Add(b);
        }

        // ── Кольцо Ганзы ────────────────────────────────────────────────────
        var hansa = content.Stations.Where(s => s.Type == StationType.Hansa)
            .Select(s => s.StationId).OrderBy(id => id).ToList();
        var ringAdj = new Dictionary<int, List<int>>();
        foreach (var c in content.Connections)
        {
            if (c.Type != StationConnectionType.Tunnel) continue;
            if (byId[c.FromStationId].Type != StationType.Hansa || byId[c.ToStationId].Type != StationType.Hansa) continue;
            AddRing(c.FromStationId, c.ToStationId);
            AddRing(c.ToStationId, c.FromStationId);
            _ringEdges.Add(Key(c.FromStationId, c.ToStationId));
        }
        void AddRing(int a, int b)
        {
            if (!ringAdj.TryGetValue(a, out var list)) ringAdj[a] = list = new List<int>();
            if (!list.Contains(b)) list.Add(b);
        }
        if (hansa.Count > 0)
        {
            int current = hansa[0];
            while (true)
            {
                _ringOrder.Add(current);
                var next = ringAdj.GetValueOrDefault(current)?.Where(id => !_ringOrder.Contains(id)).ToList();
                if (next is null || next.Count == 0) break;
                current = next[0];
            }
            foreach (int id in hansa) if (!_ringOrder.Contains(id)) _ringOrder.Add(id);
        }

        // ── Дерево наружу от кольца ─────────────────────────────────────────
        var polis = content.Stations.Where(s => s.Type == StationType.Polis).Select(s => s.StationId).ToList();
        var inner = new HashSet<int>(hansa.Concat(polis));
        var distance = new Dictionary<int, int>();
        var children = new Dictionary<int, List<int>>();
        var queue = new Queue<int>();
        foreach (int id in hansa) { distance[id] = 0; queue.Enqueue(id); }
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            foreach (int next in adjacency.GetValueOrDefault(current) ?? new List<int>())
            {
                if (inner.Contains(next) || distance.ContainsKey(next)) continue;
                distance[next] = distance[current] + 1;
                if (!children.TryGetValue(current, out var kids)) children[current] = kids = new List<int>();
                kids.Add(next);
                queue.Enqueue(next);
            }
        }

        var leafCache = new Dictionary<int, int>();
        int Leaves(int node)
        {
            if (leafCache.TryGetValue(node, out int cached)) return cached;
            var kids = children.GetValueOrDefault(node);
            int value = kids is null || kids.Count == 0 ? 1 : kids.Sum(Leaves);
            leafCache[node] = value;
            return value;
        }
        List<int> Ordered(int node) => (children.GetValueOrDefault(node) ?? new List<int>())
            .OrderBy(id => byId[id].LineColor, StringComparer.Ordinal).ThenBy(id => id).ToList();

        // Сектор ветки: половина равномерного веса + половина по числу станций.
        int ringCount = Math.Max(1, _ringOrder.Count);
        var branchLeaves = _ringOrder.ToDictionary(id => id, id => Math.Max(1, Leaves(id)));
        double average = branchLeaves.Values.DefaultIfEmpty(1).Average();
        var weights = _ringOrder.ToDictionary(id => id, id => 0.5 + 0.5 * branchLeaves[id] / average);
        double weightSum = weights.Values.Sum();
        if (weightSum <= 0) weightSum = ringCount;

        var raw = new Dictionary<int, BoardPoint>();
        var origin = new BoardPoint(CanvasWidth / 2, CanvasHeight / 2);

        void Assign(int node, double lo, double hi, int depth)
        {
            double mid = (lo + hi) / 2;
            _angles[node] = mid;
            raw[node] = Polar(origin, mid, RingR + depth * StepR);
            var kids = Ordered(node);
            if (kids.Count == 0) return;
            int total = kids.Sum(Leaves);
            double cursor = lo;
            foreach (int kid in kids)
            {
                double width = (hi - lo) * Leaves(kid) / total;
                Assign(kid, cursor, cursor + width, depth + 1);
                cursor += width;
            }
        }

        double angleCursor = -Math.PI / 2;
        foreach (int ringId in _ringOrder)
        {
            double sector = 2 * Math.PI * weights[ringId] / weightSum;
            double lo = angleCursor, hi = angleCursor + sector;
            double centre = (lo + hi) / 2;
            _angles[ringId] = centre;
            raw[ringId] = Polar(origin, centre, RingR);

            var kids = Ordered(ringId);
            if (kids.Count > 0)
            {
                int total = kids.Sum(Leaves);
                double cursor = lo;
                foreach (int kid in kids)
                {
                    double width = sector * Leaves(kid) / total;
                    Assign(kid, cursor, cursor + width, 1);
                    cursor += width;
                }
            }
            angleCursor = hi;
        }

        // ── Полис: ядро внутри кольца ───────────────────────────────────────
        var polisOrder = polis.OrderBy(id =>
        {
            var neighbours = adjacency.GetValueOrDefault(id)?.Where(n => _angles.ContainsKey(n)).ToList();
            return neighbours is null || neighbours.Count == 0 ? 0 : neighbours.Average(n => Normalize(_angles[n]));
        }).ToList();
        for (int i = 0; i < polisOrder.Count; i++)
        {
            double angle = -Math.PI / 2 + i * 2 * Math.PI / Math.Max(1, polisOrder.Count);
            _angles[polisOrder[i]] = angle;
            raw[polisOrder[i]] = Polar(origin, angle, PolisR);
        }

        // ── Станции, доступные только через Полис ───────────────────────────
        for (int pass = 0; pass < 8; pass++)
        {
            var missing = content.Stations.Where(s => !raw.ContainsKey(s.StationId)).ToList();
            if (missing.Count == 0) break;
            foreach (var station in missing)
            {
                var anchor = (adjacency.GetValueOrDefault(station.StationId) ?? new List<int>())
                    .Where(raw.ContainsKey).OrderByDescending(id => Distance(raw[id], origin)).ToList();
                if (anchor.Count == 0) continue;
                double angle = _angles.GetValueOrDefault(anchor[0], 0) + 0.16;
                double radius = Distance(raw[anchor[0]], origin) + StepR;
                _angles[station.StationId] = angle;
                raw[station.StationId] = Polar(origin, angle, radius);
            }
        }
        foreach (var station in content.Stations.Where(s => !raw.ContainsKey(s.StationId)))
        {
            double angle = station.StationId * 0.7;
            _angles[station.StationId] = angle;
            raw[station.StationId] = Polar(origin, angle, RingR + 3 * StepR);
        }

        // ── Вписывание в холст ──────────────────────────────────────────────
        double minX = raw.Values.Min(p => p.X), maxX = raw.Values.Max(p => p.X);
        double minY = raw.Values.Min(p => p.Y), maxY = raw.Values.Max(p => p.Y);
        double scale = Math.Min(
            (CanvasWidth - 2 * Pad) / Math.Max(1, maxX - minX),
            (CanvasHeight - 2 * Pad) / Math.Max(1, maxY - minY));
        double offsetX = (CanvasWidth - (maxX - minX) * scale) / 2 - minX * scale;
        double offsetY = (CanvasHeight - (maxY - minY) * scale) / 2 - minY * scale;

        foreach ((int id, BoardPoint point) in raw)
            _positions[id] = new BoardPoint(point.X * scale + offsetX, point.Y * scale + offsetY);
        Center = new BoardPoint(origin.X * scale + offsetX, origin.Y * scale + offsetY);
        RingRadius = RingR * scale;
    }

    public BoardPoint Point(int stationId) => _positions.TryGetValue(stationId, out var p) ? p : Center;
    public bool IsRingEdge(int a, int b) => _ringEdges.Contains(Key(a, b));

    public string RingArcPath(int a, int b)
    {
        BoardPoint pa = Point(a), pb = Point(b);
        double angleA = Math.Atan2(pa.Y - Center.Y, pa.X - Center.X);
        double angleB = Math.Atan2(pb.Y - Center.Y, pb.X - Center.X);
        int sweep = Normalize(angleB - angleA) <= Math.PI ? 1 : 0;
        string r = F(RingRadius);
        return $"M {F(pa.X)} {F(pa.Y)} A {r} {r} 0 0 {sweep} {F(pb.X)} {F(pb.Y)}";
    }

    /// <summary>Подписи снаружи кольца направлены наружу, внутри ядра — вниз.</summary>
    public (double Dx, double Dy, string Anchor) LabelPlacement(int stationId)
    {
        BoardPoint p = Point(stationId);
        double dx = p.X - Center.X, dy = p.Y - Center.Y;
        double length = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
        if (length < RingRadius * 0.62) return (0, 34, "middle");
        double ux = dx / length, uy = dy / length;
        string anchor = ux > 0.35 ? "start" : ux < -0.35 ? "end" : "middle";
        return (ux * 27, uy * 27 + 5, anchor);
    }

    public static string F(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static BoardPoint Polar(BoardPoint o, double angle, double radius) =>
        new(o.X + Math.Cos(angle) * radius, o.Y + Math.Sin(angle) * radius);
    private static double Distance(BoardPoint a, BoardPoint b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    private static double Normalize(double angle)
    {
        double r = angle % (2 * Math.PI);
        return r < 0 ? r + 2 * Math.PI : r;
    }
    private static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
}