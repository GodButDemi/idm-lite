#requires -Version 7.0
[CmdletBinding()]
param([switch]$UsePublished, [string]$StagingDirectory, [string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Native Windows is required.' }

function Add-IdmZipText([IO.Compression.ZipArchive]$Archive, [string]$Name, [string]$Text) {
    $stream = $Archive.CreateEntry($Name).Open()
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes($Text)
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
}

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $project = [xml](Get-Content -Raw -LiteralPath 'src\IdmLite.App\IdmLite.App.csproj')
    $version = $project.Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a three-part version.' }
    if (!$UsePublished) { & "$PSScriptRoot\publish-windows.ps1" -Variant folder }
    if ($StagingDirectory -and !$UsePublished) { throw 'Use -UsePublished with -StagingDirectory.' }
    if (!$StagingDirectory) { $StagingDirectory = 'publish\folder\win-x64' }
    $root = (Resolve-Path -LiteralPath $StagingDirectory).Path
    # The vendor-signed library must still be the original signed PE after publish.
    $sqlite = Get-AuthenticodeSignature -LiteralPath "$root\Microsoft.Data.Sqlite.dll"
    if ($sqlite.Status -ne 'Valid' -or $sqlite.SignerCertificate.Subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
        throw 'The original Microsoft.Data.Sqlite.dll signature was not preserved.'
    }
    foreach ($binary in 'idmLite.exe','native-host\IdmLite.NativeHost.exe') {
        if ((Get-Item -LiteralPath "$root\$binary").VersionInfo.FileVersion -ne "$version.0") {
            throw "Unexpected file version for $binary."
        }
    }
    foreach ($browser in 'chrome','firefox') {
        $ext = Get-Content -Raw -LiteralPath "$root\extension\$browser\manifest.json" | ConvertFrom-Json
        if ($ext.version -ne $version -or $ext.manifest_version -ne 3) { throw "Unexpected $browser version." }
    }
    $published = @(Get-ChildItem -LiteralPath $root -File -Force -Recurse)
    if (!(Test-Path -LiteralPath "$root\coreclr.dll") -or !(Test-Path -LiteralPath "$root\idmLite.dll") -or
        !(Test-Path -LiteralPath "$root\IdmLite.Video.dll") -or !(Test-Path -LiteralPath "$root\IdmLite.Core.dll") -or
        @(Get-ChildItem -LiteralPath "$root\native-host" -File -Force -Recurse).Count -ne 1 -or
        $published.Name -match '^(CrashWorker\.|IdmLite\.Tests\.|config\.json|state\.db|SHA256SUMS\.txt)|\.(part|pdb|log|pfx|key|pem|cer|zip)$') {
        throw 'Expected a clean self-contained folder publication with one native host.'
    }

    $documents = @(Get-Item -LiteralPath 'Beni Oku.txt','ARKADASLAR-ICIN.txt','LICENSE','THIRD-PARTY-NOTICES.md') +
                 @(Get-ChildItem -LiteralPath 'licenses' -File -Recurse)
    if (!$OutputDirectory) { $OutputDirectory = Join-Path $PWD 'artifacts\windows' }
    $dist = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
    $filename = "idmLite-$version-win-x64-portable.zip"
    $archive = Join-Path $dist $filename
    $temp = "$archive.$([guid]::NewGuid().ToString('N')).tmp"
    $config = '{"DownloadDirectory":"Downloads"}' + [Environment]::NewLine
    $sums = [Collections.Generic.List[string]]::new()
    try {
        $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $published + $documents) {
                if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link $($file.Name)" }
                $base = if ($file.FullName.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { $root } else { $PWD.Path }
                $name = [IO.Path]::GetRelativePath($base, $file.FullName).Replace('\','/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $name,
                    [IO.Compression.CompressionLevel]::SmallestSize)
                $sums.Add(('{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $name))
            }
            Add-IdmZipText $zip 'config.json' $config
            $stream = [IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($config))
            try { $sums.Add(('{0}  config.json' -f (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.ToLowerInvariant())) }
            finally { $stream.Dispose() }
            # The embedded list covers every other file. The outer digest covers the list itself.
            Add-IdmZipText $zip 'SHA256SUMS.txt' (($sums -join [char]10) + [char]10)
        } finally { $zip.Dispose() }
        [IO.File]::Move($temp, $archive, $true)
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
    }
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $filename" | Set-Content -LiteralPath "$dist\SHA256SUMS.txt" -Encoding ascii
    [ordered]@{ archive=$filename; sha256=$hash; files=($sums.Count + 1); embeddedChecksums=$sums.Count } | ConvertTo-Json
} finally { Pop-Location }
