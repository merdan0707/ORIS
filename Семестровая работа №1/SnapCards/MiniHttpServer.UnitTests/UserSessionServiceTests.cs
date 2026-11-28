using System.Collections.Concurrent;
using MiniHttpServer.Models;
using MiniHttpServer.Repositories.Authentication;
using MiniHttpServer.Services.Authentication;

namespace MiniHttpServer.UnitTests;

[TestClass]
public class UserSessionServiceTests
{
    private UserSessionService _service = null!;

    private class FakeAuthRepository : IAuthRepository
    {
        private readonly ConcurrentDictionary<string, UserSession> _sessions = new();
        private readonly ConcurrentDictionary<string, string> _roles = new();

        public Task<UserAccount?> GetUserByEmailAsync(string email)
            => Task.FromResult<UserAccount?>(null);

        public Task<UserAccount?> GetUserByIdAsync(int id)
            => Task.FromResult<UserAccount?>(null);

        public Task CreateSessionAsync(UserSession session)
        {
            _sessions[session.SessionToken] = session;
            return Task.CompletedTask;
        }

        public Task<UserSession?> GetSessionByTokenAsync(string sessionToken)
        {
            _sessions.TryGetValue(sessionToken, out var userSession);
            return Task.FromResult(userSession);
        }

        public Task DeleteSessionByTokenAsync(string sessionToken)
        {
            _sessions.TryRemove(sessionToken, out _);
            return Task.CompletedTask;
        }
        
        public Task<string?> GetUserRoleBySessionTokenAsync(string sessionToken)
        {
            _roles.TryGetValue(sessionToken, out string? role);

            return Task.FromResult(role);
        }

        public Task CreateUserAsync(UserAccount user)
        {
            return Task.CompletedTask;
        }

        public Task<UserAccount?> GetUserByUsernameAsync(string username)
        {
            return Task.FromResult<UserAccount?>(null);
        }

        public void SetUserRole(string sessionToken, string role)
        {
            _roles[sessionToken] = role;
        }
        
        public Task DeleteExpiredSessionsAsync()
        {
            return Task.CompletedTask;
        }
    }

    [TestInitialize]
    public void Setup()
    {
        _service = new UserSessionService(new FakeAuthRepository());
    }

    [TestMethod]
    public async Task CreateSession_ReturnsValidSessionToken()
    {
        string sessionToken = await _service.CreateSessionAsync(1);

        Assert.IsNotNull(sessionToken);
        Assert.IsFalse(string.IsNullOrWhiteSpace(sessionToken));
        Assert.AreEqual(32, sessionToken.Length);
    }

    [TestMethod]
    public async Task GetUserId_ValidSession_ReturnsUserId()
    {
        int expectedUserId = 42;

        string sessionToken = await _service.CreateSessionAsync(expectedUserId);

        int? actualUserId = await _service.GetUserIdBySessionTokenAsync(sessionToken);

        Assert.AreEqual(expectedUserId, actualUserId);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("invalid-session-id")]
    public async Task GetUserId_InvalidOrMissingSession_ReturnsNull(string? sessionToken)
    {
        int? result = await _service.GetUserIdBySessionTokenAsync(sessionToken);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task RemoveSession_MakesSessionInvalid()
    {
        string sessionToken = await _service.CreateSessionAsync(1);

        Assert.IsNotNull(await _service.GetUserIdBySessionTokenAsync(sessionToken));

        await _service.RemoveSessionByTokenAsync(sessionToken);

        int? result = await _service.GetUserIdBySessionTokenAsync(sessionToken);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task CreateSession_GeneratesUniqueIds()
    {
        string session1 = await _service.CreateSessionAsync(1);
        string session2 = await _service.CreateSessionAsync(1);

        Assert.AreNotEqual(session1, session2);
    }

    [TestMethod]
    public async Task RemoveSession_NonExistentSession_DoesNotThrow()
    {
        await _service.RemoveSessionByTokenAsync("non-existent-id");
        await _service.RemoveSessionByTokenAsync(null);
    }

    [TestMethod]
    public async Task CreateAndRemoveSession_ConcurrentAccess_RemainsConsistent()
    {
        var generatedIds = new ConcurrentBag<string>();
        const int operationsCount = 1000;

        await Parallel.ForAsync(0, operationsCount, async (i, _) =>
        {
            string id = await _service.CreateSessionAsync(i);
            generatedIds.Add(id);
        });

        Assert.AreEqual(
            operationsCount,
            generatedIds.Distinct().Count());

        await Parallel.ForEachAsync(generatedIds, async (id, _) => { await _service.RemoveSessionByTokenAsync(id); });

        foreach (var id in generatedIds)
        {
            Assert.IsNull(await _service.GetUserIdBySessionTokenAsync(id));
        }
    }
}