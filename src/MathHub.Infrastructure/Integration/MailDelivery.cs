using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using MailKit.Security;
using MimeKit;
using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace MathHub.Infrastructure.Integration;

public sealed class MailSettings
{
    public string Mode { get; set; } = "File";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromEmail { get; set; } = "";
    public string FromName { get; set; } = "MathHub";
    public string Security { get; set; } = "StartTls";
    public bool AllowInsecureLocal { get; set; }
    public void Validate(bool development)
    {
        if(Mode == "File") return;
        var loopback = IPAddress.TryParse(Host,out var ip) && IPAddress.IsLoopback(ip);
        if(Mode != "Smtp" || string.IsNullOrWhiteSpace(Host) || Port is < 1 or > 65535
            || !MailboxAddress.TryParse(FromEmail,out _) || FromName.Any(char.IsControl)
            || Security is not ("StartTls" or "SslOnConnect" or "None")
            || Security == "None" && !(development && loopback && AllowInsecureLocal)
            || !loopback && (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password)))
            throw new InvalidOperationException("Mail configuration is invalid. Run Configure-Mail.cmd; external SMTP requires TLS and credentials.");
    }
}

public interface ISmtpDelivery
{
    Task SendAsync(Guid id,string recipient,string subject,string body,CancellationToken ct);
}

public sealed class SmtpDelivery(MailSettings settings) : ISmtpDelivery
{
    public async Task SendAsync(Guid id,string recipient,string subject,string body,CancellationToken ct)
    {
        using var message=new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName,settings.FromEmail));
        message.To.Add(MailboxAddress.Parse(recipient));message.Subject=subject;
        message.MessageId=$"{id:N}@mathhub.local";
        message.Body=new TextPart("plain"){Text=body};
        using var smtp=new MailKit.Net.Smtp.SmtpClient { Timeout=15000 };
        var security=settings.Security switch {"StartTls"=>SecureSocketOptions.StartTls,"SslOnConnect"=>SecureSocketOptions.SslOnConnect,_=>SecureSocketOptions.None};
        await smtp.ConnectAsync(settings.Host,settings.Port,security,ct);
        if(!string.IsNullOrWhiteSpace(settings.UserName)) await smtp.AuthenticateAsync(settings.UserName,settings.Password,ct);
        await smtp.SendAsync(new MailKit.Net.Smtp.SmtpSendRequest(message),ct);await smtp.DisconnectAsync(true,ct);
    }
}

public sealed class MailDelivery(MathHubDbContext db,MailSettings settings,IHostEnvironment env,IConfiguration config)
{
    public bool UsesSmtp => settings.Mode == "Smtp";
    public async Task QueueAsync(Guid id,Guid? user,string purpose,string recipient,string subject,string body,
        string localFile,object localPayload,DateTimeOffset? expiresAt,CancellationToken ct)
    {
        if(!UsesSmtp)
        {
            var directory=Path.Combine(LocalStorage.Root(env,config),"mail");Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory,localFile),JsonSerializer.Serialize(localPayload,new JsonSerializerOptions {WriteIndented=true,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping}),ct);
            return;
        }
        if(!db.MailOutbox.Local.Any(x=>x.Id==id) && !await db.MailOutbox.AnyAsync(x=>x.Id==id,ct))
            db.MailOutbox.Add(new MailOutboxRow {Id=id,UserId=user,Purpose=purpose,Recipient=recipient,Subject=subject,Body=body,CreatedAt=DateTimeOffset.UtcNow,NextAttemptAt=DateTimeOffset.UtcNow,ExpiresAt=expiresAt});
        await db.SaveChangesAsync(ct);
    }
}
