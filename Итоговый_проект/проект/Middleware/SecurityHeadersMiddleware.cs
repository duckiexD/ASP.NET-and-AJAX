namespace QuizLive.Middleware;

/// <summary>
/// Security headers: Content Security Policy (защита от XSS) + минимум 3 заголовка из ТЗ.
/// Инлайн-скрипты и инлайн-стили запрещены: весь JS/CSS — только локальные файлы ('self').
/// Swagger UI исключён из CSP (использует собственные инлайн-стили), это инструмент разработки.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        if (!context.Request.Path.StartsWithSegments("/swagger"))
        {
            headers["Content-Security-Policy"] =
                "default-src 'self'; " +
                "script-src 'self'; " +          // инлайн-скрипты запрещены
                "style-src 'self'; " +           // инлайн-стили запрещены
                "img-src 'self' data:; " +
                "connect-src 'self' ws: wss:; " + // SignalR WebSocket
                "font-src 'self'; " +
                "object-src 'none'; " +
                "frame-ancestors 'none'; " +
                "base-uri 'self'; " +
                "form-action 'self'";
        }

        await _next(context);
    }
}
