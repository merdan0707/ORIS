namespace MiniHttpServer.Models;

public class CardCatalogPage
{
    public IReadOnlyList<CardCatalogItem> Cards { get; set; }
        = Array.Empty<CardCatalogItem>();

    public int Total { get; set; }

    public int Offset { get; set; }

    public int Limit { get; set; }

    public bool HasMore => Offset + Cards.Count < Total;
}