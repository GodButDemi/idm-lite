#requires -Version 7.0
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Native Windows is required.' }
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root 'publish\folder\win-x64\native-host'
$exe = Join-Path $dir 'IdmLite.NativeHost.exe'
if (!(Test-Path -LiteralPath $exe) -or @(Get-ChildItem -LiteralPath $dir -Recurse -File -Force).Count -ne 1) {
    throw 'Expected only the published native host, without an app.json or any DLLs.'
}
$results = Join-Path $root 'TestResults'
[void][IO.Directory]::CreateDirectory($results)
$report = [ordered]@{
    utc = [DateTimeOffset]::UtcNow.ToString('o')
    sha256 = (Get-FileHash -LiteralPath $exe).Hash
    version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
    signature = (Get-AuthenticodeSignature -LiteralPath $exe).Status.ToString()
    invalidActionRejected = $false
    missingAppConfigRejected = $false
    oversizedFrameRejected = $false
    exitedCleanly = $false
}
$start = [Diagnostics.ProcessStartInfo]::new($exe)
$start.WorkingDirectory = $dir
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$process = [Diagnostics.Process]::new()
$process.StartInfo = $start
function Read-IdmHostFrame([IO.Stream]$Stream) {
    $length = [byte[]]::new(4)
    $Stream.ReadExactly($length,0,4)
    $size = [BitConverter]::ToInt32($length,0)
    if ($size -lt 2 -or $size -gt 8192) { throw 'Invalid response length.' }
    $body = [byte[]]::new($size)
    $Stream.ReadExactly($body,0,$size)
    $reply = [Text.Encoding]::UTF8.GetString($body) | ConvertFrom-Json
    if ($reply.protocolVersion -ne 2 -or $reply.ok -ne $false) { throw 'Unexpected response.' }
    return $reply
}
try {
    if (!$process.Start()) { throw 'Unable to start native host.' }
    $inputStream = $process.StandardInput.BaseStream
    foreach ($message in '{"type":"action","action":"bad","requestId":"bad","protocolVersion":2}',
                          '{"type":"ping","requestId":"ping","protocolVersion":2}') {
        $bytes = [Text.Encoding]::UTF8.GetBytes($message)
        $inputStream.Write([BitConverter]::GetBytes([int]$bytes.Length))
        $inputStream.Write($bytes)
    }
    $inputStream.Write([BitConverter]::GetBytes([int]8193))
    $inputStream.Close()
    if (!$process.WaitForExit(20000)) { throw 'Host timed out.' }
    $outputStream = $process.StandardOutput.BaseStream
    $report.invalidActionRejected = (Read-IdmHostFrame $outputStream).requestId -ceq 'bad'
    $report.missingAppConfigRejected = (Read-IdmHostFrame $outputStream).requestId -ceq 'ping'
    $report.oversizedFrameRejected = $null -eq (Read-IdmHostFrame $outputStream).requestId
    $report.exitedCleanly = $process.ExitCode -eq 0 -and $outputStream.ReadByte() -eq -1
    if ($report.Values -contains $false) { throw 'Native framing or validation failed.' }
} finally {
    $process.Dispose()
    $report | ConvertTo-Json | Tee-Object -FilePath (Join-Path $results 'native-host.json')
}