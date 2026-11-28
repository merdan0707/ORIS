namespace MiniHttpServer.Framework.Services.Authentication;

public class RegistrationResult
{
    public bool Success { get; set; }

    public string Message { get; set; } = "";

    public int StatusCode { get; set; }
}