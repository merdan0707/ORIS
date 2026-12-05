using System.Net;
using System.Net.Sockets;

namespace DotAndGame.Server;

public class ServerObject
{
    private readonly TcpListener _listener = new TcpListener(IPAddress.Any, 8888);
    private readonly List<ClientObject> _clients = new();
    private readonly object _lock = new();

    public async Task ListenAsync()
    {
        try
        {
            _listener.Start();
            Console.WriteLine("Сервер запущен. Порт 8888. Ожидание подключений...");

            while (true)
            {
                TcpClient tcpClient = await _listener.AcceptTcpClientAsync();

                var client = new ClientObject(tcpClient, this);
                lock (_lock) _clients.Add(client);
                
                await client.ProcessAsync();
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception.Message);
        }
        finally
        {
            Disconnect();
        }
    }

    /// <summary>
    /// Рассылает сообщение всем клиентам, кроме отправителя.
    /// </summary>
    public async Task BroadcastAsync(string message, string senderId)
    {
        ClientObject[] snapshot;

        lock (_lock)
        {
            snapshot = _clients.ToArray();
        }

        foreach (var client in snapshot)
        {
            if (client.Id == senderId)
                continue;

            try
            {
                await client.SendMessageAsync(message);
            }
            catch (IOException)
            {
                // Клиент отключился во время отправки.
            }
            catch (ObjectDisposedException)
            {
                // Соединение уже закрыто.
            }
        }
    }


    public void RemoveConnection(string id)
    {
        lock (_lock)
        {
            ClientObject? client = _clients.FirstOrDefault(c => c.Id == id);
            if (client is not null)
            {
                _clients.Remove(client);
                client.Close();
            }
        }
    }

    private void Disconnect()
    {
        ClientObject[] snapshot;
        lock (_lock) snapshot = _clients.ToArray();
        
        foreach (var client in snapshot) client.Close();
        _listener.Stop();
    }
}