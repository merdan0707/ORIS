using System.Net;
using MiniHttpServer.Framework.Attributes;
using MiniHttpServer.Framework.Configuration;
using MiniHttpServer.Framework.Controllers;
using MiniHttpServer.Framework.Results;
using MiniHttpServer.ORM;
using MiniHttpServer.Repositories.Authentication;
using MiniHttpServer.Services.Authentication;

namespace MiniHttpServer.Controllers;

[HttpController]
public class AuthController : BaseController
{
    private static readonly IAuthRepository AuthRepository =
        new AuthRepository(
            new OrmContext(
                ConfigurationManager.Instance.Settings.ConnectionString));

    [HttpPost]
    public async Task<IHttpResult> Login([FromForm] string email, [FromForm] string password)
    {
        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            return Json(
                new { Success = false, Message = "Введите email и пароль" },
                400);
        }

        var user = await AuthRepository.GetUserByEmailAsync(email.Trim());

        if (user == null ||
            !PasswordHasher.VerifyPassword(password, user.PasswordHash))
        {
            return Json(
                new { Success = false, Message = "Неверный email или пароль" },
                401);
        }

        string sessionToken = await SessionService.CreateSessionAsync(user.Id);

        var cookie = new Cookie("sessionToken", sessionToken, "/")
        {
            HttpOnly = true,
            Secure = Context.Request.IsSecureConnection,
            Expires = DateTime.UtcNow.AddMinutes(30)
        };

        Context.Response.SetCookie(cookie);

        return Json(new
        {
            Success = true,
            Message = "Вход выполнен",
            Username = user.Username,
            Role = user.Role
        });
    }

    [HttpPost]
    public async Task<IHttpResult> Logout()
    {
        string? sessionToken = Context.Request.Cookies["sessionToken"]?.Value;

        await SessionService.RemoveSessionByTokenAsync(sessionToken);

        var cookie = new Cookie("sessionToken", string.Empty, "/")
        {
            HttpOnly = true,
            Secure = Context.Request.IsSecureConnection,
            Expires = DateTime.UtcNow.AddDays(-1)
        };

        Context.Response.SetCookie(cookie);

        return Json(new
        {
            Success = true,
            Message = "Выход выполнен"
        });
    }

    [HttpPost]
    public async Task<IHttpResult> Register(
        [FromForm] string username,
        [FromForm] string email,
        [FromForm] string password)
    {
        var result = await RegistrationService.RegisterAsync(
            username, email, password);

        return Json(new
            {
                result.Success,
                result.Message
            },
            result.StatusCode);
    }

    [HttpGet]
    public async Task<IHttpResult> Me()
    {
        string? sessionToken =
            Context.Request.Cookies["sessionToken"]?.Value;

        int? userId =
            await SessionService.GetUserIdBySessionTokenAsync(sessionToken);

        if (userId == null)
        {
            return Json(
                new
                {
                    Success = false,
                    Message = "Пользователь не авторизован"
                },
                401);
        }

        var user = await AuthRepository.GetUserByIdAsync(userId.Value);

        if (user == null)
        {
            return Json(
                new
                {
                    Success = false,
                    Message = "Пользователь не найден"
                },
                401);
        }

        return Json(new
        {
            Success = true,
            User = new
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = user.Role
            }
        });
    }
}