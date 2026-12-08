using ApiProjetos.Services.Auth;

public class AdminTokenMiddleware
{
    private const string BearerPrefix = "Bearer ";
    private const string LoginPath = "/auth/login";

    private readonly RequestDelegate _next;
    private readonly ILogger<AdminTokenMiddleware> _logger;

    public AdminTokenMiddleware(RequestDelegate next, ILogger<AdminTokenMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, AdminTokenService tokens)
    {
        if (!RequiresToken(context.Request))
        {
            await _next(context);
            return;
        }

        if (!tokens.Validate(ReadBearerToken(context.Request)))
        {
            _logger.LogWarning("Escrita negada sem token válido: {Method} {Path}.", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers.WWWAuthenticate = "Bearer";
            await context.Response.WriteAsJsonAsync(new { message = "Não autorizado" });
            return;
        }

        await _next(context);
    }

    // Negação por padrão: tudo que não é leitura exige token, exceto o próprio login.
    private static bool RequiresToken(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
            return false;

        var isLogin = HttpMethods.IsPost(request.Method) &&
            string.Equals(request.Path.Value?.TrimEnd('/'), LoginPath, StringComparison.OrdinalIgnoreCase);
        return !isLogin;
    }

    private static string? ReadBearerToken(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase)
            ? header[BearerPrefix.Length..].Trim()
            : null;
    }
}
