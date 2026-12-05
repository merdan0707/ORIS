
using System.Net.Sockets;

namespace DotAndGame.Server;

class ClientObject
{
    private readonly TcpClient _tcpClient;
    private readonly ServerObject _server;

    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    // Не допускает одновременной записи в StreamWriter.
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private bool _isClosed;

    public string Id { get; } = Guid.NewGuid().ToString();

    public ClientObject(TcpClient tcpClient, ServerObject server)
    {
        _tcpClient = tcpClient;
        _server = server;

        NetworkStream stream = tcpClient.GetStream();

        _reader = new StreamReader(stream);
        _writer = new StreamWriter(stream)
        {
            AutoFlush = true
        };
    }

    public async Task SendMessageAsync(string message)
    {
        await _writeLock.WaitAsync();

        try
        {
            if (_isClosed)
                return;

            await _writer.WriteLineAsync(message);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task ProcessAsync()
    {
        string? userName = null;

        try
        {
            userName = await _reader.ReadLineAsync();

            if (string.IsNullOrEmpty(userName))
                return;

            string joined = $"{userName} вошёл в чат";

            Console.WriteLine(joined);

            await _server.BroadcastAsync(joined, Id);

            while (true)
            {
                string? text = await _reader.ReadLineAsync();

                if (text is null)
                    break;

                string message = $"{userName}: {text}";

                Console.WriteLine(message);

                await _server.BroadcastAsync(message, Id);
            }
        }
        catch (IOException)
        {
            // Обрыв соединения.
        }
        catch (ObjectDisposedException)
        {
            // Соединение было закрыто.
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(userName))
            {
                string left = $"{userName} покинул чат";

                Console.WriteLine(left);

                await _server.BroadcastAsync(left, Id);
            }

            _server.RemoveConnection(Id);
        }
    }

    public void Close()
    {
        _writeLock.Wait();

        try
        {
            if (_isClosed)
                return;

            _isClosed = true;

            _reader.Dispose();
            _writer.Dispose();
            _tcpClient.Dispose();
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
