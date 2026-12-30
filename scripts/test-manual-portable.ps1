#requires -Version 7.0
[CmdletBinding()]
param([switch]$WithoutBrowser, [string]$ArchivePath, [string]$ExpectedCommit = $env:GITHUB_SHA)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'This check requires Windows.' }
$repo = Split-Path -Parent $PSScriptRoot
$results = Join-Path $repo 'TestResults'
[void][IO.Directory]::CreateDirectory($results)
if ((Get-Item -LiteralPath $results).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Unexpected TestResults link.'
}
$mode = if ($WithoutBrowser) { 'manual-without-browser' } else { 'manual-full' }
$prefix = Join-Path $results $mode
$report = [ordered]@{
    utc = [DateTimeOffset]::UtcNow.ToString('o')
    mode = $mode
    smartAppControl = 'Unknown'
    archiveSha256 = $null
    filesVerified = 0
    browserRemovedFromTestCopy = $false
    browserAvailable = $null
    browserStatus = $null
    browserNoticeVisible = $null
    windowVisible = $null
    smartAppControlBanner = $null
    commit = $null
    exitCode = $null
    blockedFile = $null
    has0x800711C7 = $false
    downloadedBytes = $null
    sha256 = $null
    screenshotSha256 = $null
    stage = 'Archive'
    status = 'Failed'
}
try {
    try {
        $policy = Get-ItemPropertyValue -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -Name VerifiedAndReputablePolicyState
        $report.smartAppControl = switch ($policy) { 0 {'Off'} 1 {'On'} 2 {'Evaluation'} default {'Unknown'} }
    } catch { $report.smartAppControl = 'Unavailable' }
    if (!$ArchivePath) { $ArchivePath = Join-Path $repo 'artifacts\windows' }
    $archive = Get-Item -LiteralPath $ArchivePath
    if ($archive.PSIsContainer) {
        $files = @(Get-ChildItem -LiteralPath $archive.FullName -File -Filter '*-portable.zip')
        if ($files.Count -ne 1) { throw 'Specify the path of exactly one portable ZIP.' }
        $archive = $files[0]
    }
    if ($archive.Extension -ne '.zip') { throw 'A ZIP file is required.' }
    $report.archiveSha256 = (Get-FileHash -LiteralPath $archive.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $outer = Get-Content -LiteralPath (Join-Path $archive.DirectoryName 'SHA256SUMS.txt') -Encoding utf8
    if (@($outer) -notcontains "$($report.archiveSha256)  $($archive.Name)") { throw 'ZIP checksum mismatch.' }

    $report.stage = 'Extract and verify'
    $run = (New-Item -ItemType Directory -Path (Join-Path $results "$mode-$([guid]::NewGuid().ToString('N'))")).FullName
    $dest = Join-Path $run 'extracted'
    [IO.Compression.ZipFile]::ExtractToDirectory($archive.FullName, $dest)
    $expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($line in Get-Content -LiteralPath "$dest\SHA256SUMS.txt" -Encoding utf8) {
        if ($line -notmatch '^([0-9a-f]{64})  (.+)$') { throw 'Malformed internal checksum.' }
        $expected.Add($Matches[2], $Matches[1])
    }
    foreach ($entry in Get-ChildItem -LiteralPath $dest -File -Recurse -Force) {
        $key = [IO.Path]::GetRelativePath($dest, $entry.FullName).Replace('\','/')
        if ($key -ceq 'SHA256SUMS.txt') { continue }
        if (!$expected.ContainsKey($key) -or $expected[$key] -ne (Get-FileHash -LiteralPath $entry.FullName).Hash) {
            throw 'An extracted file is missing from the manifest or has the wrong checksum.'
        }
        $report.filesVerified++
    }
    if ($report.filesVerified -ne $expected.Count -or !$expected.ContainsKey('idmLite.exe') -or
        !$expected.ContainsKey('IdmLite.Browser.dll')) { throw 'Incomplete portable archive.' }
    foreach ($name in 'manual-smoke.json','manual-proof.bin','idmLite-manual.png') {
        if (Test-Path -LiteralPath (Join-Path $dest $name)) { throw 'The ZIP contains old test evidence.' }
    }
    if ($WithoutBrowser) {
        $report.stage = 'Isolate browser assembly'
        $source = (Resolve-Path -LiteralPath "$dest\IdmLite.Browser.dll").Path
        $holding = (New-Item -ItemType Directory -Path (Join-Path $run 'held-out')).FullName
        if ($source -ne (Join-Path $run 'extracted\IdmLite.Browser.dll') -or
            $holding -ne (Join-Path $run 'held-out') -or
            (Get-Item -LiteralPath $source).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'Unexpected extraction layout.'
        }
        Move-Item -LiteralPath $source -Destination $holding
        if (Test-Path -LiteralPath $source) { throw 'Could not isolate the browser assembly.' }
        $report.browserRemovedFromTestCopy = $true
    }

    $report.stage = 'Launch'
    $stderr = Join-Path $run 'stderr.log'
    $process = Start-Process -FilePath "$dest\idmLite.exe" -ArgumentList '--manual-smoke-test' -WorkingDirectory $dest -WindowStyle Hidden -RedirectStandardError $stderr -PassThru
    $report.stage = 'Manual download'
    if (!$process.WaitForExit(90000)) { throw 'Manual smoke check timed out.' }
    $report.exitCode = $process.ExitCode
    if ($process.ExitCode -ne 0) { throw 'Manual download failed.' }

    $report.stage = 'Verify download'
    $proof = Get-Content -LiteralPath "$dest\manual-smoke.json" -Raw -Encoding utf8 | ConvertFrom-Json
    if ($proof.browserAvailable -isnot [bool]) { throw 'Missing browser availability result.' }
    $report.browserAvailable = $proof.browserAvailable
    $report.browserStatus = $proof.browserStatus
    $report.browserNoticeVisible = $proof.browserNoticeVisible
    $report.smartAppControlBanner = $proof.smartAppControlBanner
    $report.windowVisible = $proof.windowVisible
    $report.commit = $proof.commit
    if (!$proof.windowVisible -or $proof.browserNoticeVisible -eq $proof.browserAvailable) {
        throw 'Window or browser warning state mismatch.'
    }
    if ($ExpectedCommit -and ($ExpectedCommit -notmatch '^[a-f0-9]{40}$' -or $proof.commit -ne $ExpectedCommit.Substring(0,8))) {
        throw 'Expected the selected commit.'
    }
    if ($WithoutBrowser -and $report.browserAvailable) { throw 'Browser dependency unexpectedly available.' }
    $file = Get-Item -LiteralPath "$dest\manual-proof.bin"
    $report.downloadedBytes = $file.Length
    $report.sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($file.Length -ne 131072 -or $file.Length -ne $proof.downloadedBytes -or
        $report.sha256 -ne 'feb1e4409d009e0ec502eaabe321f86b5197a881e9b765252ec8a75d6957596d' -or
        $proof.sha256 -notmatch '^[a-f0-9]{64}$' -or $report.sha256 -ne $proof.sha256) {
        throw 'Download size or SHA-256 mismatch.'
    }
    $report.stage = 'Verify screenshot'
    $png = Join-Path $dest 'idmLite-manual.png'
    $bytes = [IO.File]::ReadAllBytes($png)
    if ($bytes.Length -lt 45 -or [BitConverter]::ToString($bytes,0,8) -ne '89-50-4E-47-0D-0A-1A-0A' -or
        [Text.Encoding]::ASCII.GetString($bytes,$bytes.Length - 8,4) -ne 'IEND') { throw 'Invalid screenshot.' }
    Copy-Item -LiteralPath $png -Destination "$prefix.png" -Force
    $report.screenshotSha256 = (Get-FileHash -LiteralPath "$prefix.png").Hash
    $report.stage = 'Complete'
    $report.status = 'Passed'
} catch {
    if ($report.stage -in 'Launch','Manual download') {
        # Inspect errors locally. Never copy exception messages or paths to the public report.
        $details = $_.Exception.ToString()
        if (Test-Path -LiteralPath $stderr) { $details += Get-Content -LiteralPath $stderr -Raw }
        for ($ex = $_.Exception; $ex; $ex = $ex.InnerException) {
            if ($ex.HResult.ToString('X8') -eq '800711C7' -or $ex.NativeErrorCode -eq 4551) {
                $report.has0x800711C7 = $true
            }
        }
        if ($details -match '0x800711c7' -or $report.exitCode -eq -2147020345) { $report.has0x800711C7 = $true }
        if ($report.has0x800711C7 -or $details -match 'Uygulama Denetimi ilkesi|App(?:lication)? Control policy|0xc0e90002') {
            $report.status = 'Blocked'
            if ($report.stage -eq 'Launch') { $report.blockedFile = 'idmLite.exe' }
            elseif ($details -match '\b((?:Microsoft\.Data\.Sqlite|idmLite(?:\.(?:Core|Browser|Video|NativeHost))?)\.(?:dll|exe))\b') {
                $report.blockedFile = $Matches[1]
            }
        }
    }
    throw "Manual portable check $($report.status) during $($report.stage). See TestResults/$mode.json."
} finally {
    $report | ConvertTo-Json | Tee-Object -FilePath "$prefix.json"
}
