using System.Text.RegularExpressions;
using MiniHttpServer.Framework.Services.Authentication;
using MiniHttpServer.Models;
using MiniHttpServer.Repositories.Authentication;
using Npgsql;

namespace MiniHttpServer.Services.Authentication;

public class RegistrationService : IRegistrationService
{
    private readonly IAuthRepository _authRepository;

    public RegistrationService(IAuthRepository authRepository)
    {
        _authRepository = authRepository;
    }

    public async Task<RegistrationResult> RegisterAsync(
        string username,
        string email,
        string password)
    {
        username = username?.Trim() ?? "";
        email = email?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password))
        {
            return CreateResult(false, "Заполните все поля", 400);
        }

        if (!Regex.IsMatch(username, @"^[A-Za-z0-9_]{3,32}$"))
        {
            return CreateResult(
                false,
                "Username должен содержать от 3 до 32 символов: латинские буквы, цифры или _",
                400);
        }

        if (email.Length > 120 ||
            !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            return CreateResult(false, "Некорректный email", 400);
        }

        if (password.Length < 8 || password.Length > 128)
        {
            return CreateResult(
                false,
                "Пароль должен содержать от 8 до 128 символов",
                400);
        }

        var existingUser =
            await _authRepository.GetUserByUsernameAsync(username);

        if (existingUser != null)
        {
            return CreateResult(
                false,
                "Это имя пользователя уже занято",
                409);
        }

        existingUser =
            await _authRepository.GetUserByEmailAsync(email);

        if (existingUser != null)
        {
            return CreateResult(
                false,
                "Этот email уже зарегистрирован",
                409);
        }

        var user = new UserAccount
        {
            Username = username,
            Email = email,
            PasswordHash = PasswordHasher.HashPassword(password)
        };

        try
        {
            await _authRepository.CreateUserAsync(user);
        }
        catch (PostgresException ex)
            when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return CreateResult(
                false,
                "Пользователь с таким именем или email уже существует",
                409);
        }

        return CreateResult(
            true,
            "Регистрация прошла успешно",
            200);
    }

    private static RegistrationResult CreateResult(
        bool success,
        string message,
        int statusCode)
    {
        return new RegistrationResult
        {
            Success = success,
            Message = message,
            StatusCode = statusCode
        };
    }
}