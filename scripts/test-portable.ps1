[CmdletBinding()]
param()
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
    $root = (Resolve-Path 'publish\folder\win-x64').Path
    [void][IO.Directory]::CreateDirectory((Join-Path $PWD 'TestResults'))
    $dest = Join-Path $PWD ("TestResults\portable-" + [guid]::NewGuid().ToString('N'))
    [IO.Compression.ZipFile]::ExtractToDirectory($file.FullName, $dest)
    $published = @(Get-ChildItem -LiteralPath $root -Recurse -File)
    $native = @(Get-ChildItem -LiteralPath "$dest\native-host" -Recurse -Force -File)
    if ($native.Count -ne 1 -or $native[0].FullName -ne "$dest\native-host\IdmLite.NativeHost.exe" -or
        (Get-ChildItem -LiteralPath $dest -Filter 'CrashWorker.*' -Recurse -Force -File)) {
        throw 'Unexpected native host payload or test dependency.'
    }
    foreach ($entry in $published) {
        $name = $entry.FullName.Substring($root.Length + 1)
        $copy = Join-Path $dest $name
        if ((Get-FileHash -LiteralPath $entry.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
            throw "Content mismatch for $name"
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
        filesVerified = $published.Count
        appSha256 = (Get-FileHash -LiteralPath $exe).Hash
        version = (Get-Item $exe).VersionInfo.ProductVersion
        hostSha256 = (Get-FileHash -LiteralPath $native[0].FullName).Hash
        hostSignature = (Get-AuthenticodeSignature -LiteralPath $native[0].FullName).Status.ToString()
        smokeExitCode = $null
        browserSmokeExitCode = $null
    }
    try {
        $app = Start-Process -FilePath $exe -ArgumentList '--smoke-test' -WorkingDirectory $dest -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\portable-stderr.log"
        if (!$app.WaitForExit(90000)) { throw 'WPF timeout.' }
        $report.smokeExitCode = $app.ExitCode
        if ($app.ExitCode) { throw 'WPF smoke test failed.' }
        $bridge = Start-Process -FilePath $exe -ArgumentList '--browser-smoke-test' -WorkingDirectory $dest -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\browser-stderr.log"
        if (!$bridge.WaitForExit(90000)) { throw 'Browser integration timeout.' }
        $report.browserSmokeExitCode = $bridge.ExitCode
        if ($bridge.ExitCode) { throw 'Host registration, native messaging or window check failed.' }
    } finally {
        $report | ConvertTo-Json | Tee-Object -FilePath 'TestResults\windows-portable.json'
    }
    Write-Output "Extracted and verified at $dest"
} finally { Pop-Location }
