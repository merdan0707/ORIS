using MiniHttpServer.Models;

namespace MiniHttpServer.Repositories.Cards;

public interface ICardRepository
{
    // Получение каталога карточек
    Task<IReadOnlyList<CardCatalogItem>> GetCatalogAsync(
        CancellationToken cancellationToken = default);

    // Получение одной страницы каталога
    Task<CardCatalogPage> GetCatalogPageAsync(
        int limit,
        int offset,
        string? search = null,
        string? cost = null,
        string? power = null,
        string? ability = null,
        string? source = null,
        string? status = null,
        string? category = null,
        string? artist = null,
        string? inker = null,
        string? colorist = null,
        string? sortBy = "name",
        bool descending = false,
        CancellationToken cancellationToken = default);
    
    // Получение карточки по slug
    Task<CardCatalogItem?> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default);

    // Получение вариантов фильтров
    Task<CatalogFilterOptions> GetFilterOptionsAsync(
        CancellationToken cancellationToken = default);
    
    // Получение справочников для создания и редактирования карточек
    Task<CardWriteOptions> GetWriteOptionsAsync(
        CancellationToken cancellationToken = default);

    // Создание карточки
    Task<int> CreateAsync(
        CardWriteRequest request,
        CancellationToken cancellationToken = default);

    // Изменение карточки
    Task<bool> UpdateAsync(
        int id,
        CardWriteRequest request,
        CancellationToken cancellationToken = default);

    // Удаление карточки
    Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default);
}