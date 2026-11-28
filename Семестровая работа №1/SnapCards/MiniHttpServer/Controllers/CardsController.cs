using MiniHttpServer.Framework.Attributes;
using MiniHttpServer.Framework.Configuration;
using MiniHttpServer.Framework.Controllers;
using MiniHttpServer.Framework.Results;
using MiniHttpServer.ORM;
using System.Text.Json;
using MiniHttpServer.Models;
using MiniHttpServer.Repositories.Cards;

namespace MiniHttpServer.Controllers;

[HttpController]
public class CardsController : BaseController
{
    private static ICardRepository CreateRepository()
    {
        var connectionString =
            ConfigurationManager.Instance.Settings.ConnectionString;

        IOrmContext orm = new OrmContext(connectionString);

        return new CardRepository(orm);
    }

    [HttpGet]
    public async Task<IHttpResult> Index()
    {
        var repository = CreateRepository();

        var cards = await repository.GetCatalogAsync();
        var filters = await repository.GetFilterOptionsAsync();

        return Json(new
        {
            success = true,
            count = cards.Count,
            cards,
            filters
        });
    }

    [HttpGet]
    [Route("filters")]
    public async Task<IHttpResult> Filters()
    {
        var repository = CreateRepository();

        var filters = await repository.GetFilterOptionsAsync();

        return Json(new
        {
            success = true,
            filters
        });
    }

    [HttpGet]
    [Route("page")]
    public async Task<IHttpResult> Page(
        [FromQuery] int limit = 48,
        [FromQuery] int offset = 0,
        [FromQuery] string? search = null,
        [FromQuery] string? cost = null,
        [FromQuery] string? power = null,
        [FromQuery] string? ability = null,
        [FromQuery] string? source = null,
        [FromQuery] string? status = null,
        [FromQuery] string? category = null,
        [FromQuery] string? artist = null,
        [FromQuery] string? inker = null,
        [FromQuery] string? colorist = null,
        [FromQuery] string? sortBy = "name",
        [FromQuery] bool descending = false)
    {
        if (limit <= 0 || limit > 100 || offset < 0)
        {
            return Json(new
            {
                success = false,
                message = "Некорректные параметры пагинации."
            }, 400);
        }

        var repository = CreateRepository();

        var page = await repository.GetCatalogPageAsync(
            limit,
            offset,
            search,
            cost,
            power,
            ability,
            source,
            status,
            category,
            artist,
            inker,
            colorist,
            sortBy,
            descending);

        return Json(new
        {
            success = true,
            cards = page.Cards,
            total = page.Total,
            offset = page.Offset,
            limit = page.Limit,
            hasMore = page.HasMore
        });
    }

    [HttpGet]
    [Route("get")]
    public async Task<IHttpResult> Get(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return Json(new
            {
                success = false,
                message = "Card slug is required."
            }, 400);
        }

        var repository = CreateRepository();

        var card = await repository.GetBySlugAsync(slug);

        if (card == null)
        {
            return Json(new
            {
                success = false,
                message = "Card not found."
            }, 404);
        }

