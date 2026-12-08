param([switch]$NoBrowser)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Resolve-DotNet.ps1')
$projectRoot=Split-Path $PSScriptRoot -Parent
$localRoot=Join-Path $projectRoot '.local'
function Wait-Api {
    for($attempt=0;$attempt -lt 60;$attempt++) {
        try { $health=Invoke-RestMethod 'https://localhost:5081/health' -TimeoutSec 2; if($health.database -eq 'PostgreSQL'){return} } catch {}
        Start-Sleep -Milliseconds 300
    }
    throw 'MathHub API did not become ready. Check .local/api.error.log and .local/api.log.'
}
$recordPath=Join-Path $localRoot 'server.json'
if(Test-Path $recordPath) {
    $record=Get-Content -Raw -LiteralPath $recordPath | ConvertFrom-Json
    $existing=Get-Process -Id $record.ProcessId -ErrorAction SilentlyContinue
    if($existing -and $existing.StartTime.ToUniversalTime().Ticks -eq $record.StartTicks) {
        Wait-Api
        if(!$NoBrowser){Start-Process 'https://localhost:5081'}
        Write-Host 'MathHub is already running: https://localhost:5081'
        return
    }
}
# Do not stop unrelated applications or wait for a dead API after bind failure.
$listeners=@(Get-NetTCPConnection -LocalPort 5081 -State Listen -ErrorAction SilentlyContinue)
if($listeners.Count){
    $ownerIds=($listeners | Select-Object -ExpandProperty OwningProcess -Unique) -join ', '
    throw ("Port 5081 is already in use by process(es) $ownerIds. Stop that application or free the port before starting MathHub. No unrelated process was stopped.")
}
& $dotnet dev-certs https --check --trust *> $null
if($LASTEXITCODE -ne 0) {
    Write-Host 'Setting up the local ASP.NET HTTPS certificate. Confirm the Windows trust dialog if shown.'
    & $dotnet dev-certs https --trust
    if($LASTEXITCODE -ne 0){throw 'HTTPS certificate setup failed. Run: dotnet dev-certs https --trust'}
}
& (Join-Path $PSScriptRoot 'Initialize-Local.ps1')
Push-Location $projectRoot
try {
    Write-Host 'Building MathHub...'
    & $dotnet build MathHub.sln --configuration Release --nologo -v quiet -m:1
    if($LASTEXITCODE -ne 0){throw 'Backend build failed.'}
    Push-Location (Join-Path $projectRoot 'src/MathHub.Web')
    try {
        $npm=(Get-Command npm.cmd -ErrorAction Stop).Source
        & $npm ci --no-fund --no-audit
        if($LASTEXITCODE -ne 0){throw 'npm ci failed.'}
        & $npm run build
        if($LASTEXITCODE -ne 0){throw 'Frontend build failed.'}
    } finally {Pop-Location}
} finally {Pop-Location}
$apiDll=Join-Path $projectRoot 'src/MathHub.Api/bin/Release/net10.0/MathHub.Api.dll'
$contentRoot=Join-Path $projectRoot 'src/MathHub.Api'
$previousEnvironment=$env:ASPNETCORE_ENVIRONMENT
try {
    $env:ASPNETCORE_ENVIRONMENT='Development'
    $server=Start-Process -FilePath $dotnet -ArgumentList @("`"$apiDll`"",'--urls','https://localhost:5081','--contentRoot',"`"$contentRoot`"") -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $localRoot 'api.log') -RedirectStandardError (Join-Path $localRoot 'api.error.log')
    @{ProcessId=$server.Id;StartTicks=$server.StartTime.ToUniversalTime().Ticks} | ConvertTo-Json | Set-Content -LiteralPath $recordPath -Encoding utf8
} finally {$env:ASPNETCORE_ENVIRONMENT=$previousEnvironment}
Wait-Api
if(!$NoBrowser){Start-Process 'https://localhost:5081'}
Write-Host 'MathHub is ready: https://localhost:5081'
Write-Host 'To stop: run Stop-MathHub.cmd. Accounts and results stay in .local/data.'
