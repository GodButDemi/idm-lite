[CmdletBinding()]
param([string]$ToolDirectory)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Windows gereklidir.' }
$project = Join-Path $PSScriptRoot '..\tests\VideoSmoke\VideoSmoke.csproj'
$toolArgs = @()
if ($ToolDirectory) {
    if (-not (Test-Path -LiteralPath $ToolDirectory -PathType Container)) { throw 'Araç klasörü bulunamadı.' }
    $toolArgs = @((Resolve-Path -LiteralPath $ToolDirectory).ProviderPath)
}
dotnet run --project $project --configuration Release -- @toolArgs
if ($LASTEXITCODE -ne 0) { throw "Video testi başarısız oldu (çıkış kodu $LASTEXITCODE)." }
