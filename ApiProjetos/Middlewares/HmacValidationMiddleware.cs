using System.Security.Cryptography;
using System.Text;

public class HmacValidationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _config;

    private const string HeaderKey = "X-Api-Key";
    private const string HeaderSignature = "X-Api-Signature";

    public HmacValidationMiddleware(RequestDelegate next, IConfiguration config)
    {
        _next = next;
        _config = config;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(HeaderKey, out var apiKey) ||
            !context.Request.Headers.TryGetValue(HeaderSignature, out var signature))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "Headers ausentes" });
            return;
        }

        var secret = _config[$"ApiProjects:{apiKey}"];
        if (string.IsNullOrEmpty(secret))
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "API Key inválida" });
            return;
        }

        var message = apiKey;
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var messageBytes = Encoding.UTF8.GetBytes(message);

        using var hmac = new HMACSHA256(keyBytes);
        var computedHash = Convert.ToBase64String(hmac.ComputeHash(messageBytes));

        if (signature != computedHash)
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "Assinatura inválida" });
            return;
        }

        await _next(context);
    }
}
