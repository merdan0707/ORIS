namespace MiniHttpServer.Models;

public class CatalogFilterOptions
{
    public List<CatalogFilterOption> Abilities { get; set; } = new();

    public List<CatalogFilterOption> Series { get; set; } = new();

    public List<CatalogFilterOption> Categories { get; set; } = new();

    public List<CatalogFilterOption> Artists { get; set; } = new();

    public List<CatalogFilterOption> Inkers { get; set; } = new();

    public List<CatalogFilterOption> Colorists { get; set; } = new();
}