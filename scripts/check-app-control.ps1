[CmdletBinding()]
param()

# No policy changes and no execution of the inspected binaries. The only output
# file is TestResults/app-control.json. Never persist raw event XML or paths.
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Native Windows is required.' }
$root = Split-Path -Parent $PSScriptRoot
$results = Join-Path $root 'TestResults'
$log = 'Microsoft-Windows-CodeIntegrity/Operational'
$owned = [regex]::new('^(?:(?:idmLite(?:\.(?:NativeHost|Core|Browser|Video|Tests))?|CrashWorker)\.(?:exe|dll)|idmLite-\d+\.\d+\.\d+-win-x64-setup\.exe)$', 'CultureInvariant,IgnoreCase')

function Get-IdmEventFields($Xml) {
    $fields = @{}
    foreach ($element in $Xml.Event.EventData.Data) {
        # Field names vary between manifest revisions, e.g. "File Name".
        $fields[($element.GetAttribute('Name') -replace '[^a-zA-Z0-9]', '')] = $element.InnerText
    }
    return $fields
}

function Get-IdmNumber($Value) {
    if ([string]$Value -match '^\d{1,10}$') { return [long]$Value }
    if ([string]$Value -match '^0x[0-9a-f]{1,8}$') { return [Convert]::ToInt64($Value, 16) }
    return $null
}

