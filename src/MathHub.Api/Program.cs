using MathHub.Infrastructure.Integration;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.FileProviders;
using MathHub.Api.Endpoints;
using MathHub.Api.Middleware;
using MathHub.Infrastructure.Assessment;
using MathHub.Infrastructure.Billing;
using MathHub.Infrastructure.Groups;
using MathHub.Infrastructure.Persistence;
using MathHub.Infrastructure.Security;
using MathHub.Modules.Assessment.Application;
using MathHub.Modules.Assessment.Domain;
using MathHub.Modules.Billing.Application;
using MathHub.Modules.Groups.Application;
using MathHub.Modules.Identity.Application;
using MathHub.SharedKernel.Application;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => { o.AddServerHeader = false; o.Limits.MaxRequestBodySize = 16 * 1024 * 1024; });
var root = new DirectoryInfo(builder.Environment.ContentRootPath);
while (root.Parent is not null && !File.Exists(Path.Combine(root.FullName, "MathHub.sln"))) root = root.Parent;
builder.Configuration.AddJsonFile(Path.Combine(root.FullName, ".local", "appsettings.local.json"), optional: true, reloadOnChange: false).AddJsonFile(Path.Combine(root.FullName, ".local", "mailsettings.local.json"), optional: true, reloadOnChange: false).AddEnvironmentVariables();
var mailSettings=builder.Configuration.GetSection("Mail").Get<MailSettings>() ?? new MailSettings();
mailSettings.Validate(builder.Environment.IsDevelopment());
if(args.Length==2 && args[0]=="--mail-check")
{
    try
    {
        if(mailSettings.Mode!="Smtp") throw new InvalidOperationException("Configure SMTP first.");
        await new SmtpDelivery(mailSettings).SendAsync(Guid.NewGuid(),args[1],"MathHub: перевірка пошти","SMTP налаштовано. MathHub може надсилати підтвердження реєстрації та відновлення пароля.",CancellationToken.None);
        Console.WriteLine("SMTP accepted the test message. Check the recipient inbox.");
    }
    catch(Exception){Console.Error.WriteLine("SMTP check failed. Verify app password, TLS and network; credentials were not logged.");Environment.ExitCode=1;}
    return;
}
builder.Services.AddSingleton(mailSettings);
builder.Services.AddScoped<MailDelivery>();builder.Services.AddScoped<ISmtpDelivery,SmtpDelivery>();
builder.Services.AddScoped<CohortSettingsService>();
builder.Services.AddScoped<SchoolSettingsService>();
builder.Services.AddScoped<CommunityService>();
builder.Services.AddScoped<ModuleService>();
builder.Services.AddScoped<CourseCatalogService>();
builder.Services.AddScoped<IndividualLessonService>();
builder.Services.AddScoped<GroupTransferService>();
var connection = builder.Configuration.GetConnectionString("MathHub") ?? throw new InvalidOperationException("Run scripts/Initialize-Local.ps1 first: PostgreSQL connection is missing.");
// Bound each API instance so multiple local instances cannot exhaust PostgreSQL.
var poolLimit = builder.Configuration.GetValue<int?>("Database:MaxPoolSize") ?? 32;
if (poolLimit is < 1 or > 80) throw new InvalidOperationException("Database:MaxPoolSize must be between 1 and 80.");
var connectionOptions = new Npgsql.NpgsqlConnectionStringBuilder(connection);
connectionOptions.MaxPoolSize = Math.Min(connectionOptions.MaxPoolSize, poolLimit);
connection = connectionOptions.ConnectionString;
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? throw new InvalidOperationException("JWT settings are missing.");
if (Encoding.UTF8.GetByteCount(jwt.Key) < 32) throw new InvalidOperationException("JWT key must contain at least 32 bytes.");
builder.Services.AddSingleton(jwt);
builder.Services.AddDbContext<MathHubDbContext>(o => o.UseNpgsql(connection));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow);
builder.Services.AddProblemDetails(); builder.Services.AddExceptionHandler<BusinessRuleExceptionHandler>();
builder.Services.AddSingleton<IClock, SystemClock>(); builder.Services.AddSingleton<IScoringEngine, EloScoringEngine>();
builder.Services.AddSingleton(new LocalMailStore(Path.Combine(LocalStorage.Root(builder.Environment, builder.Configuration), "mail")));
builder.Services.AddScoped<IIdentityService, IdentityService>(); builder.Services.AddScoped<AssessmentService>(); builder.Services.AddScoped<IAssessmentService>(s=>s.GetRequiredService<AssessmentService>());
builder.Services.AddScoped<EfGroupRepository>(); builder.Services.AddScoped<IGroupRepository>(s => s.GetRequiredService<EfGroupRepository>());
builder.Services.AddScoped<IGroupMatchingStrategy, DeltaMatchingStrategy>(); builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
builder.Services.AddSingleton<IPaymentGateway, MockPaymentGateway>(); builder.Services.AddScoped<ScorePreviewService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new() { ValidateIssuer = true, ValidIssuer = jwt.Issuer, ValidateAudience = true, ValidAudience = jwt.Audience, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30), RoleClaimType = "role", NameClaimType = "sub", ValidAlgorithms = [SecurityAlgorithms.HmacSha256] };
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue("sid"), out var sid) || !Guid.TryParse(context.Principal?.FindFirstValue("sub"), out var uid)) { context.Fail("Invalid session."); return; }
        var db = context.HttpContext.RequestServices.GetRequiredService<MathHubDbContext>(); var now = DateTimeOffset.UtcNow;
        var active = await (from session in db.AuthSessions
                            join account in db.Accounts on session.UserId equals account.Id
                            where session.Id == sid && session.UserId == uid && !session.Revoked && session.ExpiresAt > now && account.IsActive
                            select session.Id).AnyAsync(context.HttpContext.RequestAborted);
        if (!active) context.Fail("Session revoked.");
    }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options => {
    options.RejectionStatusCode = 429;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => !context.Request.Path.StartsWithSegments("/api")
        ? RateLimitPartition.GetNoLimiter("static")
        : RateLimitPartition.GetTokenBucketLimiter(context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new TokenBucketRateLimiterOptions { TokenLimit = 300, TokensPerPeriod = 300, ReplenishmentPeriod = TimeSpan.FromMinutes(1), AutoReplenishment = true, QueueLimit = 0 }));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new() { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, ct) => {
        context.HttpContext.Response.Headers.RetryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture) : "60";
        await context.HttpContext.Response.WriteAsJsonAsync(new { detail = "Забагато запитів. Зачекайте хвилину та спробуйте знову.", code = "rate.limit" }, ct);
    };
});
builder.Services.AddScoped<IntegrationService>();
builder.Services.AddScoped<LearningService>();
builder.Services.AddScoped<PlatformService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddHostedService<MailOutboxWorker>();
builder.Services.AddHostedService<BackupWorker>();
builder.Logging.AddJsonConsole();
var app = builder.Build();
app.UseMiddleware<SiteSecurityMiddleware>();
app.UseExceptionHandler(); app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
var webPath = Path.Combine(root.FullName, "src", "MathHub.Web", "dist");
if (Directory.Exists(webPath))
{
    var files = new PhysicalFileProvider(webPath);
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}
app.MapGet("/health", async (MathHubDbContext db, CancellationToken ct) => await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "healthy", database = "PostgreSQL" }) : Results.StatusCode(503));
app.MapSchool(); app.MapCoreCompletion(); app.MapAssessmentPreview(); app.MapMvp(); app.MapCatalog(); app.MapIntegration(); app.MapSitePages(webPath);
app.MapGet("/api/config", () => new { developmentMailbox = app.Environment.IsDevelopment() && mailSettings.Mode == "File", paymentsMode = "mock" });
if (app.Environment.IsDevelopment() && mailSettings.Mode == "File") app.MapDevelopmentMailbox();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MathHubDbContext>(); await db.Database.MigrateAsync(); await SeedData.InitializeAsync(db); await SchoolSettingsService.Initialize(db);
    var adminEmail = builder.Configuration["Development:AdminEmail"]; var adminPassword = builder.Configuration["Development:AdminPassword"];
    if (app.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword) && !await db.Accounts.AnyAsync(u => u.Email == adminEmail))
    { db.Accounts.Add(new AccountRow { Email = adminEmail, DisplayName = "Адміністратор MathHub", PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword, 11), Role = "Administrator", BirthDate = new DateOnly(2000, 1, 1), IsActive = true }); await db.SaveChangesAsync(); }
}
app.Run();
public partial class Program;
