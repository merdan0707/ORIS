using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using DotAndGame.Shared;

namespace DotAndGame.Server;

public sealed class ClientHandler
{
    private readonly TcpClient _tcpClient;
    private readonly TcpGameServer _server;

    private readonly Channel<GameMessage> _outgoing =
        Channel.CreateUnbounded<GameMessage>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

    public Guid Id { get; } = Guid.NewGuid();
    
    public Player? Player { get; set; }

    public ClientHandler(TcpClient tcpClient, TcpGameServer server)
    {
        _tcpClient = tcpClient;
        _server = server;
    }

    public void QueueMessage(GameMessage message)
    {
        _outgoing.Writer.TryWrite(message);
    }

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        NetworkStream stream = _tcpClient.GetStream();

        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            leaveOpen: true);

        using var writer = new StreamWriter(
            stream,
            new UTF8Encoding(false),
            leaveOpen: true)
        {
            AutoFlush = true
        };

        Task sendTask = SendLoopAsync(writer, cancellationToken);

        try
        {
            string? firstLine = await reader.ReadLineAsync(cancellationToken);

            if (firstLine is null)
                return;

            GameMessage? joinMessage = JsonSerializer.Deserialize<GameMessage>(firstLine);

            if (joinMessage?.Type != "Join" || string.IsNullOrWhiteSpace(joinMessage.Name))
                return;

            try
            {
                _server.RegisterClient(this, joinMessage.Name);
            }
            catch (InvalidOperationException exception)
            {
                QueueMessage(new GameMessage
                {
                    Type = "Error",
                    Error = exception.Message
                });

                return;
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(cancellationToken);

                if (line is null)
                    break;

                GameMessage? message = JsonSerializer.Deserialize<GameMessage>(line);

                if (message is null)
                    continue;
                
                if (message is { Type: "PlacePoint", X: not null, Y: not null })
                {
                    float x = message.X.Value;
                    float y = message.Y.Value;

                    if (!float.IsFinite(x) ||
                        !float.IsFinite(y) ||
                        x < 0 || x > 1 ||
                        y < 0 || y > 1)
                    {
                        continue;
                    }

                    _server.HandlePlacePoint(this, x, y);
                }
            }
        }
        finally
        {
            _server.UnregisterClient(this);

            _outgoing.Writer.TryComplete();

            try
            {
                await sendTask;
            }
            catch (IOException)
            {
                // Клиент мог отключиться во время отправки.
            }
            catch (OperationCanceledException)
            {
                // Сервер завершает работу.
            }

            _tcpClient.Close();
        }
    }
    
    private async Task SendLoopAsync(
        StreamWriter writer,
        CancellationToken cancellationToken)
    {
        await foreach (GameMessage message in
                       _outgoing.Reader.ReadAllAsync(cancellationToken))
        {
            string json = JsonSerializer.Serialize(message);

            await writer.WriteLineAsync(
                json.AsMemory(),
                cancellationToken);
        }
    }
}