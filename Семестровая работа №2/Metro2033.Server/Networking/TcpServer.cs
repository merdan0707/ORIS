using System.Net;
using System.Net.Sockets;

namespace Metro2033.Server.Networking;

public sealed class TcpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cancellationTokenSource = new();

    private Task? _acceptTask;
    private int _started;
    private int _disposed;

    public event Action<ClientConnection>? ClientConnected;

    public TcpServer(int port)
    {
        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        _listener = new TcpListener(IPAddress.Any, port);
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);

        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("Сервер уже запущен.");

        _listener.Start();

        _acceptTask = AcceptClientsAsync(
            _cancellationTokenSource.Token);
    }

    private async Task AcceptClientsAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient tcpClient =
                    await _listener.AcceptTcpClientAsync(cancellationToken);

                var connection = new ClientConnection(tcpClient);

                try
                {
                    if (ClientConnected is null)
                    {
                        await connection.DisposeAsync();
                        continue;
                    }

                    ClientConnected.Invoke(connection);
                }
                catch
                {
                    await connection.DisposeAsync();
                }
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Сервер штатно останавливается
        }
        catch (SocketException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Сокет закрыт при остановке сервера
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        _cancellationTokenSource.Cancel();
        _listener.Stop();

        if (_acceptTask is not null)
        {
            try
            {
                await _acceptTask;
            }
            catch (OperationCanceledException)
            {
                // Штатная остановка
            }
        }

        _cancellationTokenSource.Dispose();
    }
}