namespace MiniHttpServer.Models;

public class Card
{
    public int Id { get; set; }

    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";

    public short Cost { get; set; }
    public short Power { get; set; }

    public string? AbilityText { get; set; }
    public string? FlavorText { get; set; }
    public string? ImagePath { get; set; }

    public string Status { get; set; } = "released";

    public int SeriesId { get; set; }

    public int? ArtistId { get; set; }
    public int? InkerId { get; set; }
    public int? ColoristId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}