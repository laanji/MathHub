namespace MathHub.Api.Middleware;

// Same-origin browser API, with a narrowly scoped Vite development exception.
public sealed class SiteSecurityMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() => {
            var h = context.Response.Headers;
            h["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; style-src-elem 'self'; style-src-attr 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            if (context.Request.IsHttps && !environment.IsDevelopment()) h["Strict-Transport-Security"] = "max-age=31536000";
            if (context.Request.Path.StartsWithSegments("/api")) h.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        var path = context.Request.Path.Value ?? "/";
        var name = Path.GetFileName(path);
        if (path.Split('/').Any(x => x.StartsWith('.')) || name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) ||
            new[] { ".dump", ".sql", ".log", ".map", ".cs", ".csproj", ".ps1", ".cmd" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        { context.Response.StatusCode = StatusCodes.Status404NotFound; return; }
        if (!environment.IsDevelopment() && !context.Request.IsHttps)
        { context.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
        if (!environment.IsDevelopment() && HttpMethods.IsPost(context.Request.Method) &&
            (path.StartsWith("/api/billing/", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/payment", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/wallet", StringComparison.OrdinalIgnoreCase)))
        { context.Response.StatusCode = 503; await context.Response.WriteAsJsonAsync(new { detail = "Оплата тимчасово недоступна.", code = "payment.unavailable" }); return; }
        if (context.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method))
        {
            var origin = context.Request.Headers.Origin.ToString();
            var same = $"{context.Request.Scheme}://{context.Request.Host}";
            var vite = environment.IsDevelopment() && origin is "http://localhost:5173" or "http://127.0.0.1:5173";
            if ((origin.Length > 0 && origin != same && !vite) || (origin.Length == 0 && context.Request.Headers["Sec-Fetch-Site"] == "cross-site"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { detail = "Джерело запиту не дозволене.", code = "origin.invalid" }); return;
            }
        }
        await next(context);
    }
}
