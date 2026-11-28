using System.Net;
using MiniHttpServer.Framework.Results;
using MiniHttpServer.Framework.Services.Authentication;
using MiniHttpServer.HtmlTemplating;

namespace MiniHttpServer.Framework.Controllers;

public abstract class BaseController
{
    private static readonly IHtmlTemplateRenderer Renderer = new HtmlTemplateRenderer();
    protected HttpListenerContext Context { get; private set; } = null!;
    protected IUserSessionService SessionService { get; private set; } = null!;
    protected IRegistrationService RegistrationService { get; private set; } = null!;

    internal void Initialize(HttpListenerContext context,
        IUserSessionService sessionService, 
        IRegistrationService registrationService)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        SessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        RegistrationService = registrationService ?? throw new ArgumentNullException(nameof(registrationService));
    }

    protected IHttpResult Html(string html, int statusCode = (int)HttpStatusCode.OK)
        => new HtmlResult(html, statusCode);

    protected IHttpResult Json(object? data, int statusCode = (int)HttpStatusCode.OK)
        => new JsonResult(data, statusCode);

    protected IHttpResult Text(string text, int statusCode = (int)HttpStatusCode.OK)
        => new TextResult(text, statusCode);

    protected IHttpResult Page(string templatePath, object dataModel, int statusCode = (int)HttpStatusCode.OK)
        => new PageResult(templatePath, dataModel, Renderer, statusCode);
}