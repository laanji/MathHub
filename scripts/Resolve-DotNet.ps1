$projectRoot = Split-Path $PSScriptRoot -Parent
$portableDotNet = Join-Path $projectRoot '.local/dotnet/dotnet.exe'
if (Test-Path -LiteralPath $portableDotNet) {
    $env:DOTNET_ROOT = Split-Path $portableDotNet -Parent
    $dotnet = $portableDotNet
} else {
    $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
    if (!((& $dotnet --list-sdks) -match '^10\.')) { throw 'Install .NET SDK 10 LTS from https://dotnet.microsoft.com/download/dotnet/10.0' }
}
