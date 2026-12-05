using System.Net.Sockets;

namespace DotAndGame.Services;

public class TcpChatClient : IDisposable
{
    private TcpClient? _client;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    /// <summary>
    /// Возникает при получении сообщения от сервера.
    /// </summary>
    public event Action<string>? MessageReceived;

    /// <summary>
    /// Сервер закрыл соединение или связь оборвалась.
    /// </summary>
    public event Action<string>? Disconnected;

    public bool IsConnected => _client is not null;

    /// <summary>
    /// Подключается к серверу и передаёт имя пользователя.
    /// </summary>
    /// <param name="host">Адрес сервера.</param>
    /// <param name="port">TCP-порт сервера.</param>
    /// <param name="userName">Имя пользователя.</param>
    public async Task ConnectAsync(string host, int port, string userName)
    {
        if (_client is not null)
            throw new InvalidOperationException("Клиент уже подключён.");

        var client = new TcpClient();

        try
        {
            await client.ConnectAsync(host, port);

            NetworkStream stream = client.GetStream();
            var reader = new StreamReader(stream);
            var writer = new StreamWriter(stream) { AutoFlush = true };

            await writer.WriteLineAsync(userName);

            _client = client;
            _writer = writer;
            _cts = new CancellationTokenSource();

            _ = ReceiveMessagesAsync(reader, _cts.Token);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Отправляет текстовое сообщение серверу.
    /// </summary>
    public async Task SendMessageAsync(string message)
    {
        if (_writer is null)
            throw new InvalidOperationException("Нет подключения к серверу.");


        await _sendLock.WaitAsync();

        try
        {
            if (_writer is null)
                throw new InvalidOperationException("Нет подключения к серверу.");

            await _writer.WriteLineAsync(message);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>
    /// Непрерывно получает сообщения от сервера.
    /// </summary>
    private async Task ReceiveMessagesAsync(StreamReader reader, CancellationToken token)
    {
        string reason = "Сервер закрыл соединение.";

        try
        {
            while (true)
            {
                string? message = await reader.ReadLineAsync(token);
                if (message is null) break;

                MessageReceived?.Invoke(message);
            }
        }
        catch (OperationCanceledException)
        {
            return; // закрыто пользователем
        }
        catch (ObjectDisposedException)
        {
            return;
        }
        catch (IOException)
        {
            reason = "Соединение с сервером прервано.";
        }

        Dispose();
        Disconnected?.Invoke(reason);
    }

    /// <summary>
    /// Закрывает TCP-соединение.
    /// </summary>
    public void Dispose()
    {
        _cts?.Cancel();
        _writer?.Dispose();
        _client?.Dispose();
        _cts?.Dispose();

        _cts = null;
        _writer = null;
        _client = null;
    }
}