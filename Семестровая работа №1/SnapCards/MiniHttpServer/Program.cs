using MiniHttpServer.Framework;
using MiniHttpServer.Framework.Configuration;
using MiniHttpServer.ORM;
using MiniHttpServer.Repositories.Authentication;
using MiniHttpServer.Services.Authentication;

namespace MiniHttpServer;

class Program
{
    static async Task Main(string[] args)
    {
        IOrmContext orm = new OrmContext(
            ConfigurationManager.Instance.Settings.ConnectionString);

        IAuthRepository authRepository = new AuthRepository(orm);
        await authRepository.DeleteExpiredSessionsAsync();

        var sessionService = new UserSessionService(authRepository);
        var registrationService = new RegistrationService(authRepository);

        await using var server = new HttpServer(sessionService, registrationService);

        await server.StartAsync();

        Console.WriteLine("[APP] Server is running. Type 'stop' to shut down.");

        while (true)
        {
            var command = Console.ReadLine();

            if (command?.ToLower() == "stop")
                break;
        }

        Console.WriteLine("[APP] Shutting down...");
    }
}