        return Json(new
        {
            success = true,
            card
        });
    }


    [HttpGet]
    [Route("details")]
    public async Task<IHttpResult> Details([FromQuery] string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return Html("<h1>Не указан slug карточки.</h1>", 400);
        }

        var repository = CreateRepository();

        var item = await repository.GetBySlugAsync(slug);

        if (item == null)
        {
            return Html("<h1>Карточка не найдена.</h1>", 404);
        }

        var model = new
        {
            Title = $"{item.Card.Name} — SnapCards",
            Slug = slug,

            Name = item.Card.Name,
            Cost = item.Card.Cost,
            Power = item.Card.Power,
            ImagePath = item.Card.ImagePath ?? "",

            Ability = FormatTemplateSlugs(item.AbilitySlugs),

            Description = item.Card.AbilityText ?? item.Card.FlavorText ?? "",
            FlavorText = item.Card.FlavorText ?? item.Card.AbilityText ?? "",

            SeriesSlug = item.SeriesSlug,
            SeriesName = item.SeriesName,

            Category = FormatTemplateSlugs(item.CategorySlugs),

            Status = FormatTemplateName(item.Card.Status),

            ArtistName = item.ArtistName ?? "—",
            InkerName = item.InkerName ?? "—",
            ColoristName = item.ColoristName ?? "—"
        };

        return base.Page("card-details.html", model);
    }

    private static string FormatTemplateSlugs(IEnumerable<string> slugs)
    {
        return string.Join(", ", slugs.Select(FormatTemplateName));
    }

    private static string FormatTemplateName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "—";

        var words = value
            .Replace("-", " ")
            .Replace("_", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return string.Join(" ", words.Select(word =>
            char.ToUpperInvariant(word[0]) + word[1..]));
    }

    [HttpGet]
    [Route("options")]
    [Authorize("admin")]
    public async Task<IHttpResult> Options()
    {
        var repository = CreateRepository();

        var options = await repository.GetWriteOptionsAsync();

        return Json(new
        {
            success = true,
            options
        });
    }

    [HttpPost]
    [Route("create")]
    [Authorize("admin")]
    public async Task<IHttpResult> Create([FromBody] string body)
    {
        CardWriteRequest? request;

        try
        {
            request = JsonSerializer.Deserialize<CardWriteRequest>(body);
        }
        catch (JsonException)
        {
            return Json(new
            {
                success = false,
                message = "Некорректный JSON."
            }, 400);
        }

        if (request == null)
        {
            return Json(new
            {
                success = false,
                message = "Данные карточки отсутствуют."
            }, 400);
        }

        try
        {
            var repository = CreateRepository();
            int id = await repository.CreateAsync(request);

            return Json(new
            {
                success = true,
                message = "Карточка создана.",
                id
            }, 201);
        }
        catch (ArgumentException ex)
        {
            return Json(new
            {
                success = false,
                message = ex.Message
            }, 400);
        }
    }

    [HttpPost]
    [Route("update")]
    [Authorize("admin")]
    public async Task<IHttpResult> Update(
        [FromQuery] int id,
        [FromBody] string body)
    {
        if (id <= 0)
        {
            return Json(new
            {
                success = false,
                message = "Некорректный ID карточки."
            }, 400);
        }

        CardWriteRequest? request;

        try
        {
            request = JsonSerializer.Deserialize<CardWriteRequest>(body);
        }
        catch (JsonException)
        {
            return Json(new
            {
                success = false,
                message = "Некорректный JSON."
            }, 400);
        }

        if (request == null)
        {
            return Json(new
            {
                success = false,
                message = "Данные карточки отсутствуют."
            }, 400);
        }

        try
        {
            var repository = CreateRepository();
            bool updated = await repository.UpdateAsync(id, request);

            if (!updated)
            {
                return Json(new
                {
                    success = false,
                    message = "Карточка не найдена."
                }, 404);
            }

            return Json(new
            {
                success = true,
                message = "Карточка обновлена."
            });
        }
        catch (ArgumentException ex)
        {
            return Json(new
            {
                success = false,
                message = ex.Message
            }, 400);
        }
    }

    [HttpPost]
    [Route("delete")]
    [Authorize("admin")]
    public async Task<IHttpResult> Delete([FromQuery] int id)
    {
        if (id <= 0)
        {
            return Json(new
            {
                success = false,
                message = "Некорректный ID карточки."
            }, 400);
        }

        var repository = CreateRepository();
        bool deleted = await repository.DeleteAsync(id);

        if (!deleted)
        {
            return Json(new
            {
                success = false,
                message = "Карточка не найдена."
            }, 404);
        }

        return Json(new
        {
            success = true,
            message = "Карточка удалена."
        });
    }
}