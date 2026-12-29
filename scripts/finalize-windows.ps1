[CmdletBinding()]
param([string]$SignedSetup, [string]$LocalTestThumbprint)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\signature-check.ps1"
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dir = 'artifacts\windows'
    $version = ([xml](Get-Content -Raw 'src\IdmLite.App\IdmLite.App.csproj')).Project.PropertyGroup.Version
    $setup = Get-Item "$dir\idmLite-$version-win-x64-setup.exe"
    $portable = Get-Item "$dir\idmLite-$version-win-x64-portable.zip"
    if ($SignedSetup) {
        $source = Join-Path $SignedSetup $setup.Name
        $signature = Get-IdmVerifiedSignature $source $LocalTestThumbprint
        $app = Get-IdmVerifiedSignature 'publish\folder\win-x64\idmLite.exe' $LocalTestThumbprint
        $hostImage = 'publish\folder\win-x64\native-host\IdmLite.NativeHost.exe'
        $bridge = Get-IdmVerifiedSignature $hostImage $LocalTestThumbprint
        if ($bridge.SignerCertificate.Thumbprint -ne $app.SignerCertificate.Thumbprint) {
            throw 'Unexpected native host publisher or timestamp.'
        }
        $zip = [IO.Compression.ZipFile]::OpenRead($portable.FullName)
        try {
            $files = @($zip.Entries | Where-Object FullName -like 'native-host/*')
            if ($files.Count -ne 1 -or $files[0].FullName -ne 'native-host/IdmLite.NativeHost.exe') {
                throw 'Expected exactly one native host in ZIP.'
            }
            $stream = $files[0].Open()
            try {
                if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $hostImage).Hash) {
                    throw 'Signed native host differs from ZIP.'
                }
            } finally { $stream.Dispose() }
        } finally { $zip.Dispose() }
        if ($signature.SignerCertificate.Thumbprint -ne $app.SignerCertificate.Thumbprint) {
            throw 'Setup signing or publisher verification failed.'
        }
        Copy-Item -LiteralPath $source -Destination $setup.FullName -Force
        $template = @(Get-ChildItem -LiteralPath 'publish\sign-input' -Filter 'uninst-*.e32' -File)
        if ($template.Count -ne 1) { throw 'Expected a single signed uninstaller.' }
        $payload = @('idmLite.exe','idmLite.dll','IdmLite.Core.dll','IdmLite.Browser.dll','native-host/IdmLite.NativeHost.exe') |
            ForEach-Object { Get-Item -LiteralPath "publish/folder/win-x64/$_" }
        $hashes = foreach ($file in @($payload) + @($template[0],$setup)) {
            $sig = Get-IdmVerifiedSignature $file.FullName $LocalTestThumbprint
            if ($sig.SignerCertificate.Thumbprint -ne $app.SignerCertificate.Thumbprint) {
                throw "Unexpected publisher on $($file.Name)."
            }
            [ordered]@{
                file = [IO.Path]::GetRelativePath($PWD.Path,$file.FullName).Replace('\','/')
                sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
                status = $sig.Status.ToString()
                signer = $sig.SignerCertificate.Thumbprint
                timestamped = !!$sig.TimeStamperCertificate
            }
        }
        [void][IO.Directory]::CreateDirectory("$PWD\TestResults")
        $hashes | ConvertTo-Json | Set-Content 'TestResults/signed-payload.json'
    }
    $lines = foreach ($file in $setup,$portable) {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $file.Name
    }
    $lines | Set-Content -LiteralPath "$dir\SHA256SUMS.txt" -Encoding ascii
    $lines
} finally { Pop-Location }
