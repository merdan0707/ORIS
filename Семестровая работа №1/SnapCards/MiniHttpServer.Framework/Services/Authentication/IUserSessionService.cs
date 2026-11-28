namespace MiniHttpServer.Framework.Services.Authentication;

public interface IUserSessionService
{
    Task<string> CreateSessionAsync(int userId);

    Task<int?> GetUserIdBySessionTokenAsync(string? sessionToken);

    Task RemoveSessionByTokenAsync(string? sessionToken);
    
    Task<string?> GetUserRoleBySessionTokenAsync(string? sessionToken);
}