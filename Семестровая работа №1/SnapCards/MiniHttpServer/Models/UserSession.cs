namespace MiniHttpServer.Models;

public class UserSession
{
    public string SessionToken { get; set; } = "";
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}