using System.Net.Sockets;

namespace DotAndGame.Client;

static class Program
{
    private static async Task Main(string[] args)
    {
        string host = "127.0.0.1";
        int port = 8888;

        using TcpClient client = new TcpClient();

        try
        {
            await client.ConnectAsync(host, port);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Не удалось подключиться: {ex.Message}");
            return;
        }

        NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream);
        using var writer = new StreamWriter(stream) { AutoFlush = true };

        Console.Write("Введите имя: ");
        string? userName = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(userName)) return;

        await writer.WriteLineAsync(userName);
        
        // Получение сообщений в фоне.
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    string? message = await reader.ReadLineAsync();
                    if (message is null) break;
                    Console.WriteLine(message);
                }
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
                
            }

            Console.WriteLine("Соединение с сервером закрыто. Нажмите Enter для выхода.");
        });

        Console.WriteLine("Вводите сообщения (пустая строка — выход):");

        while (true)
        {
            string? text = Console.ReadLine();
            if (string.IsNullOrEmpty(text)) break;

            try
            {
                await writer.WriteLineAsync(text);
            }
            catch (IOException)
            {
                break;
            }
        }
    }
}