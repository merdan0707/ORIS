using System.Text.RegularExpressions;
using MiniHttpServer.Models;
using MiniHttpServer.ORM;

namespace MiniHttpServer.Repositories.Cards;

public class CardRepository : ICardRepository
{
    private readonly IOrmContext _orm;

    public CardRepository(IOrmContext orm)
    {
        _orm = orm;
    }

    public async Task<IReadOnlyList<CardCatalogItem>> GetCatalogAsync(
        CancellationToken cancellationToken = default)
    {
        var cards = await _orm.GetAllAsync<Card>(
            "cards", cancellationToken);

        var series = await _orm.GetAllAsync<Series>(
            "series", cancellationToken);

        var artists = await _orm.GetAllAsync<Artist>(
            "artists", cancellationToken);

        var abilities = await _orm.GetAllAsync<Ability>(
            "abilities", cancellationToken);

        var categories = await _orm.GetAllAsync<Category>(
            "categories", cancellationToken);

        var cardAbilities = await _orm.GetAllAsync<CardAbility>(
            "card_abilities", cancellationToken);

        var cardCategories = await _orm.GetAllAsync<CardCategory>(
            "card_categories", cancellationToken);

        var seriesById = series.ToDictionary(x => x.Id);
        var artistsById = artists.ToDictionary(x => x.Id);
        var abilitiesById = abilities.ToDictionary(x => x.Id);
        var categoriesById = categories.ToDictionary(x => x.Id);

        var abilitiesByCard = cardAbilities
            .GroupBy(x => x.CardId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(x => abilitiesById.ContainsKey(x.AbilityId))
                    .Select(x => abilitiesById[x.AbilityId].Slug)
                    .ToList());

        var categoriesByCard = cardCategories
            .GroupBy(x => x.CardId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(x => categoriesById.ContainsKey(x.CategoryId))
                    .Select(x => categoriesById[x.CategoryId].Slug)
                    .ToList());

        var result = new List<CardCatalogItem>();

        foreach (var card in cards)
        {
            seriesById.TryGetValue(card.SeriesId, out var cardSeries);

            artistsById.TryGetValue(card.ArtistId ?? -1, out var artist);
            artistsById.TryGetValue(card.InkerId ?? -1, out var inker);
            artistsById.TryGetValue(card.ColoristId ?? -1, out var colorist);

            abilitiesByCard.TryGetValue(card.Id, out var cardAbilitySlugs);
            categoriesByCard.TryGetValue(card.Id, out var cardCategorySlugs);

            result.Add(new CardCatalogItem
            {
                Card = card,

                SeriesName = cardSeries?.Name ?? "",
                SeriesSlug = cardSeries?.Slug ?? "",

                ArtistName = artist?.Name,
                ArtistSlug = artist?.Slug,

                InkerName = inker?.Name,
                InkerSlug = inker?.Slug,

                ColoristName = colorist?.Name,
                ColoristSlug = colorist?.Slug,

                AbilitySlugs = cardAbilitySlugs ?? new List<string>(),
                CategorySlugs = cardCategorySlugs ?? new List<string>()
            });
        }

        return result;
    }

