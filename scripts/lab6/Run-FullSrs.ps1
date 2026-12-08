param([string]$Python='python',[string]$K6Path,[switch]$UseRunningServer,[switch]$SkipBrowser)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location -LiteralPath $projectRoot
function Assert-Exit([string]$step){if($LASTEXITCODE -ne 0){throw ($step+' failed; results retained in .local/srs-completion.')}}
if(!$SkipBrowser -and (!$K6Path -or !(Test-Path -LiteralPath $K6Path))){throw 'Supply -K6Path for browser checks, or explicitly choose -SkipBrowser.'}
try{
 if(!$UseRunningServer){& ./scripts/lab6/Start-Lab6.ps1;Assert-Exit 'Isolated server'}
 & $Python -X utf8 tests/api/test_full_srs.py;Assert-Exit 'Full SRS acceptance'
 & $Python -X utf8 tests/api/prepare_srs_ui.py;Assert-Exit 'Browser fixtures'
 if(!$SkipBrowser){
  $env:FIXTURES=Join-Path $projectRoot '.local/srs-completion/ui-fixtures.json'
  $env:RESULT=Join-Path $projectRoot '.local/srs-completion/ui.json'
  $env:SCREENS=Join-Path $projectRoot '.local/srs-completion/screens'
  New-Item -ItemType Directory -Force -Path $env:SCREENS | Out-Null
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){$env:K6_BROWSER_EXECUTABLE_PATH=@('C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe') | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1}
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){throw 'Chrome or Edge is required.'}
  $env:K6_BROWSER_HEADLESS='true'
  & $K6Path run --quiet --no-usage-report tests/performance/full-srs-ui.js;Assert-Exit 'Full SRS browser checks'
 }
}finally{if(!$UseRunningServer){& ./scripts/lab6/Stop-Lab6.ps1}}
Write-Output ('Full SRS acceptance completed. Browser executed: '+(!$SkipBrowser)+'.')
