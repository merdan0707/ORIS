namespace MiniHttpServer.Models;

public class CardWriteOptions
{
    public List<CardWriteOption> Series { get; set; } = new();

    public List<CardWriteOption> Artists { get; set; } = new();

    public List<CardWriteOption> Abilities { get; set; } = new();

    public List<CardWriteOption> Categories { get; set; } = new();
}

public class CardWriteOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
}

