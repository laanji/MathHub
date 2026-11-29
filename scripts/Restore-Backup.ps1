param([Parameter(Mandatory=$true)][string]$BackupFile)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$backup=(Resolve-Path -LiteralPath $BackupFile).Path
if([IO.Path]::GetExtension($backup) -ne '.dump'){throw 'Select a MathHub .dump backup.'}
$config=Get-Content -Raw -LiteralPath (Join-Path $projectRoot '.local/appsettings.local.json') | ConvertFrom-Json
$bin=Join-Path $projectRoot '.local/postgresql/pgsql/bin'
$target='mathhub_restore_'+(Get-Date -Format 'yyyyMMdd_HHmmss')
$priorPassword=$env:PGPASSWORD
try {
    $env:PGPASSWORD=$config.Development.BootstrapPassword
    & (Join-Path $bin 'createdb.exe') -h 127.0.0.1 -p 55432 -U postgres -O mathhub $target
    if($LASTEXITCODE -ne 0){throw 'Cannot create the isolated restore database.'}
    $env:PGPASSWORD=$config.Development.DatabasePassword
    & (Join-Path $bin 'pg_restore.exe') -h 127.0.0.1 -p 55432 -U mathhub -d $target --no-owner --exit-on-error $backup
    if($LASTEXITCODE -ne 0){throw 'Restore failed; original database was not changed.'}
    & (Join-Path $bin 'psql.exe') -h 127.0.0.1 -p 55432 -U mathhub -d $target -c 'SELECT COUNT(*) AS saved_users FROM identity.users;'
    if($LASTEXITCODE -ne 0){throw 'Restored database verification failed.'}
    Write-Host "Restored successfully into $target. The active mathhub database has not been changed."
} finally {$env:PGPASSWORD=$priorPassword}
