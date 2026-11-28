namespace MiniHttpServer.Framework.Services.Authentication;

public interface IRegistrationService
{
    Task<RegistrationResult> RegisterAsync(
        string username,
        string email,
        string password);
}