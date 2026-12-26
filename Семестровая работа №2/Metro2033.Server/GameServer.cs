using System.Collections.Concurrent;
using Metro2033.Server.Handlers;
using Metro2033.Server.Lobby;
using Metro2033.Server.Networking;
using Metro2033.Server.Persistence;

namespace Metro2033.Server;

/// <summary>
/// TCP-сервер партии. Никаких таймеров: состояние рассылается обработчиком
/// сразу после каждого изменения, каждому подключённому игроку.
/// </summary>
public sealed class GameServer : IAsyncDisposable
{
    private readonly TcpServer _tcpServer;
    private readonly ClientManager _clientManager;
    private readonly ClientHandler _clientHandler;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private readonly ConcurrentBag<Task> _clientTasks = new();
    private int _disposed;

    public GameServer(int port, string? savePath = null)
    {
        _clientManager = new ClientManager();
        var gameStateStore = new GameStateStore(savePath);
        string effectiveSavePath = string.IsNullOrWhiteSpace(savePath)
            ? Path.Combine(AppContext.BaseDirectory, "Saves", "active-game.json")
            : Path.GetFullPath(savePath);
        var sessionStore = new ServerSessionStore(effectiveSavePath);
        _clientHandler = new Handlers.ClientHandler(_clientManager, gameStateStore, sessionStore);
        _tcpServer = new TcpServer(port);
        _tcpServer.ClientConnected += OnClientConnected;
    }

    public static async Task<GameServer> CreateAsync(int port, string? savePath = null, CancellationToken cancellationToken = default)
    {
        var server = new GameServer(port, savePath);
        try
        {
            await server._clientHandler.InitializeAsync(cancellationToken);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        _tcpServer.Start();
        Console.WriteLine("Metro 2033 Server запущен.");
    }

    private void OnClientConnected(ClientConnection connection)
    {
        Console.WriteLine($"Новое подключение: {connection.RemoteEndPoint}");
        _clientTasks.Add(HandleClientSafelyAsync(connection));
    }

    private async Task HandleClientSafelyAsync(ClientConnection connection)
    {
        try
        {
            await _clientHandler.HandleAsync(connection, _cancellationTokenSource.Token);
        }
        catch (OperationCanceledException) when (_cancellationTokenSource.IsCancellationRequested) { }
        catch (Exception exception)
        {
            Console.WriteLine($"Ошибка обработки клиента: {exception.Message}");
            await connection.DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            await _clientHandler.PrepareForShutdownAsync();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Не удалось сохранить партию при остановке: {exception.Message}");
        }
        finally
        {
            _cancellationTokenSource.Cancel();
            await _tcpServer.DisposeAsync();
            try { await Task.WhenAll(_clientTasks.ToArray()); }
            catch (Exception exception) { Console.Error.WriteLine($"Завершение обработчиков: {exception.Message}"); }
            await _clientManager.DisposeAsync();
            _cancellationTokenSource.Dispose();
            Console.WriteLine("Metro 2033 Server остановлен.");
        }
    }
}