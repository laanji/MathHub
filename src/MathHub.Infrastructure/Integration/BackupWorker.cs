using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace MathHub.Infrastructure.Integration;
public sealed class BackupWorker(IConfiguration config, IHostEnvironment env, ILogger<BackupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!env.IsDevelopment()) return;
        var root = new DirectoryInfo(env.ContentRootPath); while(root.Parent != null && !File.Exists(Path.Combine(root.FullName,"MathHub.sln"))) root=root.Parent;
        var local=Path.Combine(root.FullName,".local"); var bin=Path.Combine(local,"postgresql","pgsql","bin","pg_dump.exe");
        if (!File.Exists(bin)) return;
        var directory=Path.Combine(LocalStorage.Root(env,config),"backups"); Directory.CreateDirectory(directory);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do {
            try {
                var files=new DirectoryInfo(directory).GetFiles("mathhub-*.dump").OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
                if(files.Length==0 || files[0].LastWriteTimeUtc<DateTime.UtcNow.AddHours(-23)) {
                    var db=new NpgsqlConnectionStringBuilder(config.GetConnectionString("MathHub"));
                    var target=Path.Combine(directory,$"mathhub-{DateTime.UtcNow:yyyyMMdd-HHmmss}.dump");
                    var start=new ProcessStartInfo(bin){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
                    foreach(var arg in new[]{"-h",db.Host!,"-p",db.Port.ToString(),"-U",db.Username!,"-d",db.Database!,"-Fc","-f",target+".partial"}) start.ArgumentList.Add(arg);
                    start.Environment["PGPASSWORD"]=db.Password;
                    using var process=Process.Start(start) ?? throw new InvalidOperationException();
                    var stderr=process.StandardError.ReadToEndAsync(ct);var stdout=process.StandardOutput.ReadToEndAsync(ct);
                    await process.WaitForExitAsync(ct);await stderr;await stdout;
                    if(process.ExitCode!=0) throw new InvalidOperationException();
                    File.Move(target+".partial",target);
                    // Only successful backups older than 8 days are pruned, after a fresh backup exists.
                    foreach(var file in files.Where(f=>f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-8))) file.Delete();
                    log.LogInformation("Local database backup completed.");
                }
            } catch(OperationCanceledException) when(ct.IsCancellationRequested){break;}
            catch(Exception){log.LogWarning("Database backup failed; retry scheduled. Check local PostgreSQL availability.");}
        } while(await timer.WaitForNextTickAsync(ct));
    }
}
