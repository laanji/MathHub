param([string]$Python='python',[string]$K6Path,[switch]$SkipBrowser)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location -LiteralPath $projectRoot
if(!$K6Path){$K6Path=Join-Path $projectRoot '.local/k6/k6-v2.4.0-windows-amd64/k6.exe'}
if(!$SkipBrowser -and !(Test-Path -LiteralPath $K6Path)){throw 'k6 not found. Supply -K6Path or run Run-Nfr.ps1 to install the pinned tool; -SkipBrowser explicitly omits UI checks.'}
function Assert-Exit([string]$name){if($LASTEXITCODE -ne 0){throw ($name+' failed; raw results retained in .local/lab5-completion.')}}
. (Join-Path $projectRoot 'scripts/Resolve-DotNet.ps1')
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.local/dotnet-home'
$env:NUGET_PACKAGES=Join-Path $projectRoot '.local/nuget'
$env:NUGET_HTTP_CACHE_PATH=Join-Path $projectRoot '.local/nuget-http'
try{
 & $dotnet test tests/MathHub.Tests/MathHub.Tests.csproj -c Release --collect 'XPlat Code Coverage' --settings tests/coverage.runsettings --logger 'trx;LogFileName=unit.trx' --results-directory .local/lab5-completion/unit
 Assert-Exit 'Unit tests'
 & ./scripts/lab6/Stop-Lab6.ps1;Assert-Exit 'Stop previous isolated instance'
 & ./scripts/lab6/Start-Lab6.ps1;Assert-Exit 'Start isolated instance'
 & $Python -X utf8 tests/api/prepare_scenarios.py;Assert-Exit 'Acceptance fixtures'
 foreach($test in @('test_components','test_transactions','test_core_completion','test_auth_regression')){
  & $Python -X utf8 ('tests/api/'+$test+'.py');Assert-Exit $test
 }
 & $Python -X utf8 tests/api/test_mail_transport.py;Assert-Exit 'Loopback SMTP'
 if(!$SkipBrowser){
  & ./scripts/lab6/Start-Lab6.ps1;Assert-Exit 'Restore isolated File mode'
  & $Python -X utf8 tests/api/prepare_core_ui.py;Assert-Exit 'UI fixtures'
  $env:FIXTURES=Join-Path $projectRoot '.local/lab5-completion/ui-fixtures.json'
  $env:RESULT=Join-Path $projectRoot '.local/lab5-completion/ui.json'
  $env:SCREENS=Join-Path $projectRoot '.local/lab5-completion/screens'
  New-Item -ItemType Directory -Force -Path $env:SCREENS | Out-Null
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){$env:K6_BROWSER_EXECUTABLE_PATH=@('C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe') | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1}
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){throw 'Chrome or Edge required for UI checks.'}
  $env:K6_BROWSER_HEADLESS='true'
  & $K6Path run --quiet --no-usage-report tests/performance/core-ui.js;Assert-Exit 'Browser core scenarios'
 }
 Write-Output ('Core tests passed. Browser executed: '+(!$SkipBrowser)+'. Real Gmail inbox proof is separate.')
}finally{& ./scripts/lab6/Stop-Lab6.ps1}
