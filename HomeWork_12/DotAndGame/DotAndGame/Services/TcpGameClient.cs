using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DotAndGame.Shared;

namespace DotAndGame.Services;

public sealed class TcpGameClient : IAsyncDisposable
{
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;

    public event Action<GameMessage>? MessageReceived;
    public event Action? Disconnected;

    public async Task ConnectAsync(
        string name,
        string host = "127.0.0.1",
        int port = 8888)
    {
        _client = new TcpClient();

        await _client.ConnectAsync(host, port);

        NetworkStream stream = _client.GetStream();

        _reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);

        _writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true)
        {
            AutoFlush = true
        };

        await SendMessageAsync(new GameMessage
        {
            Type = "Join",
            Name = name
        });

        _receiveCts = new CancellationTokenSource();
        _receiveTask = ReceiveLoopAsync(_receiveCts.Token);
    }

    public Task PlacePointAsync(float x, float y)
    {
        return SendMessageAsync(new GameMessage
        {
            Type = "PlacePoint",
            X = x,
            Y = y
        });
    }

    private async Task SendMessageAsync(GameMessage message)
    {
        if (_writer is null)
            throw new InvalidOperationException("Клиент не подключён.");

        string json = JsonSerializer.Serialize(message);

        await _sendLock.WaitAsync();

        try
        {
            await _writer.WriteLineAsync(json);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await _reader!.ReadLineAsync(cancellationToken);
                
                if (line is null)
                    break;

                GameMessage? message = JsonSerializer.Deserialize<GameMessage>(line);
                
                if (message is not null)
                    MessageReceived?.Invoke(message);
            }
        }
        catch (OperationCanceledException)
        {
            // Клиент завершает работу
        }
        catch (IOException)
        {
            // Соединение было прервано
        }
        catch (SocketException)
        {
            // Ошибка TCP-соединения
        }
        finally
        {
            Disconnected?.Invoke();
        }
    }
    
    
    public async ValueTask DisposeAsync()
    {
        if (_receiveCts is not null)
            await _receiveCts.CancelAsync();
        
        _client?.Close();

        if (_receiveTask is not null)
        {
            try
            {
                await _receiveTask;
            }
            catch (OperationCanceledException)
            {
                // Завершение при отключении
            }
        }

        _reader?.Dispose();
        _writer?.Dispose();
        _receiveCts?.Dispose();
        _sendLock.Dispose();
    }
}