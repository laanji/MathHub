param([switch]$ShowPassword)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$path=Join-Path $projectRoot '.local/appsettings.local.json'
$config=Get-Content -Raw -LiteralPath $path | ConvertFrom-Json
Write-Host 'MathHub administrator uses the ordinary sign-in form.'
Write-Host ('Email: '+$config.Development.AdminEmail)
if($ShowPassword){Write-Host ('Initial password: '+$config.Development.AdminPassword)}
else {Write-Host 'Read Development.AdminPassword in the private file below, or run this script with -ShowPassword in your own terminal.'}
Write-Host $path
Write-Host 'If the password has been changed, use the new password instead of the bootstrap value.'
Write-Host 'After sign-in, open Administration. No separate registration or /admin password exists.'
Start-Process 'https://localhost:5081/login'
