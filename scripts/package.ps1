[CmdletBinding()]
param(
    [string]$Iscc = $env:ISCC,
    [switch]$UsePublished,
    [switch]$PrepareSigning,
    [string]$SignedPayload,
    [string]$LocalTestThumbprint
)
$ErrorActionPreference = 'Stop'
# The default package is always the portable ZIP. Keep the old explicit
# signing toolchain isolated from the personal distribution.
if (!$PrepareSigning -and !$SignedPayload -and !$LocalTestThumbprint) {
    & "$PSScriptRoot\package-portable.ps1" -UsePublished:$UsePublished
    return
}
. "$PSScriptRoot\signature-check.ps1"
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $project = [xml](Get-Content -LiteralPath 'src\IdmLite.App\IdmLite.App.csproj' -Raw)
    $version = $project.Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part version.' }
    $manifest = [xml](Get-Content -LiteralPath 'src\IdmLite.App\app.manifest' -Raw)
    if ($manifest.assembly.assemblyIdentity.version -ne "$version.0") { throw 'Update app.manifest to the project version.' }
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -ne "v$version") {
        throw "The tag must match v$version."
    }
    if (!$Iscc) {
        $Iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
        foreach ($root in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, (Join-Path $env:LOCALAPPDATA 'Programs'))) {
            if ($Iscc) { break }
            if (!$root) { continue }
            foreach ($folder in @('Inno Setup 7', 'Inno Setup 6')) {
                $candidate = Join-Path $root "$folder\ISCC.exe"
                if (Test-Path -LiteralPath $candidate) { $Iscc = $candidate; break }
            }
        }
    }
    if (!$Iscc -or !(Test-Path -LiteralPath $Iscc)) { throw 'Install Inno Setup or pass -Iscc.' }
    if (!$UsePublished) { & "$PSScriptRoot\publish-windows.ps1" -Variant folder }
    $dir = (Resolve-Path 'publish\folder\win-x64').Path
    $exe = Get-Item -LiteralPath "$dir\idmLite.exe"
    if ($exe.VersionInfo.FileVersion -ne "$version.0") { throw 'Unexpected file version.' }
    $files = @(Get-ChildItem -LiteralPath $dir -Recurse -File -Force)
    if (!(Test-Path -LiteralPath "$dir\coreclr.dll") -or $files.Name -match '^(CrashWorker\.|IdmLite\.Tests\.|config\.json|state\.db)|\.(part|pdb|log)$') {
        throw 'Expected a clean, self-contained folder publication.'
    }
    $owned = @('idmLite.exe','idmLite.dll','IdmLite.Core.dll','IdmLite.Browser.dll',
        'native-host\IdmLite.NativeHost.exe')
    if (@(Get-ChildItem -LiteralPath "$dir\native-host" -Recurse -Force -File).Count -ne 1) {
        throw 'Remove stale native host dependencies and publish again.'
    }
    foreach ($browser in 'chrome','firefox') {
        $ext = Get-Content -LiteralPath "$dir\extension\$browser\manifest.json" -Raw | ConvertFrom-Json
        if ($ext.version -ne $version -or $ext.manifest_version -ne 3) { throw "Unexpected $browser version." }
    }
    if ((Get-Item "$dir\native-host\IdmLite.NativeHost.exe").VersionInfo.FileVersion -ne "$version.0") {
        throw 'Native host version mismatch.'
    }
    $inputs = 'publish\sign-input'
    $options = @('/Q', "/DAppVersion=$version")
    if ($PrepareSigning) {
        if ($SignedPayload -or (Test-Path $inputs)) { throw 'Use a clean signing directory.' }
        [void](New-Item -ItemType Directory -Path $inputs)
        # Inno Setup deliberately exits with code 2 on the first pass and requests a signature.
        $PSNativeCommandUseErrorActionPreference = $false
        & $Iscc @options '/DSignedBuild' 'installer.iss'
        if ($LASTEXITCODE -ne 2 -or @(Get-ChildItem $inputs -Filter 'uninst-*.e32').Count -ne 1) {
            throw 'Expected exactly one Inno Setup uninstaller for external signing.'
        }
        [void](New-Item -ItemType Directory -Path "$inputs\native-host")
        foreach ($name in $owned) { Copy-Item -LiteralPath "$dir\$name" -Destination "$inputs\$name" }
        exit 0
    }
    if ($SignedPayload) {
        $uninstaller = @(Get-ChildItem -LiteralPath $inputs -Filter 'uninst-*.e32')
        if ($uninstaller.Count -ne 1) { throw 'Missing uninstaller signing input.' }
        $options += '/DSignedBuild'
        $signer = $null
        foreach ($name in ($owned + $uninstaller[0].Name)) {
            $signed = Join-Path $SignedPayload $name
            $signature = Get-IdmVerifiedSignature $signed $LocalTestThumbprint
            if (!$signer) { $signer = $signature.SignerCertificate.Thumbprint }
            if ($signature.SignerCertificate.Thumbprint -ne $signer) { throw "Unexpected signer for $name." }
            $target = if ($name -in $owned) { $dir } else { $inputs }
            Copy-Item -LiteralPath $signed -Destination "$target\$name" -Force
        }
    }
    & $Iscc @options 'installer.iss'
    if ($LASTEXITCODE) { throw 'Inno Setup failed.' }
    $prefix = Join-Path (Resolve-Path 'artifacts\windows') "idmLite-$version-win-x64"
    $archive = "$prefix-portable.zip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $stream = [IO.File]::Create($archive)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                $name = $file.FullName.Substring($dir.Length + 1).Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$name)
            }
            $notices = @(Get-Item 'LICENSE','THIRD-PARTY-NOTICES.md') + @(Get-ChildItem 'licenses' -File -Recurse)
            foreach ($file in $notices) {
                $name = $file.FullName.Substring($PWD.Path.Length + 1).Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$name)
            }
            $writer = [IO.StreamWriter]::new($zip.CreateEntry('config.json').Open(),[Text.UTF8Encoding]::new($false))
            try { $writer.WriteLine('{"DownloadDirectory":"Downloads"}') } finally { $writer.Dispose() }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    # A signed build must finalize only after the outer setup executable is also signed.
    if (!$SignedPayload) { & "$PSScriptRoot\finalize-windows.ps1" }
} finally { Pop-Location }
