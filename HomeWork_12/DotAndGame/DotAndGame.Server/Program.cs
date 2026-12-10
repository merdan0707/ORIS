
namespace DotAndGame.Server;

class Program
{
    static async Task Main(string[] args)
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellationTokenSource.Cancel();
        };

        var server = new TcpGameServer();

        await server.RunAsync(cancellationTokenSource.Token);
        
        Console.WriteLine("Сервер остановлен.");
    }
}