    public async Task<CardCatalogPage> GetCatalogPageAsync(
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
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0 || limit > 100)
            throw new ArgumentOutOfRangeException(nameof(limit));

        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset));

        search = search?.Trim();

        // Получаем общее количество карточек.
        // Подготавливаем параметры фильтрации.
        search = search?.Trim();

        var parameters = new Dictionary<string, object?>
        {
            ["Search"] = string.IsNullOrWhiteSpace(search) ? null : search,
            ["Cost"] = cost,
            ["Power"] = power,
            ["Ability"] = ability,
            ["Source"] = source,
            ["Status"] = status,
            ["Category"] = category,
            ["Artist"] = artist,
            ["Inker"] = inker,
            ["Colorist"] = colorist
        };

        // Общие условия для подсчёта и получения карточек.
        const string whereSql = """
                                WHERE (
                                    CAST(@Search AS text) IS NULL
                                    OR CAST(@Search AS text) = ''
                                    OR c.name ILIKE '%' || CAST(@Search AS text) || '%'
                                    OR COALESCE(c.ability_text, '') ILIKE '%' || CAST(@Search AS text) || '%'
                                )
                                AND (
                                    CAST(@Cost AS text) IS NULL OR CAST(@Cost AS text) = ''
                                    OR c.cost::text = ANY(string_to_array(CAST(@Cost AS text), ','))
                                    OR (
                                        '6+' = ANY(string_to_array(CAST(@Cost AS text), ','))
                                        AND c.cost >= 6
                                    )
                                )
                                AND (
                                    CAST(@Power AS text) IS NULL OR CAST(@Power AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM unnest(string_to_array(CAST(@Power AS text), ',')) AS p(value)
                                        WHERE
                                            (p.value = '8+' AND c.power >= 8)
                                            OR (
                                                p.value <> '8+'
                                                AND c.power BETWEEN
                                                    split_part(p.value, '-', 1)::int
                                                    AND split_part(p.value, '-', 2)::int
                                            )
                                    )
                                )
                                AND (
                                    CAST(@Status AS text) IS NULL OR CAST(@Status AS text) = ''
                                    OR LOWER(c.status) = ANY(string_to_array(CAST(@Status AS text), ','))
                                )
                                AND (
                                    CAST(@Source AS text) IS NULL OR CAST(@Source AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM series s
                                        WHERE s.id = c.series_id
                                          AND s.slug = ANY(string_to_array(CAST(@Source AS text), ','))
                                    )
                                )
                                AND (
                                    CAST(@Artist AS text) IS NULL OR CAST(@Artist AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM artists a
                                        WHERE a.id = c.artist_id
                                          AND a.slug = ANY(string_to_array(CAST(@Artist AS text), ','))
                                    )
                                )
                                AND (
                                    CAST(@Inker AS text) IS NULL OR CAST(@Inker AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM artists a
                                        WHERE a.id = c.inker_id
                                          AND a.slug = ANY(string_to_array(CAST(@Inker AS text), ','))
                                    )
                                )
                                AND (
                                    CAST(@Colorist AS text) IS NULL OR CAST(@Colorist AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM artists a
                                        WHERE a.id = c.colorist_id
                                          AND a.slug = ANY(string_to_array(CAST(@Colorist AS text), ','))
                                    )
                                )
                                AND (
                                    CAST(@Ability AS text) IS NULL OR CAST(@Ability AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM card_abilities ca
                                        INNER JOIN abilities a ON a.id = ca.ability_id
                                        WHERE ca.card_id = c.id
                                          AND a.slug = ANY(string_to_array(CAST(@Ability AS text), ','))
                                    )
                                    OR (
                                        'no-ability' = ANY(string_to_array(CAST(@Ability AS text), ','))
                                        AND NOT EXISTS (
                                            SELECT 1
                                            FROM card_abilities ca
                                            WHERE ca.card_id = c.id
                                        )
                                    )
                                )
                                AND (
                                    CAST(@Category AS text) IS NULL OR CAST(@Category AS text) = ''
                                    OR EXISTS (
                                        SELECT 1
                                        FROM card_categories cc
                                        INNER JOIN categories cat ON cat.id = cc.category_id
                                        WHERE cc.card_id = c.id
                                          AND cat.slug = ANY(string_to_array(CAST(@Category AS text), ','))
                                    )
                                )
                                """;

        // Получаем общее количество карточек с учётом фильтров.
        string countSql = $"""
                           SELECT COUNT(*) AS id
                           FROM cards c
                           {whereSql}
                           """;

        var countResult = await _orm.QueryAsync<Card>(
            countSql,
            parameters,
            cancellationToken);

        int total = countResult.First().Id;

        // Разрешаем только известные варианты сортировки.
        string sortColumn = sortBy?.ToLowerInvariant() switch
        {
            "cost" => "c.cost",
            "power" => "c.power",
            _ => "c.name"
        };

        string sortDirection = descending ? "DESC" : "ASC";

        // Получаем только нужную страницу.
        string cardsSql = $"""
                           SELECT c.* FROM cards c
                           {whereSql}
                           ORDER BY {sortColumn} {sortDirection}, c.id ASC
                           LIMIT @Limit
                           OFFSET @Offset
                           """;

        parameters["Limit"] = limit;
        parameters["Offset"] = offset;

        var cards = await _orm.QueryAsync<Card>(
            cardsSql,
            parameters,
            cancellationToken);

        // Если карточек на этой странице нет, возвращаем пустой результат.
        if (cards.Count == 0)
        {
            return new CardCatalogPage
            {
                Cards = Array.Empty<CardCatalogItem>(),
                Total = total,
                Offset = offset,
                Limit = limit
            };
        }

        // Получаем справочники.
        var series = await _orm.GetAllAsync<Series>(
            "series", cancellationToken);

        var artists = await _orm.GetAllAsync<Artist>(
            "artists", cancellationToken);

        var abilities = await _orm.GetAllAsync<Ability>(
            "abilities", cancellationToken);

        var categories = await _orm.GetAllAsync<Category>(
            "categories", cancellationToken);

        // Получаем связи только для карточек текущей страницы.
        int[] cardIds = cards.Select(x => x.Id).ToArray();

        var cardAbilities = await _orm.QueryAsync<CardAbility>(
            """
            SELECT *
            FROM card_abilities
            WHERE card_id = ANY(@CardIds)
            """,
            new Dictionary<string, object?>
            {
                ["CardIds"] = cardIds
            },
            cancellationToken);

        var cardCategories = await _orm.QueryAsync<CardCategory>(
            """
            SELECT *
            FROM card_categories
            WHERE card_id = ANY(@CardIds)
            """,
            new Dictionary<string, object?>
            {
                ["CardIds"] = cardIds
            },
            cancellationToken);

        // словари для быстрого поиска связанных данных.
        var seriesById = series.ToDictionary(x => x.Id);
        var artistsById = artists.ToDictionary(x => x.Id);
        var abilitiesById = abilities.ToDictionary(x => x.Id);
        var categoriesById = categories.ToDictionary(x => x.Id);

        var abilitiesByCard = cardAbilities
            .GroupBy(x => x.CardId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(x => abilitiesById.ContainsKey(x.AbilityId))
                    .Select(x => abilitiesById[x.AbilityId].Slug)
                    .ToList());

        var categoriesByCard = cardCategories
            .GroupBy(x => x.CardId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Where(x => categoriesById.ContainsKey(x.CategoryId))
                    .Select(x => categoriesById[x.CategoryId].Slug)
                    .ToList());

        // Собираем карточки с дополнительной информацией.
        var result = new List<CardCatalogItem>();

        foreach (var card in cards)
        {
            seriesById.TryGetValue(card.SeriesId, out var cardSeries);

            artistsById.TryGetValue(card.ArtistId ?? -1, out var artist_);
            artistsById.TryGetValue(card.InkerId ?? -1, out var inker_);
            artistsById.TryGetValue(card.ColoristId ?? -1, out var colorist_);

            abilitiesByCard.TryGetValue(card.Id, out var cardAbilitySlugs);
            categoriesByCard.TryGetValue(card.Id, out var cardCategorySlugs);

            result.Add(new CardCatalogItem
            {
                Card = card,

                SeriesName = cardSeries?.Name ?? "",
                SeriesSlug = cardSeries?.Slug ?? "",

                ArtistName = artist_?.Name,
                ArtistSlug = artist_?.Slug,

                InkerName = inker_?.Name,
                InkerSlug = inker_?.Slug,

                ColoristName = colorist_?.Name,
                ColoristSlug = colorist_?.Slug,

                AbilitySlugs = cardAbilitySlugs ?? new List<string>(),
                CategorySlugs = cardCategorySlugs ?? new List<string>()
            });
        }

        return new CardCatalogPage
        {
            Cards = result,
            Total = total,
            Offset = offset,
            Limit = limit
        };
    }

    public async Task<CardCatalogItem?> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return null;

        const string cardSql = """
                               SELECT *
                               FROM cards
                               WHERE slug = @Slug
                               LIMIT 1
                               """;

        var cards = await _orm.QueryAsync<Card>(
            cardSql,
            new Dictionary<string, object?>
            {
                ["Slug"] = slug
            },
            cancellationToken);

        var card = cards.FirstOrDefault();

        if (card == null)
            return null;

        // запрос для связанных данных.
        var seriesTask = _orm.QueryAsync<Series>(
            """
            SELECT *
            FROM series
            WHERE id = @SeriesId
            """,
            new Dictionary<string, object?>
            {
                ["SeriesId"] = card.SeriesId
            },
            cancellationToken);

        var artistsTask = _orm.QueryAsync<Artist>(
            """
            SELECT *
            FROM artists
            WHERE id IN (@ArtistId, @InkerId, @ColoristId)
            """,
            new Dictionary<string, object?>
            {
                ["ArtistId"] = card.ArtistId ?? -1,
                ["InkerId"] = card.InkerId ?? -1,
                ["ColoristId"] = card.ColoristId ?? -1
            },
            cancellationToken);

        var abilitiesTask = _orm.QueryAsync<Ability>(
            """
            SELECT a.*
            FROM abilities a
            INNER JOIN card_abilities ca ON ca.ability_id = a.id
            WHERE ca.card_id = @CardId
            """,
            new Dictionary<string, object?>
            {
                ["CardId"] = card.Id
            },
            cancellationToken);

        var categoriesTask = _orm.QueryAsync<Category>(
            """
            SELECT c.*
            FROM categories c
            INNER JOIN card_categories cc ON cc.category_id = c.id
            WHERE cc.card_id = @CardId
            """,
            new Dictionary<string, object?>
            {
                ["CardId"] = card.Id
            },
            cancellationToken);

        // 3. Выполняем четыре независимых запроса параллельно.
        await Task.WhenAll(
            seriesTask,
            artistsTask,
            abilitiesTask,
            categoriesTask);

        var series = (await seriesTask).FirstOrDefault();
        var artists = await artistsTask;
        var abilities = await abilitiesTask;
        var categories = await categoriesTask;

        // 4. Находим художников по их ID.
        var artistsById = artists.ToDictionary(x => x.Id);

        artistsById.TryGetValue(card.ArtistId ?? -1, out var artist);
        artistsById.TryGetValue(card.InkerId ?? -1, out var inker);
        artistsById.TryGetValue(card.ColoristId ?? -1, out var colorist);

        // 5. Собираем итоговую модель карточки.
        return new CardCatalogItem
        {
            Card = card,

            SeriesName = series?.Name ?? "",
            SeriesSlug = series?.Slug ?? "",

            ArtistName = artist?.Name,
            ArtistSlug = artist?.Slug,

            InkerName = inker?.Name,
            InkerSlug = inker?.Slug,

            ColoristName = colorist?.Name,
            ColoristSlug = colorist?.Slug,

            AbilitySlugs = abilities
                .Select(x => x.Slug)
                .ToList(),

            CategorySlugs = categories
                .Select(x => x.Slug)
                .ToList()
        };
    }


    public async Task<CatalogFilterOptions> GetFilterOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var series = await _orm.GetAllAsync<Series>(
            "series", cancellationToken);

        var artists = await _orm.QueryAsync<CatalogFilterOption>(
            """
            SELECT DISTINCT a.slug, a.name
            FROM artists a
            INNER JOIN cards c ON c.artist_id = a.id
            ORDER BY a.name
            """,
            cancellationToken: cancellationToken);

        var inkers = await _orm.QueryAsync<CatalogFilterOption>(
            """
            SELECT DISTINCT a.slug, a.name
            FROM artists a
            INNER JOIN cards c ON c.inker_id = a.id
            ORDER BY a.name
            """,
            cancellationToken: cancellationToken);

        var colorists = await _orm.QueryAsync<CatalogFilterOption>(
            """
            SELECT DISTINCT a.slug, a.name
            FROM artists a
            INNER JOIN cards c ON c.colorist_id = a.id
            ORDER BY a.name
            """,
            cancellationToken: cancellationToken);

        var abilities = await _orm.GetAllAsync<Ability>(
            "abilities", cancellationToken);

        var categories = await _orm.GetAllAsync<Category>(
            "categories", cancellationToken);

        return new CatalogFilterOptions
        {
            Abilities = abilities
                .Select(x => new CatalogFilterOption
                {
                    Slug = x.Slug,
                    Name = x.Name
                })
                .OrderBy(x => x.Name)
                .ToList(),

            Series = series
                .OrderBy(x => x.SortOrder)
                .Select(x => new CatalogFilterOption
                {
                    Slug = x.Slug,
                    Name = x.Name
                })
                .ToList(),

            Categories = categories
                .Select(x => new CatalogFilterOption
                {
                    Slug = x.Slug,
                    Name = x.Name
                })
                .OrderBy(x => x.Name)
                .ToList(),

            Artists = artists.ToList(),
            Inkers = inkers.ToList(),
            Colorists = colorists.ToList()
        };
    }


    public async Task<CardWriteOptions> GetWriteOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var series = await _orm.GetAllAsync<Series>(
            "series", cancellationToken);

        var artists = await _orm.GetAllAsync<Artist>(
            "artists", cancellationToken);

        var abilities = await _orm.GetAllAsync<Ability>(
            "abilities", cancellationToken);

        var categories = await _orm.GetAllAsync<Category>(
            "categories", cancellationToken);

        return new CardWriteOptions
        {
            Series = series
                .OrderBy(x => x.SortOrder)
                .Select(x => new CardWriteOption
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug
                })
                .ToList(),

            Artists = artists
                .OrderBy(x => x.Name)
                .Select(x => new CardWriteOption
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug
                })
                .ToList(),

            Abilities = abilities
                .OrderBy(x => x.Name)
                .Select(x => new CardWriteOption
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug
                })
                .ToList(),

            Categories = categories
                .OrderBy(x => x.Name)
                .Select(x => new CardWriteOption
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug
                })
                .ToList()
        };
    }

    public async Task<int> CreateAsync(
        CardWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        return await _orm.ExecuteInTransactionAsync(
            async transaction =>
            {
                const string sql = """
                                   INSERT INTO cards (
                                       slug, name, cost, power,
                                       ability_text, flavor_text, image_path,
                                       status, series_id, artist_id, inker_id, colorist_id
                                   )
                                   VALUES (
                                       @Slug, @Name, @Cost, @Power,
                                       @AbilityText, @FlavorText, @ImagePath,
                                       @Status, @SeriesId, @ArtistId, @InkerId, @ColoristId
                                   )
                                   RETURNING id
                                   """;

                var parameters = new Dictionary<string, object?>
                {
                    ["Slug"] = request.Slug,
                    ["Name"] = request.Name.Trim(),
                    ["Cost"] = (short)request.Cost,
                    ["Power"] = (short)request.Power,
                    ["AbilityText"] = request.AbilityText,
                    ["FlavorText"] = request.FlavorText,
                    ["ImagePath"] = request.ImagePath,
                    ["Status"] = request.Status,
                    ["SeriesId"] = request.SeriesId,
                    ["ArtistId"] = request.ArtistId,
                    ["InkerId"] = request.InkerId,
                    ["ColoristId"] = request.ColoristId
                };

                var cards = await transaction.QueryAsync<Card>(
                    sql, parameters, cancellationToken);

                int cardId = cards.First().Id;

                foreach (int abilityId in request.AbilityIds.Distinct())
                {
                    const string insertAbilitySql = """
                                                    INSERT INTO card_abilities (card_id, ability_id)
                                                    VALUES (@CardId, @AbilityId)
                                                    """;

                    await transaction.ExecuteAsync(
                        insertAbilitySql,
                        new Dictionary<string, object?>
                        {
                            ["CardId"] = cardId,
                            ["AbilityId"] = abilityId
                        },
                        cancellationToken);
                }

                foreach (int categoryId in request.CategoryIds.Distinct())
                {
                    const string insertCategorySql = """
                                                     INSERT INTO card_categories (card_id, category_id)
                                                     VALUES (@CardId, @CategoryId)
                                                     """;

                    await transaction.ExecuteAsync(
                        insertCategorySql,
                        new Dictionary<string, object?>
                        {
                            ["CardId"] = cardId,
                            ["CategoryId"] = categoryId
                        },
                        cancellationToken);
                }

                return cardId;
            },
            cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        int id,
        CardWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        return await _orm.ExecuteInTransactionAsync(
            async transaction =>
            {
                const string sql = """
                                   UPDATE cards
                                   SET
                                       slug = @Slug,
                                       name = @Name,
                                       cost = @Cost,
                                       power = @Power,
                                       ability_text = @AbilityText,
                                       flavor_text = @FlavorText,
                                       image_path = @ImagePath,
                                       status = @Status,
                                       series_id = @SeriesId,
                                       artist_id = @ArtistId,
                                       inker_id = @InkerId,
                                       colorist_id = @ColoristId
                                   WHERE id = @Id
                                   """;

                var parameters = new Dictionary<string, object?>
                {
                    ["Id"] = id,
                    ["Slug"] = request.Slug,
                    ["Name"] = request.Name.Trim(),
                    ["Cost"] = (short)request.Cost,
                    ["Power"] = (short)request.Power,
                    ["AbilityText"] = request.AbilityText,
                    ["FlavorText"] = request.FlavorText,
                    ["ImagePath"] = request.ImagePath,
                    ["Status"] = request.Status,
                    ["SeriesId"] = request.SeriesId,
                    ["ArtistId"] = request.ArtistId,
                    ["InkerId"] = request.InkerId,
                    ["ColoristId"] = request.ColoristId
                };

                int affectedRows = await transaction.ExecuteAsync(
                    sql, parameters, cancellationToken);

                if (affectedRows == 0)
                    return false;

                await transaction.ExecuteAsync(
                    "DELETE FROM card_abilities WHERE card_id = @Id",
                    new Dictionary<string, object?> { ["Id"] = id },
                    cancellationToken);

                await transaction.ExecuteAsync(
                    "DELETE FROM card_categories WHERE card_id = @Id",
                    new Dictionary<string, object?> { ["Id"] = id },
                    cancellationToken);

                foreach (int abilityId in request.AbilityIds.Distinct())
                {
                    await transaction.ExecuteAsync(
                        """
                        INSERT INTO card_abilities (card_id, ability_id)
                        VALUES (@CardId, @AbilityId)
                        """,
                        new Dictionary<string, object?>
                        {
                            ["CardId"] = id,
                            ["AbilityId"] = abilityId
                        },
                        cancellationToken);
                }

                foreach (int categoryId in request.CategoryIds.Distinct())
                {
                    await transaction.ExecuteAsync(
                        """
                        INSERT INTO card_categories (card_id, category_id)
                        VALUES (@CardId, @CategoryId)
                        """,
                        new Dictionary<string, object?>
                        {
                            ["CardId"] = id,
                            ["CategoryId"] = categoryId
                        },
                        cancellationToken);
                }

                return true;
            },
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
                           DELETE FROM cards
                           WHERE id = @Id
                           """;

        int affectedRows = await _orm.ExecuteAsync(
            sql,
            new Dictionary<string, object?>
            {
                ["Id"] = id
            },
            cancellationToken);

        return affectedRows > 0;
    }


    private static void ValidateRequest(CardWriteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Slug) ||
            request.Slug.Length > 80 ||
            !Regex.IsMatch(request.Slug, @"^[a-z0-9]+(-[a-z0-9]+)*$"))
        {
            throw new ArgumentException("Некорректный slug карточки.");
        }

        if (string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Trim().Length > 80)
        {
            throw new ArgumentException("Название карточки должно содержать от 1 до 80 символов.");
        }

        if (request.Cost < 0 || request.Cost > short.MaxValue)
            throw new ArgumentException("Некорректная стоимость карточки.");

        if (request.Power < short.MinValue || request.Power > short.MaxValue)
            throw new ArgumentException("Некорректная сила карточки.");

        if (request.FlavorText?.Length > 300)
            throw new ArgumentException("FlavorText не должен превышать 300 символов.");

        if (request.ImagePath?.Length > 200)
            throw new ArgumentException("ImagePath не должен превышать 200 символов.");

        if (request.Status != "released" && request.Status != "unreleased")
            throw new ArgumentException("Некорректный статус карточки.");

        if (request.SeriesId <= 0)
            throw new ArgumentException("Необходимо указать серию.");

        if (request.ArtistId <= 0 && request.ArtistId.HasValue)
            throw new ArgumentException("Некорректный ID художника.");

        if (request.InkerId <= 0 && request.InkerId.HasValue)
            throw new ArgumentException("Некорректный ID контуровщика.");

        if (request.ColoristId <= 0 && request.ColoristId.HasValue)
            throw new ArgumentException("Некорректный ID колориста.");

        if (request.AbilityIds == null || request.CategoryIds == null)
            throw new ArgumentException("Списки способностей и категорий не могут быть null.");

        if (request.AbilityIds.Any(id => id <= 0) ||
            request.CategoryIds.Any(id => id <= 0))
        {
            throw new ArgumentException("ID способностей и категорий должны быть положительными.");
        }
    }
}