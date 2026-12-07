param([switch]$Coverage)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Set-Location -LiteralPath $projectRoot
. (Join-Path $projectRoot 'scripts/Resolve-DotNet.ps1')
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.local/dotnet-home'
$env:NUGET_PACKAGES=Join-Path $projectRoot '.local/nuget'
$env:NUGET_HTTP_CACHE_PATH=Join-Path $projectRoot '.local/nuget-http'
$env:NUGET_SCRATCH=Join-Path $projectRoot '.local/nuget-scratch'
$env:DOTNET_COVERAGE_TELEMETRY_OPTOUT='1'
& (Join-Path $projectRoot 'scripts/Initialize-Local.ps1')
$local=Join-Path $projectRoot '.local/lab6'
New-Item -ItemType Directory -Force -Path $local | Out-Null
$config=Get-Content -Raw -LiteralPath '.local/appsettings.local.json' | ConvertFrom-Json
$runtimePath=Join-Path $local 'runtime.json'
if(Test-Path -LiteralPath $runtimePath){$runtime=Get-Content -Raw -LiteralPath $runtimePath | ConvertFrom-Json}
else {
 $database='mathhub_lab6_'+(Get-Date -Format 'yyyyMMdd')+'_'+[Guid]::NewGuid().ToString('N').Substring(0,8)
 $priorPassword=$env:PGPASSWORD
 try {
  $env:PGPASSWORD=$config.Development.BootstrapPassword
  & .\.local\postgresql\pgsql\bin\createdb.exe -h 127.0.0.1 -p 55432 -U postgres -O mathhub $database
  if($LASTEXITCODE -ne 0){throw 'Cannot create isolated Lab6 database.'}
 } finally {$env:PGPASSWORD=$priorPassword}
 $runtime=[pscustomobject]@{database=$database;baseUrl='https://localhost:5091';adminEmail='admin@lab6.example.test';adminPassword=([Guid]::NewGuid().ToString('N')+'!Lab6');jwtKey=([Guid]::NewGuid().ToString('N')+[Guid]::NewGuid().ToString('N'));storageRoot=$local;createdAt=[DateTimeOffset]::UtcNow.ToString('o')}
 $runtime | ConvertTo-Json | Set-Content -LiteralPath $runtimePath -Encoding UTF8
}
if($runtime.baseUrl -ne 'https://localhost:5091'){throw 'Unsafe test origin.'}
if($config.ConnectionStrings.MathHub -notmatch '(?i)Database=mathhub(?=;|$)'){throw 'Unexpected baseline database; test override refused.'}
if($runtime.database -notmatch '^mathhub_lab6_[0-9]{8}_[a-f0-9]{8}$'){throw 'Unsafe test database name.'}
if(Get-NetTCPConnection -LocalPort 5091 -State Listen -ErrorAction SilentlyContinue){throw 'Test port 5091 is already in use. Stop the previous Lab6 instance first.'}
if(!(Test-Path -LiteralPath 'src/MathHub.Web/dist/index.html')){
 & npm --prefix src/MathHub.Web ci
 if($LASTEXITCODE -ne 0){throw 'Frontend dependencies failed.'}
 & npm --prefix src/MathHub.Web run build
 if($LASTEXITCODE -ne 0){throw 'Frontend build failed.'}
}
$build=Join-Path $local 'build'
$publish=Join-Path $build 'publish'
& $dotnet publish src/MathHub.Api/MathHub.Api.csproj -c Release --artifacts-path (Join-Path $build 'artifacts') -o $publish --nologo -v quiet
if($LASTEXITCODE -ne 0){throw 'Isolated Release build failed.'}
$env:ConnectionStrings__MathHub=$config.ConnectionStrings.MathHub -replace '(?i)Database=mathhub(?=;|$)',('Database='+$runtime.database)
$env:Development__AdminEmail=$runtime.adminEmail;$env:Development__AdminPassword=$runtime.adminPassword
$env:Jwt__Key=$runtime.jwtKey;$env:LocalStorage__Root=$runtime.storageRoot;$env:Site__PublicOrigin=$runtime.baseUrl
$env:ASPNETCORE_ENVIRONMENT='Development'
# Isolated tests never send mail through a real configured account.
$env:Mail__Mode='File'
$args=@((Join-Path $publish 'MathHub.Api.dll'),'--urls',$runtime.baseUrl,'--contentRoot',(Join-Path $projectRoot 'src/MathHub.Api'))
$session=$null;$executable=$dotnet
if($Coverage){
 $tools=Join-Path $projectRoot '.local/test-tools'
 $executable=Join-Path $tools 'dotnet-coverage.exe'
 if(!(Test-Path -LiteralPath $executable)){
  & $dotnet tool install dotnet-coverage --version 18.12.0 --tool-path $tools
  if($LASTEXITCODE -ne 0){throw 'Cannot install the pinned coverage tool.'}
 }
 $session='mathhub-lab6-'+[Guid]::NewGuid().ToString('N')
 $settings=Join-Path $projectRoot 'tests/api-coverage.config'
 $collectorArgs=@('collect','--session-id',$session,'--server-mode','--background','-o',(Join-Path $local 'api.cobertura.xml'),'-f','cobertura','-s',$settings)
 $collectorArgs=$collectorArgs | ForEach-Object {if($_ -match '\s'){'"'+$_+'"'}else{$_}}
 # Detached collector must not inherit a caller's redirected output pipe.
 $collector=Start-Process -FilePath $executable -ArgumentList $collectorArgs -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $local 'coverage-bootstrap.log') -RedirectStandardError (Join-Path $local 'coverage-bootstrap.error.log')
 if(!$collector.WaitForExit(30000) -or $collector.ExitCode -ne 0){throw 'Cannot start coverage collection.'}
 $args=@('connect',$session,$dotnet)+$args
}
# Quote paths because the checkout may be placed in a directory containing spaces.
$quotedArgs=$args | ForEach-Object {if($_ -match '\s'){ '"'+$_+'"' }else{$_}}
$process=Start-Process -FilePath $executable -ArgumentList $quotedArgs -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $local 'current-api.log') -RedirectStandardError (Join-Path $local 'current-api.error.log')
for($attempt=0;$attempt -lt 90;$attempt++){
 try {
  if((Invoke-RestMethod ($runtime.baseUrl+'/health') -TimeoutSec 2).database -eq 'PostgreSQL'){
   $apiId=Get-NetTCPConnection -LocalPort 5091 -State Listen | Select-Object -ExpandProperty OwningProcess -Unique | Select-Object -First 1
   $api=Get-Process -Id $apiId
   $record=@{processId=$apiId;startTicks=$api.StartTime.ToUniversalTime().Ticks;launcherId=$process.Id;session=$session;database=$runtime.database;baseUrl=$runtime.baseUrl;build='Release';instrumented=[bool]$Coverage}
   $record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $local 'current-server.json') -Encoding UTF8
   if(!$Coverage){$record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $local 'release-server.json') -Encoding UTF8}
   Write-Output ('LAB6_READY '+$runtime.baseUrl+' database='+$runtime.database+' coverage='+[bool]$Coverage);exit 0
  }
 }catch{}
 Start-Sleep -Milliseconds 400
}
throw 'Test API failed to start. Inspect .local/lab6/current-api.error.log.'
