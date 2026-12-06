param([string]$Python='python')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location -LiteralPath $projectRoot
. (Join-Path $projectRoot 'scripts/Resolve-DotNet.ps1')
function Assert-Exit([string]$Step){if($LASTEXITCODE -ne 0){throw ($Step+' failed; inspect .local/lab6.')}}
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.local/dotnet-home'
$env:NUGET_PACKAGES=Join-Path $projectRoot '.local/nuget'
$env:NUGET_HTTP_CACHE_PATH=Join-Path $projectRoot '.local/nuget-http'
$env:NUGET_SCRATCH=Join-Path $projectRoot '.local/nuget-scratch'
& $dotnet test tests/MathHub.Tests/MathHub.Tests.csproj -c Release --collect:'XPlat Code Coverage' --settings tests/coverage.runsettings --results-directory .local/lab6/unit --logger 'trx;LogFileName=unit.trx'
Assert-Exit 'Unit tests'
try {
 & (Join-Path $PSScriptRoot 'Start-Lab6.ps1') -Coverage
 & $Python -X utf8 tests/api/prepare_scenarios.py;Assert-Exit 'Acceptance scenarios'
 foreach($test in @('test_components.py','test_transactions.py','test_auth_regression.py')){
  & $Python -X utf8 (Join-Path 'tests/api' $test);Assert-Exit $test
 }
} finally {& (Join-Path $PSScriptRoot 'Stop-Lab6.ps1')}
try {
 & (Join-Path $PSScriptRoot 'Start-Lab6.ps1')
 & $Python -X utf8 tests/api/measure_performance.py;Assert-Exit 'Bounded performance test'
 & $Python -X utf8 tests/api/check_backup.py;Assert-Exit 'Backup restore'
 & $Python -X utf8 tests/api/check_rate_limit.py;Assert-Exit 'Auth rate limit'
 & $Python -X utf8 tests/api/summarize_coverage.py;Assert-Exit 'Coverage summary'
 & $Python -X utf8 tests/api/summarize_business_coverage.py;Assert-Exit 'Domain coverage summary'
} finally {& (Join-Path $PSScriptRoot 'Stop-Lab6.ps1')}
Write-Output 'Automated Lab6 checks finished. Browser scenarios are documented separately in docs/lab6.'
