using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Metro2033.Protocol.Connections;

namespace Metro2033.Server.Networking;

/// <summary>
/// Соединение с игроком. Исходящие сообщения складываются в персональную очередь
/// и пишутся отдельным воркером: рассылка никого не ждёт и не может упасть.
/// </summary>
public sealed class ClientConnection : IAsyncDisposable
{
    private const int OutboxCapacity = 512;

    private readonly TcpClient _tcpClient;
    private readonly PacketConnection _packetConnection;
    private readonly Channel<object> _outbox;
    private readonly Task _writerTask;
    private int _disposed;
    private int _faulted;

    public EndPoint? RemoteEndPoint => _tcpClient.Client.RemoteEndPoint;
    public bool IsAlive => Volatile.Read(ref _disposed) == 0 && Volatile.Read(ref _faulted) == 0;

    public ClientConnection(TcpClient tcpClient)
    {
        _tcpClient = tcpClient ?? throw new ArgumentNullException(nameof(tcpClient));
        _tcpClient.NoDelay = true;
        _packetConnection = new PacketConnection(_tcpClient.GetStream());
        _outbox = Channel.CreateBounded<object>(new BoundedChannelOptions(OutboxCapacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        _writerTask = WriteLoopAsync();
    }

    /// <summary>
    /// Постановка сообщения в очередь. Не блокирует, не бросает, не ждёт сети.
    /// Вызывается сразу после изменения состояния в том числе под замком.
    /// </summary>
    public void Post(object message)
    {
        if (!IsAlive) return;
        if (_outbox.Writer.TryWrite(message)) return;
        // Клиент не успевает читать: очередь переполнена, соединение считаем мёртвым.
        Console.Error.WriteLine("Исходящая очередь переполнена, соединение помечено как оборванное.");
        Interlocked.Exchange(ref _faulted, 1);
    }

    /// <summary>Прямая отправка только для рукопожатия, до регистрации игрока.</summary>
    public Task SendMessageAsync(object message, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _packetConnection.SendMessageAsync(message, cancellationToken);
    }

    public Task<object> ReceiveMessageAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _packetConnection.ReceiveMessageAsync(cancellationToken);
    }

    public Task<T> ReceiveMessageAsync<T>(CancellationToken cancellationToken = default) where T : class
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _packetConnection.ReceiveMessageAsync<T>(cancellationToken);
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (object message in _outbox.Reader.ReadAllAsync())
            {
                if (Volatile.Read(ref _disposed) != 0) break;
                try
                {
                    await _packetConnection.SendMessageAsync(message);
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine($"Канал записи оборван ({exception.GetType().Name}): {exception.Message}");
                    Interlocked.Exchange(ref _faulted, 1);
                    break;
                }
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Цикл записи завершён: {exception.Message}");
            Interlocked.Exchange(ref _faulted, 1);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _outbox.Writer.TryComplete();
        await _packetConnection.DisposeAsync();
        _tcpClient.Dispose();
        try { await _writerTask.WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (Exception) { /* воркер уже завершился или сокет закрыт */ }
    }
}