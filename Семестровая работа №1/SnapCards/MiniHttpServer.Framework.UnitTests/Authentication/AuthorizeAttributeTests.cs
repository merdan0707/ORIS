using System.Reflection;
using MiniHttpServer.Framework.Attributes;
using MiniHttpServer.Framework.Services.Authentication;

namespace MiniHttpServer.Framework.UnitTests.Authentication;

[TestClass]
public class AuthorizeAttributeTests
{
    // Фейковый сервис
    private class FakeSessionService : IUserSessionService
    {
        public Task<string> CreateSessionAsync(int userId)
            => Task.FromResult("fake-session");

        public Task<int?> GetUserIdBySessionTokenAsync(string? sessionToken)
            => Task.FromResult<int?>(
                sessionToken == "fake-session" ? 1 : null);

        public Task RemoveSessionByTokenAsync(string? sessionToken)
            => Task.CompletedTask;

        public Task<string?> GetUserRoleBySessionTokenAsync(string? sessionToken)
        {
            return Task.FromResult<string?>(null);
        }
    }

    // Фиктивный контроллер для проверки атрибута
    private class TestController
    {
        [Authorize]
        public void ProtectedMethod()
        {
        }

        public void PublicMethod()
        {
        }
        
        [Authorize("admin")]
        public void AdminMethod()
        {
        }

        [Authorize("user")]
        public void UserMethod()
        {
        }
    }

    [TestMethod]
    public void MethodWithAuthorize_HasAttribute()
    {
        // Arrange
        var method = typeof(TestController).GetMethod(nameof(TestController.ProtectedMethod));

        // Act
        bool hasAttribute = method!.IsDefined(typeof(AuthorizeAttribute), true);

        // Assert
        Assert.IsTrue(hasAttribute);
    }

    [TestMethod]
    public void MethodWithoutAuthorize_DoesNotHaveAttribute()
    {
        // Arrange
        var method = typeof(TestController).GetMethod(nameof(TestController.PublicMethod));

        // Act
        bool hasAttribute = method!.IsDefined(typeof(AuthorizeAttribute), true);

        // Assert
        Assert.IsFalse(hasAttribute);
    }
    
    [TestMethod]
    public void AdminMethod_HasAdminRole()
    {
        var method = typeof(TestController).GetMethod(nameof(TestController.AdminMethod));

        var attribute = method!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.AreEqual("admin", attribute?.Role);
    }

    [TestMethod]
    public void UserMethod_HasUserRole()
    {
        var method = typeof(TestController).GetMethod(nameof(TestController.UserMethod));

        var attribute = method!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.AreEqual("user", attribute?.Role);
    }
}