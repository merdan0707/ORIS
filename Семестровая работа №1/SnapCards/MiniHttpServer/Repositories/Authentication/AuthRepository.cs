using System.Collections.ObjectModel;
using MiniHttpServer.Models;
using MiniHttpServer.ORM;

namespace MiniHttpServer.Repositories.Authentication;

public class AuthRepository : IAuthRepository
{
    private readonly IOrmContext _orm;

    public AuthRepository(IOrmContext orm)
    {
        _orm = orm;
    }

    public async Task<UserAccount?> GetUserByEmailAsync(string email)
    {
        const string sql = """
                           SELECT id, username, email, password_hash, role, created_at
                           FROM users
                           WHERE LOWER(email) = LOWER(@Email)
                           LIMIT 1
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["Email"] = email
        };

        var users = await _orm.QueryAsync<UserAccount>(sql, parameters);

        return users.FirstOrDefault();
    }

    public async Task<UserAccount?> GetUserByIdAsync(int id)
    {
        const string sql = """
                           SELECT id, username, email, password_hash, role, created_at
                           FROM users
                           WHERE id = @Id
                           LIMIT 1
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["Id"] = id
        };

        var users = await _orm.QueryAsync<UserAccount>(sql, parameters);

        return users.FirstOrDefault();
    }
    
    public async Task<UserAccount?> GetUserByUsernameAsync(string username)
    {
        const string sql = """
                           SELECT id, username, email, password_hash, role, created_at
                           FROM users
                           WHERE username = @Username
                           LIMIT 1
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["Username"] = username
        };

        var users = await _orm.QueryAsync<UserAccount>(sql, parameters);

        return users.FirstOrDefault();
    }

    public async Task CreateSessionAsync(UserSession userSession)
    {
        const string sql = """
                           INSERT INTO sessions (token, user_id, created_at, expires_at)
                           VALUES (@SessionToken, @UserId, @CreatedAt, @ExpiresAt)
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["SessionToken"] = userSession.SessionToken,
            ["UserId"] = userSession.UserId,
            ["CreatedAt"] = userSession.CreatedAt,
            ["ExpiresAt"] = userSession.ExpiresAt
        };

        await _orm.ExecuteAsync(sql, parameters);
    }

    public async Task<UserSession?> GetSessionByTokenAsync(
        string sessionToken)
    {
        const string sql = """
                           SELECT
                               token AS session_token,
                               user_id,
                               created_at,
                               expires_at
                           FROM sessions
                           WHERE token = @SessionToken
                           LIMIT 1
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["SessionToken"] = sessionToken
        };

        var sessions = await _orm.QueryAsync<UserSession>(sql, parameters);

        return sessions.FirstOrDefault();
    }

    public async Task DeleteSessionByTokenAsync(string sessionToken)
    {
        const string sql = """
                           DELETE FROM sessions
                           WHERE token = @SessionToken
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["SessionToken"] = sessionToken
        };

        await _orm.ExecuteAsync(sql, parameters);
    }

    public async Task<string?> GetUserRoleBySessionTokenAsync(
        string sessionToken)
    {
        const string sql = """
                           SELECT users.role AS role
                           FROM sessions
                           INNER JOIN users ON sessions.user_id = users.id
                           WHERE sessions.token = @SessionToken
                             AND sessions.expires_at > NOW()
                           LIMIT 1
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["SessionToken"] = sessionToken
        };

        var result = await _orm.QueryAsync<UserRoleResult>(sql, parameters);

        return result.FirstOrDefault()?.Role;
    }

    private class UserRoleResult
    {
        public string Role { get; set; } = "";
    }


    public async Task CreateUserAsync(UserAccount user)
    {
        const string sql = """
                           INSERT INTO users (username, email, password_hash)
                           VALUES (@Username, @Email, @PasswordHash)
                           """;

        var parameters = new Dictionary<string, object?>
        {
            ["Username"] = user.Username,
            ["Email"] = user.Email,
            ["PasswordHash"] = user.PasswordHash
        };

        await _orm.ExecuteAsync(sql, parameters);
    }

    public async Task DeleteExpiredSessionsAsync()
    {
        const string sql = """
                           DELETE FROM sessions
                           WHERE expires_at <= NOW()
                           """;

        await _orm.ExecuteAsync(sql);
    }
}