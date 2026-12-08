param([string]$Python='python',[string]$K6Path,[switch]$UseRunningServer,[switch]$SkipBrowser)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location -LiteralPath $projectRoot
$local=Join-Path $projectRoot '.local/lab6'
if(!$K6Path){
 $toolDir=Join-Path $projectRoot '.local/k6'
 $K6Path=Join-Path $toolDir 'k6-v2.4.0-windows-amd64/k6.exe'
 if(!(Test-Path -LiteralPath $K6Path)){
  New-Item -ItemType Directory -Force -Path $toolDir | Out-Null
  $zip=Join-Path $toolDir 'k6-v2.4.0-windows-amd64.zip'
  Invoke-WebRequest 'https://github.com/grafana/k6/releases/download/v2.4.0/k6-v2.4.0-windows-amd64.zip' -OutFile $zip
  if((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne 'AAA90B3AFC336FAF90172C7ADDF45C4F41305F6F188E3D564F79466E80AC68E3'){throw 'Official k6 checksum mismatch.'}
  Expand-Archive -LiteralPath $zip -DestinationPath $toolDir -Force
 }
}
if(!(Test-Path -LiteralPath $K6Path)){throw 'k6 executable not found.'}
$owned=!$UseRunningServer
$failed=@()
try {
 if($owned){& (Join-Path $PSScriptRoot 'Start-Lab6.ps1');if($LASTEXITCODE -ne 0){throw 'Test server failed.'}}
 $server=Get-Content -Raw -LiteralPath (Join-Path $local 'release-server.json') | ConvertFrom-Json
 if($server.instrumented -or $server.build -ne 'Release' -or $server.baseUrl -ne 'https://localhost:5091' -or $server.database -notmatch '^mathhub_lab6_[0-9]{8}_[a-f0-9]{8}$'){throw 'Unsafe or instrumented test environment.'}
 & $Python -X utf8 tests/api/prepare_nfr.py
 if($LASTEXITCODE -ne 0){throw 'Fixture preparation failed.'}
 $env:FIXTURES=Join-Path $local 'k6-fixtures.json'
 & $K6Path version | Set-Content -LiteralPath (Join-Path $local 'k6-version.txt') -Encoding UTF8
 foreach($profile in @('catalog','low','high','daily','exit')){
  $env:PROFILE=$profile;$env:RESULT=Join-Path $local ('k6-'+$profile+'.json')
  & $K6Path run --quiet --no-usage-report tests/performance/nfr-load.js 2>&1 | Tee-Object -FilePath (Join-Path $local ('k6-'+$profile+'.log'))
  if($LASTEXITCODE -ne 0){$failed+=$profile}
 }
 if(!$SkipBrowser){
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){
   $candidates=@('C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
   $env:K6_BROWSER_EXECUTABLE_PATH=$candidates | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
  }
  if(!$env:K6_BROWSER_EXECUTABLE_PATH){throw 'Chromium-based browser is required for FCP.'}
  (Get-Item -LiteralPath $env:K6_BROWSER_EXECUTABLE_PATH).VersionInfo.ProductVersion | Set-Content -LiteralPath (Join-Path $local 'browser-version.txt') -Encoding UTF8
  $env:K6_BROWSER_HEADLESS='true';$env:RESULT=Join-Path $local 'k6-browser.json';$env:SCREENSHOT=Join-Path $local 'nfr-account.png'
  & $K6Path run --quiet --no-usage-report tests/performance/nfr-browser.js 2>&1 | Tee-Object -FilePath (Join-Path $local 'k6-browser.log')
  if($LASTEXITCODE -ne 0){$failed+='browser'}
 }
} finally {if($owned){& (Join-Path $PSScriptRoot 'Stop-Lab6.ps1')}}
if($failed.Count){throw ('NFR thresholds/checks failed: '+($failed -join ', ')+'. Raw results retained in .local/lab6.')}
Write-Output 'NFR measurements completed; interpret literal SRS limitations separately from passing local thresholds.'
