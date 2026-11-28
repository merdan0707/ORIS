namespace MiniHttpServer.Framework.Attributes;

/// <summary>
/// Указывает, что выполнение метода контроллера
/// разрешено только аутентифицированному пользователю.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuthorizeAttribute : Attribute
{
    public string? Role { get; }

    public AuthorizeAttribute(string? role = null)
    {
        Role = role;
    }
}