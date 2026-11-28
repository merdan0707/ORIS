namespace MiniHttpServer.Models;

public class CardWriteRequest
{
    public string Slug { get; set; } = "";

    public string Name { get; set; } = "";

    public int Cost { get; set; }

    public int Power { get; set; }

    public string? AbilityText { get; set; }

    public string? FlavorText { get; set; }

    public string? ImagePath { get; set; }

    public string Status { get; set; } = "released";

    public int SeriesId { get; set; }

    public int? ArtistId { get; set; }

    public int? InkerId { get; set; }

    public int? ColoristId { get; set; }

    public List<int> AbilityIds { get; set; } = new();

    public List<int> CategoryIds { get; set; } = new();
}