param([switch]$Apply, [string]$Email = '')
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
if (!(Test-Path -LiteralPath (Join-Path $projectRoot 'MathHub.sln'))) { throw 'MathHub checkout not found.' }
$localRoot = Join-Path $projectRoot '.local'
$config = Get-Content -Raw -LiteralPath (Join-Path $localRoot 'appsettings.local.json') | ConvertFrom-Json
$connection = $config.ConnectionStrings.MathHub
if ($connection -notmatch '(^|;)Host=127\.0\.0\.1(;|$)' -or $connection -notmatch '(^|;)Port=55432(;|$)' -or $connection -notmatch '(^|;)Database=mathhub(;|$)') { throw 'Only the local MathHub database is supported.' }
$admin = $config.Development.AdminEmail
if ([string]::IsNullOrWhiteSpace($admin)) { throw 'Bootstrap administrator configuration missing.' }
if ($Email -and $Email.Trim().ToLowerInvariant() -eq $admin.ToLowerInvariant()) { throw 'The bootstrap administrator is protected.' }
$bin = Join-Path $localRoot 'postgresql/pgsql/bin'
$psql = Join-Path $bin 'psql.exe'
$pgArgs = @('-X','-q','-A','-t','-h','127.0.0.1','-p','55432','-U','mathhub','-d','mathhub','-v','ON_ERROR_STOP=1','-v',"admin_email=$admin",'-v',"email_filter=$($Email.Trim())")
$priorPassword = $env:PGPASSWORD
$priorEncoding = $env:PGCLIENTENCODING
try {
  $env:PGPASSWORD = $config.Development.DatabasePassword
  $env:PGCLIENTENCODING = 'UTF8'
  $adminCount = 'SELECT count(*) FROM identity.users WHERE lower(email)=lower(:''admin_email'') AND role=''Administrator'';' | & $psql @pgArgs
  if ($LASTEXITCODE -ne 0 -or "$adminCount".Trim() -ne '1') { throw 'Expected exactly one bootstrap administrator.' }
  $emails = @('SELECT email FROM identity.users WHERE lower(email)<>lower(:''admin_email'') AND (:''email_filter''='''' OR lower(email)=lower(:''email_filter''));' | & $psql @pgArgs)
  if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect accounts.' }
  $emails = @($emails | Where-Object { ![string]::IsNullOrWhiteSpace($_) })
  $userIds = @('SELECT id::text FROM identity.users WHERE lower(email)<>lower(:''admin_email'') AND (:''email_filter''='''' OR lower(email)=lower(:''email_filter''));' | & $psql @pgArgs)
  if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect account identifiers.' }
  Write-Host "Registered accounts selected: $($emails.Count). Bootstrap administrator is preserved."
  if (!$Apply) { Write-Host 'Preview only. Use -Apply to back up and remove these accounts and their personal records.'; return }
  if (!$emails.Count) { Write-Host 'No matching registered accounts. Nothing changed.'; return }
  $backupRoot = [IO.Path]::GetFullPath((Join-Path $localRoot 'backups'))
  $backupDir = [IO.Path]::GetFullPath((Join-Path $backupRoot ('account-reset-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))))
  if (!$backupDir.StartsWith($backupRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe backup path.' }
  [IO.Directory]::CreateDirectory($backupDir) | Out-Null
  $dump = Join-Path $backupDir 'mathhub-before-reset.dump'
  & (Join-Path $bin 'pg_dump.exe') -h 127.0.0.1 -p 55432 -U mathhub -d mathhub --format=custom --file=$dump
  if ($LASTEXITCODE -ne 0) { throw 'Backup failed; no account was deleted.' }
  & (Join-Path $bin 'pg_restore.exe') --list $dump *> $null
  if ($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $dump).Length -eq 0) { throw 'Backup validation failed; no account was deleted.' }
  $mailRoot = [IO.Path]::GetFullPath((Join-Path $localRoot 'mail'))
  $mailBackup = Join-Path $backupDir 'mail'
  [IO.Directory]::CreateDirectory($mailBackup) | Out-Null
  $mailFiles = @()
  if (Test-Path -LiteralPath $mailRoot) {
    foreach ($file in Get-ChildItem -LiteralPath $mailRoot -File -Filter '*.json') {
      try { $message = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json } catch { continue }
      if (($emails -contains $message.to) -or ($emails -contains $message.recipient) -or ($userIds -contains "$($message.childId)")) {
        Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $mailBackup $file.Name)
        $mailFiles += $file.FullName
        $txt = [IO.Path]::ChangeExtension($file.FullName, '.txt')
        if (Test-Path -LiteralPath $txt) { Copy-Item -LiteralPath $txt -Destination (Join-Path $mailBackup ([IO.Path]::GetFileName($txt))); $mailFiles += $txt }
      }
    }
  }
  $deleted = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'sql/reset-registered-accounts.sql') | & $psql @pgArgs
  if ($LASTEXITCODE -ne 0) { throw 'Reset transaction failed and rolled back. Backup is preserved.' }
  foreach ($path in $mailFiles) {
    $resolved = [IO.Path]::GetFullPath($path)
    if ([IO.Path]::GetDirectoryName($resolved) -ne $mailRoot) { throw 'Unsafe mail cleanup path.' }
    Remove-Item -LiteralPath $resolved
  }
  $remaining = 'SELECT count(*) FROM identity.users WHERE lower(email)<>lower(:''admin_email'') AND (:''email_filter''='''' OR lower(email)=lower(:''email_filter''));' | & $psql @pgArgs
  if ($LASTEXITCODE -ne 0 -or "$remaining".Trim() -ne '0') { throw 'Post-reset verification failed.' }
  @{ DeletedAccounts=[int]("$deleted".Trim()); ArchivedMailFiles=$mailFiles.Count; CompletedAt=(Get-Date).ToString('o'); PreservedBootstrapAdmin=$true } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupDir 'result.json') -Encoding UTF8
  Write-Host "Removed accounts: $("$deleted".Trim()). Matching registered emails are available again."
  Write-Host "Backup: $dump"
  Write-Host 'Courses, question bank, public teacher profiles, groups and lessons are preserved. Deleted users cannot reuse old sessions.'
} finally { $env:PGPASSWORD=$priorPassword; $env:PGCLIENTENCODING=$priorEncoding }
