param(
 [Parameter(Mandatory=$true)][string]$Email,
 [ValidateSet('Verify','Reset','Invite')][string]$Purpose='Verify',
 [switch]$Open
)
$ErrorActionPreference='Stop'
$mailRoot=Join-Path (Split-Path $PSScriptRoot -Parent) '.local/mail'
$letters=@(Get-ChildItem -LiteralPath $mailRoot -Filter 'action-*.json' -File | ForEach-Object {
 $item=Get-Content -LiteralPath $_.FullName -Raw -Encoding utf8 | ConvertFrom-Json
 if($item.to -eq $Email.Trim() -and $item.purpose -eq $Purpose){
  [pscustomobject]@{Mail=$item;File=$_.FullName;Modified=$_.LastWriteTimeUtc}
 }
} | Sort-Object Modified -Descending)
if(!$letters.Count){throw 'No matching mail. Request a new link on the MathHub access page.'}
$latest=$letters[0]
if([datetimeoffset]$latest.Mail.expiresAt -le [datetimeoffset]::UtcNow){throw 'The newest link has expired. Request a new link on the MathHub access page.'}
$url=[string]$latest.Mail.link
if($url.StartsWith('#/')){$url='https://localhost:5081/'+$url}
$uri=[uri]$url
if($uri.Scheme -ne 'https' -or $uri.Host -ne 'localhost' -or $uri.Port -ne 5081){throw 'Unexpected local mail URL.'}
Write-Host ('To: '+$latest.Mail.to)
Write-Host ('Purpose: '+$latest.Mail.purpose)
Write-Host ('Expires locally: '+([datetimeoffset]$latest.Mail.expiresAt).ToLocalTime().ToString('yyyy-MM-dd HH:mm:ss zzz'))
Write-Host $url
if($Open){Start-Process $url}
