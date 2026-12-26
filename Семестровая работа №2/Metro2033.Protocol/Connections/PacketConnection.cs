using Metro2033.Protocol.Packets;
using Metro2033.Protocol.Serialization;
using Metro2033.Protocol.Transport;

namespace Metro2033.Protocol.Connections;

/// <summary>Дуплексное соединение: отдельный семафор на отправку и на приём.</summary>
public sealed class PacketConnection : IAsyncDisposable
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _receiveLock = new(1, 1);
    private readonly CancellationTokenSource _disposeTokenSource = new();
    private int _disposed;

    public PacketConnection(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanWrite)
            throw new ArgumentException("Поток должен поддерживать чтение и запись.", nameof(stream));
        _stream = stream;
        _leaveOpen = leaveOpen;
    }

    public async Task SendMessageAsync(object message, CancellationToken cancellationToken = default)
    {
        XPacket packet = PacketBuilder.Create(message);
        await SendAsync(packet, cancellationToken);
    }

    public async Task<object> ReceiveMessageAsync(CancellationToken cancellationToken = default)
    {
        XPacket packet = await ReceiveAsync(cancellationToken);
        return PacketParser.Parse(packet);
    }

    public async Task<T> ReceiveMessageAsync<T>(CancellationToken cancellationToken = default) where T : class
    {
        object message = await ReceiveMessageAsync(cancellationToken);
        if (message is T typedMessage)
            return typedMessage;
        throw new InvalidDataException($"Ожидалось сообщение типа {typeof(T).Name}, но получено {message.GetType().Name}.");
    }

    public async Task SendAsync(XPacket packet, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(packet);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeTokenSource.Token);
        await _sendLock.WaitAsync(linkedCts.Token);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            await PacketTransport.SendAsync(_stream, packet, linkedCts.Token);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<XPacket> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeTokenSource.Token);
        await _receiveLock.WaitAsync(linkedCts.Token);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return await PacketTransport.ReceiveAsync(_stream, linkedCts.Token);
        }
        finally
        {
            _receiveLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _disposeTokenSource.Cancel();
        if (!_leaveOpen)
            await _stream.DisposeAsync();
    }
}