[CmdletBinding()]
param([switch]$RequireManifest, [switch]$ArchiveOnly, [switch]$SkipBrowserSmoke)
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Native Windows is required.' }
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dist = 'artifacts\windows'
    $archive = @(Get-ChildItem -LiteralPath $dist -File -Filter '*-portable.zip')
    if ($archive.Count -ne 1) { throw 'Expected one ZIP.' }
    $file = $archive[0]
    $sum = (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ((Get-Content "$dist\SHA256SUMS.txt") -notcontains "$sum  $($file.Name)") { throw 'ZIP digest mismatch.' }
    if ($ArchiveOnly) { $RequireManifest = $true }
    [void][IO.Directory]::CreateDirectory((Join-Path $PWD 'TestResults'))
    $dest = Join-Path $PWD ("TestResults\portable-" + [guid]::NewGuid().ToString('N'))
    [IO.Compression.ZipFile]::ExtractToDirectory($file.FullName, $dest)
    $extracted = @(Get-ChildItem -LiteralPath $dest -Recurse -Force -File)
    $manifest = Join-Path $dest 'SHA256SUMS.txt'
    $manifestHash = $null
    $hashes = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    if (Test-Path -LiteralPath $manifest -PathType Leaf) {
        $manifestHash = (Get-FileHash -LiteralPath $manifest).Hash
        foreach ($line in Get-Content -LiteralPath $manifest -Encoding utf8) {
            if ($line -notmatch '^([a-fA-F0-9]{64})  (.+)$') { throw 'Invalid SHA256SUMS.txt entry.' }
            $hashes.Add($Matches[2], $Matches[1])
        }
        if ($hashes.Count -ne ($extracted.Count - 1)) { throw 'Incomplete or extra checksum entries.' }
        # Only open files from the extracted tree, never paths supplied by the manifest.
        foreach ($entry in $extracted) {
            if ($entry.FullName -eq $manifest) { continue }
            $name = [IO.Path]::GetRelativePath($dest, $entry.FullName).Replace('\','/')
            if (!$hashes.ContainsKey($name) -or $hashes[$name] -ne (Get-FileHash -LiteralPath $entry.FullName).Hash) {
                throw "Missing or incorrect SHA-256 for $name."
            }
        }
    } elseif ($RequireManifest) { throw 'The portable archive must include SHA256SUMS.txt.' }
    if ($RequireManifest) {
        foreach ($required in 'Beni Oku.txt','ARKADASLAR-ICIN.txt','LICENSE','THIRD-PARTY-NOTICES.md','config.json',
                'idmLite.exe','idmLite.dll','IdmLite.Core.dll','IdmLite.Video.dll','coreclr.dll','native-host/IdmLite.NativeHost.exe',
                'extension/chrome/manifest.json','extension/firefox/manifest.json') {
            if (!$hashes.ContainsKey($required)) { throw "Missing portable file $required." }
        }
    }
    $native = @(Get-ChildItem -LiteralPath "$dest\native-host" -Recurse -Force -File)
    if ($native.Count -ne 1 -or $native[0].FullName -ne "$dest\native-host\IdmLite.NativeHost.exe" -or
        (Get-ChildItem -LiteralPath $dest -Filter 'CrashWorker.*' -Recurse -Force -File)) {
        throw 'Unexpected native host payload or test dependency.'
    }
    $published = @()
    if (!$ArchiveOnly) {
        $root = (Resolve-Path 'publish\folder\win-x64').Path
        $published = @(Get-ChildItem -LiteralPath $root -Recurse -File)
        foreach ($entry in $published) {
            $name = $entry.FullName.Substring($root.Length + 1)
            $copy = Join-Path $dest $name
            if ((Get-FileHash -LiteralPath $entry.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
                throw "Content mismatch for $name"
            }
        }
    }
    $config = Get-Content "$dest\config.json" -Raw | ConvertFrom-Json
    if ($config.DownloadDirectory -ne 'Downloads') { throw 'Missing portable configuration.' }
    $exe = Join-Path $dest 'idmLite.exe'
    $report = [ordered]@{
        utc = [DateTimeOffset]::UtcNow.ToString('o')
        windows = [Environment]::OSVersion.VersionString
        archive = $file.Name
        sha256 = $sum
        archiveFiles = $extracted.Count
        filesVerified = if ($manifestHash) { $hashes.Count } else { $published.Count }
        manifestSha256 = $manifestHash
        publishedFilesCompared = $published.Count
        extractedFolder = Split-Path $dest -Leaf
        appSha256 = (Get-FileHash -LiteralPath $exe).Hash
        version = (Get-Item $exe).VersionInfo.ProductVersion
        hostSha256 = (Get-FileHash -LiteralPath $native[0].FullName).Hash
        hostSignature = (Get-AuthenticodeSignature -LiteralPath $native[0].FullName).Status.ToString()
        smokeExitCode = $null
        screenshotExitCode = $null
        screenshotSha256 = $null
        browserSmokeExitCode = $null
        browserSmokeRequested = !$SkipBrowserSmoke
    }
    try {
        $app = Start-Process -FilePath $exe -ArgumentList '--smoke-test' -WorkingDirectory $dest -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\portable-stderr.log"
        if (!$app.WaitForExit(90000)) { throw 'WPF timeout.' }
        $report.smokeExitCode = $app.ExitCode
        if ($app.ExitCode) { throw 'WPF smoke test failed.' }
        if ($RequireManifest) {
            # SavePreviewAsync opens and renders the actual WPF window with isolated sample data.
            $preview = Join-Path $dest 'idmLite-preview.png'
            if (Test-Path -LiteralPath $preview) { throw 'A preview must be created by this run.' }
            $shot = Start-Process -FilePath $exe -ArgumentList '--screenshot' -WorkingDirectory $dest -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\preview-stderr.log"
            if (!$shot.WaitForExit(90000)) { throw 'WPF preview timeout.' }
            $report.screenshotExitCode = $shot.ExitCode
            if ($shot.ExitCode) { throw 'WPF preview failed.' }
            $bytes = [IO.File]::ReadAllBytes($preview)
            if ($bytes.Length -lt 45 -or [BitConverter]::ToString($bytes, 0, 8) -ne '89-50-4E-47-0D-0A-1A-0A' -or
                [Text.Encoding]::ASCII.GetString($bytes, $bytes.Length - 8, 4) -ne 'IEND') {
                throw 'Expected a complete PNG rendered by idmLite.'
            }
            $report.screenshotSha256 = (Get-FileHash -LiteralPath $preview).Hash
            Copy-Item -LiteralPath $preview -Destination "$PWD\TestResults\idmLite-preview.png" -Force
        }
        if (!$SkipBrowserSmoke) {
            $bridge = Start-Process -FilePath $exe -ArgumentList '--browser-smoke-test' -WorkingDirectory $dest -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\browser-stderr.log"
            if (!$bridge.WaitForExit(90000)) { throw 'Browser integration timeout.' }
            $report.browserSmokeExitCode = $bridge.ExitCode
            if ($bridge.ExitCode) { throw 'Host registration, native messaging or window check failed.' }
        }
    } finally {
        $report | ConvertTo-Json | Tee-Object -FilePath 'TestResults\windows-portable.json'
    }
    Write-Output "Extracted and verified at $dest"
} finally { Pop-Location }
