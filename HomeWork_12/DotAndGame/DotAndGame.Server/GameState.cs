using System.Diagnostics;
using DotAndGame.Shared;

namespace DotAndGame.Server;

public class GameState
{
    private readonly object _lock = new();

    private readonly List<Player> _players = new();
    private readonly List<GamePoint> _points = new();

    private static readonly string[] PlayerColors =
    [
        "#E74C3C",
        "#3498DB",
        "#2ECC71",
        "#9B59B6",
        "#F39C12",
        "#1ABC9C"
    ];

    public Player AddPlayer(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Имя игрока не может быть пустым.", nameof(name));
        }

        lock (_lock)
        {
            string? color = PlayerColors
                .FirstOrDefault(candidate => _players.All(player => player.Color != candidate));

            if (color is null)
            {
                throw new InvalidOperationException("Все доступные цвета уже заняты.");
            }

            var player = new Player
            {
                Id = Guid.NewGuid().ToString(),
                Name = name,
                Color = color
            };
            
            _players.Add(player);

            return CopyPlayer(player);
        }
    }

    public bool RemovePlayer(string playerId)
    {
        lock (_lock)
        {
            Player? player = _players.FirstOrDefault(p => p.Id == playerId);

            if (player is null)
                return false;

            _players.Remove(player);
            
            if(_players.Count == 0)
                _points.Clear();

            return true;
        }
    }

    public GamePoint AddPoint(string playerId, float x, float y)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y) ||
            x < 0 || x > 1 || y < 0 || y > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                "Координаты должны находиться в диапазоне от 0 до 1.");
        }

        lock (_lock)
        {
            Player? player = _players.FirstOrDefault(p => p.Id == playerId);
            
            if (player is null)
                throw new InvalidOperationException("Игрок не найден или уже отключился.");

            var point = new GamePoint
            {
                X = x,
                Y = y,
                PlayerId = player.Id,
                Color = player.Color
            };
            
            _points.Add(point);
            
            return CopyPoint(point);
        }
    }

    public GameMessage CreateSnapshot()
    {
        lock (_lock)
        {
            return new GameMessage
            {
                Type = "GameState",
                Players = _players.Select(CopyPlayer).ToList(),
                Points = _points.Select(CopyPoint).ToList()
            };
        }
    }

    private static Player CopyPlayer(Player player)
    {
        return new Player
        {
            Id = player.Id,
            Name = player.Name,
            Color = player.Color
        };
    }

    private static GamePoint CopyPoint(GamePoint point)
    {
        return new GamePoint
        {
            X = point.X,
            Y = point.Y,
            PlayerId = point.PlayerId,
            Color = point.Color
        };
    }
}