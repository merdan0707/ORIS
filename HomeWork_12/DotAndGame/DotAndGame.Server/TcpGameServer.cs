using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using DotAndGame.Shared;

namespace DotAndGame.Server;

public class TcpGameServer
{
    private const int Port = 8888;

    private readonly TcpListener _listener = new(IPAddress.Any, Port);

    private readonly GameState _gameState = new();

    private readonly object _sync = new();

    private readonly HashSet<ClientHandler> _clients = new();

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        _listener.Start();

        Console.WriteLine($"Сервер запущен. Порт: {Port}");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient tcpClient = await _listener.AcceptTcpClientAsync(cancellationToken);

                var handler = new ClientHandler(tcpClient, this);

                _ = HandleClientSafelyAsync(handler, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Сервер завершает работу.
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // Listener остановлен при завершении сервера.
        }
        finally
        {
            _listener.Stop();
        }
    }

    private async Task HandleClientSafelyAsync(
        ClientHandler handler,
        CancellationToken cancellationToken)
    {
        try
        {
            await handler.ProcessAsync(cancellationToken);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Ошибка клиента {handler.Id}: {e.Message}");
        }
    }

    public void RegisterClient(ClientHandler handler, string name)
    {
        lock (_sync)
        {
            Player player = _gameState.AddPlayer(name);

            handler.Player = player;
            _clients.Add(handler);

            GameMessage snapshot = _gameState.CreateSnapshot();

            // Новый игрок получает полное текущее состояние игры
            handler.QueueMessage(snapshot);

            // Остальные игроки получают обновлённый список участников
            var playersMessage = new GameMessage
            {
                Type = "Players",
                Players = snapshot.Players
            };

            foreach (ClientHandler client in _clients)
            {
                if (client != handler)
                    client.QueueMessage(playersMessage);
            }

            Console.WriteLine($"Игрок {player.Name} подключился.");
        }
    }

    public void HandlePlacePoint(ClientHandler handler, float x, float y)
    {
        lock (_sync)
        {
            if (handler.Player is null || !_clients.Contains(handler))
                return;

            GamePoint point = _gameState.AddPoint(handler.Player.Id, x, y);

            var message = new GameMessage
            {
                Type = "PointAdded",
                PlayerId = point.PlayerId,
                X = point.X,
                Y = point.Y,
                Color = point.Color
            };

            // Отправляем событие всем, включая автора точки
            foreach (ClientHandler client in _clients)
                client.QueueMessage(message);
        }
    }

    public void UnregisterClient(ClientHandler handler)
    {
        lock (_sync)
        {
            if (!_clients.Remove(handler))
                return;

            if (handler.Player is not null)
            {
                _gameState.RemovePlayer(handler.Player.Id);
                
                Console.WriteLine($"Игрок {handler.Player.Name} отключился.");
            }

            GameMessage snapshot = _gameState.CreateSnapshot();

            var message = new GameMessage
            {
                Type = "Players",
                Players = snapshot.Players
            };

            foreach (ClientHandler client in _clients) 
                client.QueueMessage(message);
        }
    }
}