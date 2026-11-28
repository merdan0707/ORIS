using MiniHttpServer.Models;

namespace MiniHttpServer.Repositories.Authentication;

public interface IAuthRepository
{
    Task<UserAccount?> GetUserByEmailAsync(string email);
    
    Task<UserAccount?> GetUserByIdAsync(int id);
    
    Task<UserAccount?> GetUserByUsernameAsync(string username);

    Task CreateSessionAsync(UserSession userSession);

    Task<UserSession?> GetSessionByTokenAsync(string sessionToken);

    Task DeleteSessionByTokenAsync(string sessionToken);
    
    Task<string?> GetUserRoleBySessionTokenAsync(string sessionToken);
    
    Task CreateUserAsync(UserAccount user);
    
    Task DeleteExpiredSessionsAsync();
}