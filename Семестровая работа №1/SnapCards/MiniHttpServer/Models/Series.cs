namespace MiniHttpServer.Models;

public class Series
{
    public int Id { get; set; }

    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";

    public short SortOrder { get; set; }
}