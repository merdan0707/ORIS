namespace MiniHttpServer.Framework.Configuration;

public class ServerSettings
{
    public string Host { get; set; } = "127.0.1.1";
    public int Port { get; set; } = 8888;
    public string Path { get; set; } = "static/";
    public string ConnectionString { get; set; } = "";

    public bool IsValid => Port is > 0 and <= 65535
                           && !string.IsNullOrWhiteSpace(Host)
                           && !string.IsNullOrWhiteSpace(ConnectionString);
}