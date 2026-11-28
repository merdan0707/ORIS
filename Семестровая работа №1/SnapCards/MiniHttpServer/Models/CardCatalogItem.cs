namespace MiniHttpServer.Models;

public class CardCatalogItem
{
    public Card Card { get; set; } = new();

    public string SeriesName { get; set; } = "";
    public string SeriesSlug { get; set; } = "";

    public string? ArtistName { get; set; }
    public string? ArtistSlug { get; set; }

    public string? InkerName { get; set; }
    public string? InkerSlug { get; set; }

    public string? ColoristName { get; set; }
    public string? ColoristSlug { get; set; }

    public List<string> AbilitySlugs { get; set; } = new();

    public List<string> CategorySlugs { get; set; } = new();
}