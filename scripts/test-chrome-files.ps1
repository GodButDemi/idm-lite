#requires -Version 7.4
# This CI check sends Chrome's native messages to the installed launcher. It
# never clicks the Add dialog, requests a remote file or changes user settings.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$DesktopFolder,
    [Parameter(Mandatory)][ValidateSet('fresh','moved')][string]$Stage
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or !$env:RUNNER_TEMP) {
    throw 'Run only on the disposable Windows Actions runner.'
}
$desktop = (Get-Item -LiteralPath (Join-Path $DesktopFolder 'idmLite.exe')).FullName
if (![IO.Path]::GetDirectoryName($desktop).StartsWith(
        ([IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\') + '\'), [StringComparison]::OrdinalIgnoreCase) -or
        (Get-Process -Name idmLite -ErrorAction SilentlyContinue)) { throw 'Expected an isolated desktop.' }

$installed = Join-Path $env:LOCALAPPDATA 'idmLiteVideo'
$name = 'com.idmlite.files.portable'
$manifest = Join-Path $installed "yerel\$name.json"
$registered = (Get-Item -LiteralPath "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$name").GetValue('')
$info = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$launcher = Join-Path $installed 'yerel\dosya.cmd'
if ($registered -ne $manifest -or $info.name -cne $name -or $info.path -ne $launcher -or
    $info.type -cne 'stdio' -or @($info.allowed_origins).Count -ne 1 -or
    $info.allowed_origins[0] -cnotmatch '^chrome-extension://[a-p]{32}/$' -or
    $launcher -match '[&|<>^%!"()\x00-\x1f]' -or !(Test-Path -LiteralPath $launcher -PathType Leaf)) {
    throw 'Unexpected Chrome files registration.'
}

function Invoke-IdmFilesRequest([hashtable]$Message) {
    $Message.protocolVersion = 2
    $Message.requestId = [guid]::NewGuid().ToString()
    $data = [Text.Encoding]::UTF8.GetBytes(($Message | ConvertTo-Json -Compress))
    $inputStream.Write([BitConverter]::GetBytes([int]$data.Length))
    $inputStream.Write($data)
    $inputStream.Flush()
    $timeout = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(15))
    try {
        $header = [byte[]]::new(4)
        [void]$outputStream.ReadExactlyAsync($header,0,4,$timeout.Token).AsTask().WaitAsync($timeout.Token).GetAwaiter().GetResult()
        $length = [BitConverter]::ToInt32($header,0)
        if ($length -lt 2 -or $length -gt 262144) { throw 'Invalid frame length.' }
        $body = [byte[]]::new($length)
        [void]$outputStream.ReadExactlyAsync($body,0,$length,$timeout.Token).AsTask().WaitAsync($timeout.Token).GetAwaiter().GetResult()
        $reply = [Text.Encoding]::UTF8.GetString($body) | ConvertFrom-Json
        if ($reply.protocolVersion -ne 2 -or $reply.requestId -cne $Message.requestId -or $reply.ok -isnot [bool]) {
            throw 'Unexpected reply or mismatched request ID.'
        }
        return $reply
    } finally { $timeout.Dispose() }
}

$start = [Diagnostics.ProcessStartInfo]::new($env:ComSpec)
$start.Arguments = '/d /s /c ""{0}" "{1}""' -f $launcher,$info.allowed_origins[0]
$start.WorkingDirectory = Split-Path -Parent $launcher
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$report = [ordered]@{
    stage = $Stage
    launcher = 'dosya.cmd'
    passivePing = $false
    addDialogAcknowledged = $false
    launchedExpectedDesktop = $false
    listWhileRunning = $false
    invalidSchemeRejected = $false
}
$process = [Diagnostics.Process]::Start($start)
try {
    $inputStream = $process.StandardInput.BaseStream
    $outputStream = $process.StandardOutput.BaseStream
    $ping = Invoke-IdmFilesRequest @{type='ping'}
    $report.passivePing = $ping.ok -and $ping.appRunning -eq $false -and !(Get-Process -Name idmLite -ErrorAction SilentlyContinue)
    if (!$report.passivePing) { throw 'Passive ping must leave the desktop closed.' }

    # The WPF dispatcher acknowledges only after AddDialog.IsVisible.
    $url = 'https://example.invalid/deneme.zip'
    $ack = Invoke-IdmFilesRequest @{
        type='addDownload'; url=$url; finalUrl=$url; referrer='https://example.invalid/'
        suggestedFilename='Deneme öç.zip'; cookieHeader=''; userAgent='Chrome CI fixture'
        contentType='application/zip'; totalBytes=131072
    }
    $report.addDialogAcknowledged = $ack.ok -and $ack.appRunning -eq $true
    $report.launchedExpectedDesktop = @(Get-Process -Name idmLite | Where-Object Path -EQ $desktop).Count -eq 1
    $list = Invoke-IdmFilesRequest @{type='list'}
    $report.listWhileRunning = $list.ok -and $list.appRunning -eq $true -and $list.downloads -is [array]
    $rejected = Invoke-IdmFilesRequest @{type='addDownload'; url='file:///invalid.zip'}
    $report.invalidSchemeRejected = !$rejected.ok
    $inputStream.Close()
    if (!$process.WaitForExit(10000) -or $process.ExitCode -ne 0 -or $report.Values -contains $false) {
        throw 'Portable Chrome files integration failed.'
    }
} finally {
    if (!$process.HasExited) { $process.Kill($true); $process.WaitForExit() }
    $process.Dispose()
    foreach ($app in (Get-Process -Name idmLite -ErrorAction SilentlyContinue | Where-Object Path -EQ $desktop)) {
        $app.Kill()
        if (!$app.WaitForExit(10000)) { throw 'Test desktop did not exit.' }
    }
    $report | ConvertTo-Json | Tee-Object -FilePath "TestResults/chrome-files-$Stage.json"
}
