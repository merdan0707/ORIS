using MiniHttpServer.Framework.Services.Authentication;
using MiniHttpServer.Models;
using MiniHttpServer.Repositories.Authentication;

namespace MiniHttpServer.Services.Authentication;

public sealed class UserSessionService : IUserSessionService
{
    private readonly IAuthRepository _repository;

    private static readonly TimeSpan SessionLifetime =
        TimeSpan.FromMinutes(30);

    public UserSessionService(IAuthRepository repository)
    {
        _repository = repository;
    }

    public async Task<string> CreateSessionAsync(int userId)
    {
        string sessionToken = Guid.NewGuid().ToString("N");
        DateTime now = DateTime.UtcNow;

        var userSession = new UserSession
        {
            SessionToken = sessionToken,
            UserId = userId,
            CreatedAt = now,
            ExpiresAt = now.Add(SessionLifetime)
        };

        await _repository.CreateSessionAsync(userSession);

        return sessionToken;
    }

    public async Task<int?> GetUserIdBySessionTokenAsync(string? sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return null;

        var userSession =
            await _repository.GetSessionByTokenAsync(sessionToken);

        if (userSession == null)
            return null;

        if (userSession.ExpiresAt <= DateTime.UtcNow)
        {
            await _repository.DeleteSessionByTokenAsync(sessionToken);
            return null;
        }

        return userSession.UserId;
    }

    public async Task RemoveSessionByTokenAsync(string? sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return;

        await _repository.DeleteSessionByTokenAsync(sessionToken);
    }
    
    public async Task<string?> GetUserRoleBySessionTokenAsync(
        string? sessionToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return null;
    
        return await _repository.GetUserRoleBySessionTokenAsync(sessionToken);
    }
}