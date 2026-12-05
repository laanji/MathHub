using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
namespace MathHub.Api.Endpoints;

public sealed record SitePage(string Title, string Description, bool Indexable);
public static class SitePageEndpoints
{
    public static void MapSitePages(this WebApplication app, string webPath)
    {
        using var resource = typeof(SitePageEndpoints).Assembly.GetManifestResourceStream("MathHub.PageMetadata.json")!;
        var pages = JsonSerializer.Deserialize<Dictionary<string, SitePage>>(resource, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var configured = app.Configuration["Site:PublicOrigin"]?.TrimEnd('/');
        if (!string.IsNullOrEmpty(configured) && (!Uri.TryCreate(configured, UriKind.Absolute, out var address) || address.Scheme != "https" || address.AbsolutePath != "/" || address.Query != "" || address.Fragment != "" || address.UserInfo != "")) throw new InvalidOperationException("Site:PublicOrigin must be an HTTPS origin without a path, query or credentials.");
        var indexPublic = app.Environment.IsProduction() && !string.IsNullOrEmpty(configured);
        string Origin(HttpContext context) => configured ?? $"{context.Request.Scheme}://{context.Request.Host}";
        async Task<IResult> Html(HttpContext context, string path, int status = 200)
        {
            if (!File.Exists(Path.Combine(webPath, "index.html"))) return Results.StatusCode(503);
            var known = pages.TryGetValue(path, out var page);
            page ??= new SitePage("Сторінку не знайдено | MathHub", "Перевірте адресу або поверніться на головну MathHub.", false);
            if (known && context.Request.Path.Value != path) return Results.Redirect(path + context.Request.QueryString, permanent: true, preserveMethod: true);
            var origin = Origin(context); var robots = indexPublic && page.Indexable ? "index,follow" : "noindex,nofollow";
            var title = page.Title;
            if (path == "/access" && context.Request.Query["purpose"] == "Verify") title = "Підтвердження email | MathHub";
            if (path == "/access" && context.Request.Query["purpose"] == "Invite") title = "Запрошення до MathHub | MathHub";
            var html = await File.ReadAllTextAsync(Path.Combine(webPath,"index.html"), context.RequestAborted);
            html = Regex.Replace(html, "<title>.*?</title>", "<title>" + WebUtility.HtmlEncode(title) + "</title>", RegexOptions.Singleline);
            html = Regex.Replace(html, "<meta\\s+name=\"description\"\\s+content=\"[^\"]*\"\\s*/?>", "<meta name=\"description\" content=\"" + WebUtility.HtmlEncode(page.Description) + "\" />", RegexOptions.Singleline);
            var canonical = origin + path;
            html = html.Replace("</head>", $"<link rel=\"canonical\" href=\"{WebUtility.HtmlEncode(canonical)}\" /><meta name=\"robots\" content=\"{robots}\" /><meta name=\"mathhub:origin\" content=\"{WebUtility.HtmlEncode(origin)}\" /><meta name=\"mathhub:public-indexing\" content=\"{indexPublic.ToString().ToLowerInvariant()}\" /></head>");
            context.Response.Headers["Link"] = $"<{canonical}>; rel=\"canonical\"";
            context.Response.Headers["X-Robots-Tag"] = robots;
            context.Response.Headers.CacheControl = page.Indexable ? "no-cache" : "no-store";
            if (HttpMethods.IsHead(context.Request.Method)) { context.Response.StatusCode=status; context.Response.ContentType="text/html; charset=utf-8"; return Results.Empty; }
            return Results.Content(html, "text/html; charset=utf-8", statusCode: status);
        }
        foreach (var path in pages.Keys)
        {
            var route = path;
            app.MapMethods(route, ["GET","HEAD"], (Func<HttpContext, Task<IResult>>)(c => Html(c, route)));
        }
        app.MapGet("/index.html", () => Results.Redirect("/", permanent:true, preserveMethod:true));
        app.MapGet("/robots.txt", (HttpContext c) => Results.Text(indexPublic ? "User-agent: *\nAllow: /\nDisallow: /api/\nDisallow: /access\nDisallow: /login\nDisallow: /register\nSitemap: " + Origin(c) + "/sitemap.xml\n" : "User-agent: *\nDisallow: /\n", "text/plain"));
        app.MapGet("/sitemap.xml", (HttpContext c) => {
            if (!indexPublic) return Results.NotFound();
            XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";
            var xml = new XDocument(new XElement(ns+"urlset", pages.Where(x=>x.Value.Indexable).Select(x=>new XElement(ns+"url",new XElement(ns+"loc",Origin(c)+x.Key)))));
            return Results.Content(xml.ToString(), "application/xml; charset=utf-8");
        });
        app.MapFallback((Func<HttpContext, Task<IResult>>)(c => c.Request.Path.StartsWithSegments("/api") ? Task.FromResult<IResult>(Results.NotFound()) : Html(c,c.Request.Path.Value ?? "/",404)));
    }
}
