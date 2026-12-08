param([switch]$Apply)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
if(!(Test-Path -LiteralPath (Join-Path $projectRoot 'MathHub.sln'))){throw 'MathHub checkout not found.'}
$cfg=Get-Content -Raw -LiteralPath (Join-Path $projectRoot '.local/appsettings.local.json') | ConvertFrom-Json
if($cfg.ConnectionStrings.MathHub -notmatch '(^|;)Host=127\.0\.0\.1(;|$)' -or $cfg.ConnectionStrings.MathHub -notmatch '(^|;)Port=55432(;|$)' -or $cfg.ConnectionStrings.MathHub -notmatch '(^|;)Database=mathhub(;|$)'){throw 'Only the configured local MathHub database is supported.'}
$bin=Join-Path $projectRoot '.local/postgresql/pgsql/bin'
$priorPassword=$env:PGPASSWORD;$priorEncoding=$env:PGCLIENTENCODING;$priorOutputEncoding=$OutputEncoding
try{
 $env:PGPASSWORD=$cfg.Development.DatabasePassword;$env:PGCLIENTENCODING='UTF8';$OutputEncoding=New-Object System.Text.UTF8Encoding($false)
 $pgArgs=@('-X','-q','-A','-t','-h','127.0.0.1','-p','55432','-U','mathhub','-d','mathhub','-v','ON_ERROR_STOP=1')
 $sql=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'sql/clean-integration-fixtures.sql'))
 $preview=$sql | & (Join-Path $bin 'psql.exe') @pgArgs -v 'apply=false'
 if($LASTEXITCODE -ne 0){throw 'Cleanup preview failed; nothing deleted.'}
 Write-Output ('Validated legacy fixtures: '+$preview)
 if(!$Apply){Write-Output 'Preview only. -Apply first creates and verifies a private backup.';return}
 $backupRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot '.local/backups'))
 $folder=[IO.Path]::GetFullPath((Join-Path $backupRoot ('fixture-cleanup-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8))))
 if(!$folder.StartsWith($backupRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected backup location.'}
 New-Item -ItemType Directory -Force -Path $folder | Out-Null
 $dump=Join-Path $folder 'mathhub-before-fixture-cleanup.dump'
 & (Join-Path $bin 'pg_dump.exe') -h 127.0.0.1 -p 55432 -U mathhub -d mathhub -Fc -f $dump
 if($LASTEXITCODE -ne 0){throw 'Backup failed; nothing deleted.'}
 & (Join-Path $bin 'pg_restore.exe') --list $dump *> $null
 if($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $dump).Length -eq 0){throw 'Backup verification failed; nothing deleted.'}
 $result=$sql | & (Join-Path $bin 'psql.exe') @pgArgs -v 'apply=true'
 if($LASTEXITCODE -ne 0){throw 'Cleanup transaction rolled back; backup retained.'}
 @{completedAt=[DateTimeOffset]::UtcNow.ToString('o');counts=($result|ConvertFrom-Json);backupSha256=(Get-FileHash -LiteralPath $dump -Algorithm SHA256).Hash;backupBytes=(Get-Item -LiteralPath $dump).Length} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $folder 'result.json') -Encoding UTF8
 Write-Output ('Cleanup complete: '+$result)
 Write-Output ('Verified private backup: '+$folder)
}finally{$env:PGPASSWORD=$priorPassword;$env:PGCLIENTENCODING=$priorEncoding;$OutputEncoding=$priorOutputEncoding}