function Get-IdmSignatureEvidence([string]$Activity) {
    $guid = [guid]::Empty
    if (![guid]::TryParse($Activity, [ref]$guid) -or $guid -eq [guid]::Empty) { return }
    $key = $guid.ToString('B').ToUpperInvariant()
    $query = "*[System[(EventID=3089) and Correlation[@ActivityID='$key']]]"
    try {
        Get-WinEvent -LogName $log -FilterXPath $query -ErrorAction Stop | ForEach-Object {
            $values = Get-IdmEventFields ([xml]$_.ToXml())
            [pscustomobject]@{
                record = $_.RecordId
                totalSignatureCount = Get-IdmNumber $values.TotalSignatureCount
                signature = Get-IdmNumber $values.Signature
                signatureType = Get-IdmNumber $values.SignatureType
                validatedSigningLevel = Get-IdmNumber $values.ValidatedSigningLevel
                verificationError = Get-IdmNumber $values.VerificationError
            }
        }
    }
    catch {
        if ($_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound*') { throw }
    }
}

function New-IdmBlock($Record, $Time, [string]$Name, [string]$Policy, [string]$Status,
    [string]$FlatHash, [string]$Activity, [string]$Source) {
    if (!$owned.IsMatch([string]$Name) -or [string]$Record -notmatch '^\d{1,18}$') { return }
    $when = [DateTimeOffset]::MinValue
    if ($Time -is [datetime] -or $Time -is [DateTimeOffset]) { $when = [DateTimeOffset]$Time }
    elseif (![DateTimeOffset]::TryParse([string]$Time, [Globalization.CultureInfo]::InvariantCulture,
        [Globalization.DateTimeStyles]::None, [ref]$when)) { return }
    $hash = if ([string]$FlatHash -match '^[0-9a-f]{64}$') { $FlatHash.ToUpperInvariant() }
    $matchesOnDisk = @($files | Where-Object {
        $hash -and $_.file -eq $Name -and $_.sha256 -eq $hash
    } | ForEach-Object { $_.area })
    $guid = [guid]::Empty
    $signatures = @()
    $correlation = 'NoActivityId'
    if ([guid]::TryParse([string]$Activity, [ref]$guid) -and $guid -ne [guid]::Empty) {
        try {
            $signatures = @(Get-IdmSignatureEvidence $Activity)
            $correlation = if ($signatures.Count) { 'Matched' } else { 'NotFoundOrExpired' }
        }
        catch { $correlation = 'Unavailable' }
    }
    [pscustomobject]@{
        source = $Source
        record = [long]$Record
        utc = $when.UtcDateTime.ToString('o')
        file = $Name
        policy = if ($Policy -match '^VerifiedAndReputableDesktop(Evaluation)?$') { $Policy } else { 'Other' }
        status = if ($Status -match '^0x[0-9a-f]{1,8}$') { $Status }
        sha256Flat = $hash
        sameHashAreas = $matchesOnDisk
        activityId = if ($guid -ne [guid]::Empty) { $guid.ToString('D') }
        correlation = $correlation
        events3089 = $signatures
    }
}

$sac = 'Unknown'
try {
    $mode = [Microsoft.Win32.Registry]::GetValue('HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\CI\Policy',
        'VerifiedAndReputablePolicyState', $null)
    if ($null -ne $mode) {
        $sac = switch ($mode) { 0 { 'Off' } 1 { 'On' } 2 { 'Evaluation' } default { 'Unknown' } }
    }
}
catch { $sac = 'Unavailable' }

$areas = [ordered]@{
    app = 'publish\folder\win-x64'
    native = 'publish\folder\win-x64\native-host'
    setup = 'artifacts\windows'
    tests = 'tests\IdmLite.Tests\bin\Release\net8.0'
    debugTests = 'tests\IdmLite.Tests\bin\Debug\net8.0'
}
$files = @(foreach ($area in $areas.Keys) {
    $directory = Join-Path $root $areas[$area]
    if (!(Test-Path -LiteralPath $directory -PathType Container)) { continue }
    foreach ($file in Get-ChildItem -LiteralPath $directory -File) {
        if (!$owned.IsMatch($file.Name) -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue }
        $hash = $null
        $signature = 'Unavailable'
        try {
            $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash
            $signature = (Get-AuthenticodeSignature -LiteralPath $file.FullName).Status.ToString()
        }
        catch { $signature = 'Unavailable' }
        [pscustomobject]@{ area = $area; file = $file.Name; sha256 = $hash; authenticode = $signature }
    }
})

# Event filenames may start with a volume device rather than a drive letter.
# Keep only owned basenames within this checkout or an exact current file hash.
$suffix = $root.Substring([IO.Path]::GetPathRoot($root).Length - 1).TrimEnd('\') + '\'
$history = [Collections.Generic.List[object]]::new()
$readStatus = 'Read'
try {
    Get-WinEvent -FilterHashtable @{LogName=$log; Id=3077} -ErrorAction Stop | ForEach-Object {
        $xml = [xml]$_.ToXml()
        $fields = Get-IdmEventFields $xml
        $path = [string]$fields.FileName
        $name = ($path -split '\\')[-1]
        if ($owned.IsMatch($name)) {
            $volumePath = $path -replace '^\\Device\\[^\\]+', ''
            $inProject = $path.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase) -or
                $volumePath.StartsWith($suffix, [StringComparison]::OrdinalIgnoreCase)
            if ($inProject -or ($fields.SHA256FlatHash -and $fields.SHA256FlatHash -in $files.sha256)) {
                $entry = New-IdmBlock $_.RecordId $_.TimeCreated.ToString('o') $name $fields.PolicyName $fields.Status $fields.SHA256FlatHash $xml.Event.System.Correlation.ActivityID 'LiveLog'
                if ($entry) { $history.Add($entry) }
            }
        }
    }
}
catch {
    $readStatus = if ($_.FullyQualifiedErrorId -like 'NoMatchingEventsFound*') { 'NoRetained3077' } else { 'UnavailableOrPartial' }
}

# These optional snapshots contain earlier project-only 3077 evidence. Never
# infer unsigned status or fabricate a 3089 when the original events rolled off.
foreach ($snapshot in 'windows-policy.json', 'browser-windows-policy.json') {
    $inputFile = Join-Path $results $snapshot
    if (!(Test-Path -LiteralPath $inputFile -PathType Leaf)) { continue }
    try {
        foreach ($old in (Get-Content -LiteralPath $inputFile -Raw | ConvertFrom-Json)) {
            if ($old.Record -in $history.record) { continue }
            $entry = New-IdmBlock $old.Record $old.Time $old.File $old.Policy $old.Status $old.SHA256 $old.ActivityID 'SavedSnapshot'
            if ($entry) { $history.Add($entry) }
        }
    }
    catch { Write-Warning 'An optional policy snapshot could not be parsed.' }
}

$report = [ordered]@{
    utc = [datetime]::UtcNow.ToString('o')
    smartAppControl = $sac
    codeIntegrity = $readStatus
    files = $files
    events3077 = @($history | Sort-Object utc -Descending)
    note = 'Only SHA256 flat hash matches link a block to current file signatures. Missing or expired evidence is inconclusive.'
}
[void][IO.Directory]::CreateDirectory($results)
$outFile = Join-Path $results 'app-control.json'
foreach ($target in $results, $outFile) {
    if ((Test-Path -LiteralPath $target) -and ((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Refusing a redirected report destination.'
    }
}
$json = $report | ConvertTo-Json -Depth 8
[IO.File]::WriteAllText($outFile, $json, [Text.UTF8Encoding]::new($false))
$json
