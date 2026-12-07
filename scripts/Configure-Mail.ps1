param([switch]$Offline)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $projectRoot
$local=Join-Path $projectRoot '.local'
New-Item -ItemType Directory -Force -Path $local | Out-Null
$settingsPath=Join-Path $local 'mailsettings.local.json'
function Save-PrivateSettings($settings){
 if(!(Test-Path -LiteralPath $settingsPath)){New-Item -ItemType File -Path $settingsPath | Out-Null}
 $identity=[System.Security.Principal.WindowsIdentity]::GetCurrent().User
 $acl=New-Object System.Security.AccessControl.FileSecurity
 $acl.SetOwner($identity);$acl.SetAccessRuleProtection($true,$false)
 $acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($identity,'FullControl','Allow')))
 $acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule((New-Object System.Security.Principal.SecurityIdentifier('S-1-5-18')),'FullControl','Allow')))
 Set-Acl -LiteralPath $settingsPath -AclObject $acl
 $settings | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $settingsPath -Encoding UTF8
}
if($Offline){Save-PrivateSettings @{Mail=@{Mode='File'}};Write-Host 'Local JSON mail selected. Restart MathHub.';exit 0}
Write-Host 'MathHub: Gmail SMTP with required STARTTLS (port 587).'
Write-Host 'Use a separate Google app password. Do not use your regular Google password.'
Write-Host 'Create it at https://myaccount.google.com/apppasswords after enabling 2-Step Verification.'
do {
 $sender=(Read-Host 'Your full Gmail address (including @gmail.com)').Trim().ToLowerInvariant()
 $validSender=$sender -match '^[a-z0-9._%+-]+@gmail\.com$'
 if(!$validSender){Write-Host 'Enter the full Gmail address and try again.' -ForegroundColor Yellow}
} until($validSender)
do {
 $secret=Read-Host 'Paste the Google MathHub app password (16 letters; input is hidden)' -AsSecureString
 try {
  $password=[regex]::Replace((New-Object System.Net.NetworkCredential('',$secret)).Password,'\s','')
 } finally {$secret.Dispose()}
 $validPassword=$password -cmatch '^[a-zA-Z]{16}$'
 if(!$validPassword){
  Write-Host ("Expected 16 letters; received {0} characters after removing spaces. Nothing was saved." -f $password.Length) -ForegroundColor Yellow
  Write-Host 'Copy only the app password shown by Google (four groups of four letters), without quotes or labels. Try again.'
  $password=$null
 }
} until($validPassword)
try {
 Save-PrivateSettings @{Mail=@{Mode='Smtp';Host='smtp.gmail.com';Port=587;Security='StartTls';UserName=$sender;Password=$password;FromEmail=$sender;FromName='MathHub'}}
} finally {$password=$null}
Write-Host 'Private SMTP settings saved outside Git; access restricted to your Windows account and SYSTEM.'
. (Join-Path $PSScriptRoot 'Resolve-DotNet.ps1')
$env:DOTNET_CLI_HOME=Join-Path $local 'dotnet-home';$env:NUGET_PACKAGES=Join-Path $local 'nuget'
& $dotnet run --project src/MathHub.Api -c Release -- --mail-check $sender
if($LASTEXITCODE -ne 0){Write-Host 'Test delivery did not succeed. Verify the app password and network, then run this script again.';exit 1}
Write-Host 'SMTP accepted the test email. Check Inbox/Spam, then restart MathHub: Stop-MathHub.cmd -> Start-MathHub.cmd.'
