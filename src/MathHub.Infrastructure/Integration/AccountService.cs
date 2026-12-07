using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using MathHub.Infrastructure.Persistence;
using MathHub.Infrastructure.Security;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Infrastructure.Integration;
public sealed class AccountService(MathHubDbContext db, IntegrationService rules, IHostEnvironment env, IConfiguration config, MailDelivery mail)
{
    public static void Password(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length < 8 || Encoding.UTF8.GetByteCount(value) > 72) throw Error("Пароль: щонайменше 8 символів, не більше 72 байтів.");
    }
    public string MailDirectory
    {
        get => Path.Combine(LocalStorage.Root(env, config), "mail");
    }
    public async Task Issue(Guid userId, string purpose, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var user = await rules.LockUser(userId, ct);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        foreach (var old in await db.AccountTokens.Where(x => x.UserId == userId && x.Purpose == purpose && !x.Used).ToListAsync(ct)) old.Used = true;
        var row = new AccountTokenRow { UserId = userId, Purpose = purpose, TokenHash = IdentityService.Hash(token), ExpiresAt = rules.Now.AddHours(1) }; db.AccountTokens.Add(row); await db.SaveChangesAsync(ct);
        var origin = config["Site:PublicOrigin"]?.TrimEnd('/') ?? "https://localhost:5081";
        var link = $"{origin}/access?token={token}&purpose={Uri.EscapeDataString(purpose)}";
        await db.MailOutbox.Where(x=>x.UserId==userId && x.Purpose==purpose && x.SentAt==null && !x.Cancelled)
            .ExecuteUpdateAsync(x=>x.SetProperty(m=>m.Cancelled,true).SetProperty(m=>m.Body,""),ct);
        var subject=purpose switch { "Verify"=>"MathHub: підтвердіть реєстрацію", "Reset"=>"MathHub: відновлення пароля", _=>"MathHub: запрошення до школи" };
        await mail.QueueAsync(row.Id,userId,purpose,user.Email,subject,
            $"{subject}\n\nВідкрийте посилання: {link}\n\nПосилання одноразове, діє 1 годину. Якщо ви не робили цей запит, проігноруйте лист.",
            $"action-{row.Id:N}.json",new { to=user.Email,purpose,link,createdAt=rules.Now,expiresAt=row.ExpiresAt },row.ExpiresAt,ct);
        if(tx is not null) await tx.CommitAsync(ct);
    }
    public async Task RequestReset(string email, CancellationToken ct)
    {
        var user = await db.Accounts.SingleOrDefaultAsync(x => x.Email == (email ?? "").Trim().ToLowerInvariant() && x.IsActive, ct);
        if (user != null) await Issue(user.Id, "Reset", ct);
    }
    public async Task Consume(string token, string? password, CancellationToken ct)
    {
        var hash = IdentityService.Hash(token ?? "");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Match token issuance lock order: account first, token second.
        var owner = await db.AccountTokens.AsNoTracking().Where(x => x.TokenHash == hash).Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(ct);
        if (owner is null) throw Error("Некоректне посилання. Відкрийте найновіший лист або запитайте нове посилання.");
        var user = await rules.LockUser(owner.Value, ct);
        var row = await db.AccountTokens.FromSqlInterpolated($"SELECT * FROM identity.account_tokens WHERE token_hash={hash} FOR UPDATE").SingleAsync(ct);
        // Reopening a completed email verification is harmless; reset/invite stay one-use.
        if (row.Used && row.Purpose == "Verify" && user.EmailConfirmed) return;
        if (row.Used) throw Error("Це посилання вже використане або замінене новим. Увійдіть зі встановленим паролем або запитайте нове посилання.");
        if (row.ExpiresAt <= rules.Now) throw Error("Строк дії посилання минув (1 година). Запитайте нове посилання нижче та відкрийте найновіший лист.");

        if (row.Purpose != "Verify")
        {
            Password(password ?? ""); user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password!, 11); user.FailedLogins = 0; user.LockedUntil = null;
            await db.AuthSessions.Where(x => x.UserId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Revoked, true), ct);
        }
        user.EmailConfirmed = true; row.Used = true;
        rules.Audit(user.Id, "account." + row.Purpose.ToLowerInvariant(), user.Id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task ChangePassword(Guid actor, string current, string next, CancellationToken ct)
    {
        Password(next); await using var tx = await db.Database.BeginTransactionAsync(ct); var user = await rules.LockUser(actor, ct);
        if (string.IsNullOrEmpty(current) || Encoding.UTF8.GetByteCount(current) > 72 || !BCrypt.Net.BCrypt.Verify(current, user.PasswordHash)) throw Error("Поточний пароль неправильний.");
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(next, 11);
        await db.AuthSessions.Where(x => x.UserId == actor).ExecuteUpdateAsync(s => s.SetProperty(x => x.Revoked, true), ct);
        rules.Audit(actor, "account.password", actor); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task Invite(Guid actor, string email, string name, string subject, Guid? profileId, string role, CancellationToken ct)
    {
        email = (email ?? "").Trim().ToLowerInvariant(); name = Text(name, 100, "ПІБ");
        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email || email.Length > 254 || role is not ("Teacher" or "Support")) throw Error("Вкажіть коректні email і роль.");
        if (await db.Accounts.AnyAsync(x => x.Email == email, ct)) throw Error("Email уже використовується.");
        var u = new AccountRow { Email = email, DisplayName = name, Role = role, BirthDate = new DateOnly(2000, 1, 1), IsActive = true, EmailConfirmed = false, PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)), 11) };
        db.Accounts.Add(u);
        if (role == "Teacher")
        {
            var t = profileId.HasValue ? await db.Teachers.SingleOrDefaultAsync(x => x.Id == profileId && x.UserId == null, ct) ?? throw Error("Профіль уже має акаунт або не існує.") : new TeacherRow { DisplayName = name, Subject = Text(subject, 100, "Спеціалізація"), Verified = false };
            t.UserId = u.Id; if (!profileId.HasValue) db.Teachers.Add(t);
        }
        rules.Audit(actor, "account.invite", u.Id); await db.SaveChangesAsync(ct); await Issue(u.Id, "Invite", ct);
    }
}
