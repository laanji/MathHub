$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$recordPath=Join-Path $projectRoot '.local/lab6/current-server.json'
if(!(Test-Path -LiteralPath $recordPath)){Write-Output 'No Lab6 server record.';exit 0}
$record=Get-Content -Raw -LiteralPath $recordPath | ConvertFrom-Json
if($record.baseUrl -ne 'https://localhost:5091' -or $record.database -notmatch '^mathhub_lab6_[0-9]{8}_[a-f0-9]{8}$'){throw 'Unsafe Lab6 server record.'}
$process=Get-Process -Id $record.processId -ErrorAction SilentlyContinue
if($process){
 if($process.StartTime.ToUniversalTime().Ticks -ne $record.startTicks){throw 'PID was reused; refusing to stop it.'}
 $command=(Get-CimInstance Win32_Process -Filter ('ProcessId='+$record.processId)).CommandLine
 if($command -notlike '*MathHub.Api.dll*' -or $command -notlike '*5091*'){throw 'The process is not the recorded Lab6 API.'}
 if($record.instrumented -and $record.session){
  . (Join-Path $projectRoot 'scripts/Resolve-DotNet.ps1')
  $env:DOTNET_COVERAGE_TELEMETRY_OPTOUT='1'
  & (Join-Path $projectRoot '.local/test-tools/dotnet-coverage.exe') shutdown $record.session
  if($LASTEXITCODE -ne 0){throw 'Cannot flush API coverage.'}
 }
 $process=Get-Process -Id $record.processId -ErrorAction SilentlyContinue
 if($process -and $process.StartTime.ToUniversalTime().Ticks -eq $record.startTicks){Stop-Process -Id $record.processId; $process.WaitForExit(10000) | Out-Null}
}
Write-Output 'Lab6 API stopped. Main API and PostgreSQL are unchanged.'
