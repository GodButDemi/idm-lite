#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedSha256,
    [Parameter(Mandatory)][string]$ResultsDirectory
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Windows is required.' }

function Expand-VerifiedVideoArchive([string]$Path, [string]$Destination, [string]$Digest) {
    # Hash and extract the same open file. Neither the ZIP nor the application is modified.
    $stream = [IO.File]::OpenRead($Path)
    try {
        if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $Digest) { throw 'ZIP SHA-256 mismatch.' }
        $stream.Position = 0
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
        try {
            $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
            foreach ($entry in $zip.Entries) {
                $key = $entry.FullName
                if (!$names.Add($key) -or $key -match '[:\\]|(^|/)\.{0,2}(/|$)|[. ](/|$)') {
                    throw "Duplicate or invalid ZIP path: $key"
                }
            }
            [IO.Compression.ZipFileExtensions]::ExtractToDirectory($zip, $Destination)
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }

    $expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($line in Get-Content -LiteralPath "$Destination\SHA256SUMS.txt" -Encoding utf8) {
        if ($line -notmatch '^([0-9a-f]{64})  (.+)$') { throw 'Invalid entry in SHA256SUMS.txt.' }
        $expected.Add($Matches[2], $Matches[1])
    }
    $count = 0
    foreach ($file in Get-ChildItem -LiteralPath $Destination -File -Recurse -Force) {
        $key = [IO.Path]::GetRelativePath($Destination, $file.FullName).Replace('\','/')
        if ($key -ceq 'SHA256SUMS.txt') { continue }
        if (!$expected.ContainsKey($key) -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne $expected[$key]) {
            throw "Missing or mismatched SHA-256 for $key"
        }
        $count++
    }
    if ($count -ne $expected.Count -or $names.Count -ne $count + 1 -or !$expected.ContainsKey('idmLite.exe')) {
        throw 'The extracted files and checksum manifest do not match exactly.'
    }
    return $count
}

function New-LocalVideoFixture([string]$Path, [string]$Encoder) {
    # Build two VOD renditions from a moving test pattern and silent AAC.
    $assets = [Collections.Generic.Dictionary[string,byte[]]]::new([StringComparer]::Ordinal)
    Push-Location -LiteralPath $Path
    try {
        foreach ($variant in 'low','high') {
            $size = if ($variant -eq 'high') { '640x360' } else { '320x180' }
            $options = @(
                '-nostdin','-v','error','-f','lavfi','-i',"testsrc2=size=$($size):rate=16",
                '-f','lavfi','-i','anullsrc','-t','8','-c:v','libx264','-preset','ultrafast',
                '-g','32','-sc_threshold','0','-c:a','aac','-f','hls','-hls_time','2',
                '-hls_playlist_type','vod','-hls_segment_filename',"$variant-%02d.ts","$variant.m3u8"
            )
            & $Encoder @options
            if ($LASTEXITCODE) { throw "FFmpeg failed while creating the $variant fixture ($LASTEXITCODE)." }
            foreach ($file in @("$variant.m3u8", "$variant-00.ts", "$variant-01.ts", "$variant-02.ts", "$variant-03.ts")) {
                $assets.Add("/$file", [IO.File]::ReadAllBytes((Join-Path $Path $file)))
            }
        }
        $master = @(
            '#EXTM3U'
            '#EXT-X-STREAM-INF:BANDWIDTH=300000,RESOLUTION=320x180'
            'low.m3u8'
            '#EXT-X-STREAM-INF:BANDWIDTH=1200000,RESOLUTION=640x360'
            'high.m3u8'
            ''
        ) -join [char]10
        $assets.Add('/master.m3u8', [Text.Encoding]::ASCII.GetBytes($master))
    } finally { Pop-Location }
    return $assets
}

function Send-LocalVideoResponse($Client, $Assets, [int]$Port) {
    # A short-lived IPv4 loopback socket avoids an administrator-only HTTP URL reservation.
    # Return only exact names from the in-memory fixture. Never open a requested path.
    try {
        $Client.ReceiveTimeout = 3000
        $Client.SendTimeout = 3000
        $connection = $Client.GetStream()
        $header = [Text.StringBuilder]::new()
        while ($header.Length -lt 16384) {
            $ch = $connection.ReadByte()
            if ($ch -lt 0) { return }
            [void]$header.Append([char]$ch)
            if ($ch -eq 10 -and $header.ToString().EndsWith("`r`n`r`n")) { break }
        }
        $lines = $header.ToString().Split("`r`n", [StringSplitOptions]::None)
        $status = '404 Not Found'
        $type = 'text/plain'
        $data = [byte[]]::new(0)
        $method = $resource = ''
        if ($lines -contains "Host: 127.0.0.1:$Port" -and $lines[0] -cmatch '^(GET|HEAD) (/\S+) HTTP/1\.[01]$') {
            $method = $Matches[1]
            $resource = $Matches[2]
            if ($Assets.ContainsKey($resource)) {
                $status = '200 OK'
                $type = if ($resource.EndsWith('.ts')) { 'video/mp2t' } else { 'application/vnd.apple.mpegurl' }
                $data = $Assets[$resource]
            }
        }
        $response = "HTTP/1.1 $status`r`nConnection: close`r`nContent-Type: $type`r`nContent-Length: $($data.Length)`r`n`r`n"
        $connection.Write([Text.Encoding]::ASCII.GetBytes($response))
        if ($method -eq 'GET' -and $data.Length) {
            $connection.Write($data)
            return $resource
        }
    } catch [IO.IOException] {
        # A probe may close early. Only a completed GET counts toward the proof.
        Write-Verbose $_.Exception.Message
    } finally { $Client.Dispose() }
}

$inputZip = Get-Item -LiteralPath $Archive
if ($inputZip.PSIsContainer -or $inputZip.Extension -ne '.zip') { throw 'Specify one local portable ZIP file.' }
$root = [IO.Path]::GetFullPath($ResultsDirectory, $PWD.Path)
$directory = [IO.Directory]::CreateDirectory($root)
if (($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-ChildItem -LiteralPath $root -Force)) {
    throw 'ResultsDirectory must be an empty, non-linked directory.'
}
$dest = Join-Path $root 'extracted'
$verified = Expand-VerifiedVideoArchive $inputZip.FullName $dest $ExpectedSha256
$encoder = (Get-Command ffmpeg.exe -CommandType Application | Select-Object -First 1).Source
$probe = (Get-Command ffprobe.exe -CommandType Application | Select-Object -First 1).Source
$fixture = [IO.Directory]::CreateDirectory((Join-Path $root 'fixture')).FullName
$assets = New-LocalVideoFixture $fixture $encoder
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$requests = [Collections.Generic.List[string]]::new()
$stderr = Join-Path $root 'video-stderr.log'
$process = $null
try {
    $listener.Start()
    $port = $listener.LocalEndpoint.Port
    $process = Start-Process -FilePath "$dest\idmLite.exe" -ArgumentList @('--video-smoke-test', "$port") `
        -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardError $stderr
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (!$process.HasExited) {
        if ($timer.Elapsed.TotalMinutes -ge 10) { throw 'Video smoke test timed out after 10 minutes.' }
        if (!$listener.Pending()) { [void]$process.WaitForExit(25); continue }
        $resource = Send-LocalVideoResponse $listener.AcceptTcpClient() $assets $port
        if ($resource) { $requests.Add($resource) }
    }
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "idmLite.exe exited with code $($process.ExitCode)." }
} catch {
    $message = $_.Exception.Message
    $detail = if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr -Raw }
    throw "Portable video launch or download failed. $message See $stderr`n$detail"
} finally {
    $listener.Stop()
    if ($process) {
        if (!$process.HasExited) {
            try { $process.Kill($true); [void]$process.WaitForExit(10000) } catch [InvalidOperationException] { }
        }
        $process.Dispose()
    }
    $requests | Set-Content -LiteralPath "$root\video-requests.log" -Encoding utf8
}

foreach ($required in $assets.Keys) {
    if (!$required.StartsWith('/low') -and !$requests.Contains($required)) {
        throw "Missing completed GET of $required. See video-requests.log and $stderr"
    }
}
if ($requests -match '^/low-.*\.ts$') { throw 'Low-quality video segments were downloaded.' }
$proof = Get-Content -LiteralPath "$root\video-smoke.json" -Raw -Encoding utf8 | ConvertFrom-Json
if ($proof.windowVisible -isnot [bool] -or !$proof.windowVisible -or $proof.smartAppControlBanner -isnot [bool]) {
    throw 'The application did not confirm a visible WPF window and report its banner state.'
}
if ($proof.status -cne 'Completed' -or $proof.url -cne "http://127.0.0.1:$port/master.m3u8") {
    throw 'The WPF report does not confirm completion from this loopback fixture.'
}
$files = @(Get-ChildItem -LiteralPath $root -File -Filter 'video-proof.*')
if ($files.Count -ne 1 -or $files[0].Extension -notin '.mp4','.mkv','.webm','.mov','.avi','.ts','.m4v','.flv') {
    throw 'Expected exactly one video-proof file with a video extension.'
}
$video = $files[0]
$hash = (Get-FileHash -LiteralPath $video.FullName).Hash.ToLowerInvariant()
if ($video.Name -cne $proof.proofFile -or $hash -ne $proof.sha256 -or !$video.Length -or $video.Length -ne $proof.downloadedBytes -or
    !$proof.filename -or [IO.Path]::GetExtension($proof.filename) -ne $video.Extension) {
    throw 'Video filename, byte count or SHA-256 differs from the application report.'
}
$size = & $probe -v error -protocol_whitelist file,pipe -select_streams v:0 -show_entries stream=width,height -of csv=s=x:p=0 $video.FullName
if ($LASTEXITCODE -or (@($size | Where-Object { $_ } | Select-Object -Unique) -join ',') -ne '640x360') {
    throw "FFprobe did not confirm the highest resolution. Result: $size"
}
$images = [ordered]@{}
foreach ($image in 'idmLite-video-dialog.png','idmLite-video-complete.png') {
    $path = Join-Path $root $image
    $png = [IO.File]::ReadAllBytes($path)
    if ($png.Length -lt 1000 -or [BitConverter]::ToString($png, 0, 8) -ne '89-50-4E-47-0D-0A-1A-0A') {
        throw "Invalid screenshot: $image"
    }
    $images[$image] = (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()
}
[ordered]@{
    status = 'Passed'
    utc = [DateTimeOffset]::UtcNow.ToString('o')
    archiveSha256 = $ExpectedSha256.ToLowerInvariant()
    filesVerified = $verified
    commit = $proof.commit
    version = $proof.version
    windowVisible = $proof.windowVisible
    smartAppControlBanner = $proof.smartAppControlBanner
    filename = $proof.filename
    resolution = '640x360'
    downloadedBytes = $video.Length
    sha256 = $hash
    requests = $requests
    screenshotSha256 = $images
} | ConvertTo-Json -Depth 4 | Tee-Object -FilePath "$root\video-portable.json"
