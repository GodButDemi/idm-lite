<#
.SYNOPSIS
Classifies Release TRX rows without changing the test outcome or re-running tests.
.EXAMPLE
./scripts/classify-release-tests.ps1 -BeforeTrx ./TestResults/before.trx -AfterTrx ./TestResults/after.trx
.DESCRIPTION
Use -AppControl and -AfterAppControl for the corresponding saved check-app-control.ps1
snapshots. Each defaults to app-control.json beside its TRX. Test parameters, paths,
machine names, stdout and stack traces are not exported. No report grants a release.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BeforeTrx,
    [string]$AfterTrx,
    [string]$AppControl,
    [string]$AfterAppControl,
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'TestResults')
)
$ErrorActionPreference = 'Stop'
$policyPattern = '(?i)\b0x800711c7\b|\b0xc0e90002\b|\bWin32Exception\s*\(4551\)|(?:application|app) control policy (?:has )?blocked|blocked by (?:an? )?(?:application|app) control policy|Uygulama Denetimi ilkesi bu dosyayı engelledi'
$binaryPattern = '(?i)(?<![\w.-])(?:IdmLite(?:\.[A-Za-z0-9]+)*|CrashWorker|testhost(?:\.[A-Za-z0-9]+)*|dotnet)\.(?:dll|exe)\b'

function Get-IdmTime($Value) {
    if ($Value -is [datetime] -or $Value -is [DateTimeOffset]) { return ([DateTimeOffset]$Value).UtcDateTime }
    return [DateTimeOffset]::Parse([string]$Value, [Globalization.CultureInfo]::InvariantCulture).UtcDateTime
}

function Get-IdmSafeError([string]$Text) {
    # Preserve the exception, HRESULT and assertion wrapper. Omit machine-specific
    # filenames outside the project, paths, URL query strings and credentials.
    $lines = foreach ($line in ($Text -split '\r?\n')) {
        if ($line -match '(?i)\b(?:cookie(?:header)?|password|authorization|api[-_]?key|token|secret)\b\s*[:=]') {
            '[redacted]'
            continue
        }
        $value = $line -replace "(?i)'[^']*[\\/]($binaryPattern)'", '''$1'''
        $value = $value -replace '(?i)\b(?:https?|ftp|file)://\S+', '[url]'
        $value = $value -replace "(?:[a-zA-Z]:[\\/]|\\\\|(?<!\w)/)[^'\x22\r\n]*", '[path]'
        $value = $value -replace '[\w.+-]+@[\w.-]+', '[email]'
        $value = $value -replace '[\x00-\x08\x0b-\x1f\x60]', ''
        $value.TrimEnd()
    }
    return ($lines -join [Environment]::NewLine).Trim()
}

function Get-IdmVerdict([string]$Text) {
    $policyLine = ($Text -split '\r?\n' | Where-Object { $_ -match $policyPattern } | Select-Object -First 1)
    $category = 'unclear'
    $scope = $null
    $binary = $null
    if ($policyLine -and $Text -match 'FileLoadException|Win32Exception|could not load|blocked|engelledi') {
        $category = 'policyBlocked'
        $binary = [regex]::Match($policyLine, $binaryPattern).Value
        if (!$binary) { $binary = [regex]::Match($Text, $binaryPattern).Value }
        $scope = switch -Regex ($binary) {
            '^testhost.*\.exe$' { 'testHostProcess'; break }
            '^dotnet\.exe$'    { 'dotnetProcess'; break }
            '^IdmLite\.Tests\.dll$' { 'testAssembly'; break }
            '^CrashWorker\.'   { 'childWorker'; break }
            '\.dll$'          { 'dependency'; break }
            default           { 'unknown' }
        }
    }
    elseif (!$policyLine -and $Text -notmatch 'FileLoadException|FileNotFoundException|UnauthorizedAccessException|TimeoutException|IOException|SocketException|Win32Exception|BadImageFormatException' -and
        $Text -match '(?m)^\s*(?:Assert\.\w+\(.*?\) Failure|Xunit\.Sdk\.\w+Exception|System\.(?:NullReference|IndexOutOfRange|Argument(?:Null|OutOfRange)?|DivideByZero|InvalidCast)Exception)') {
        # A test failed its assertion or raised a concrete code exception.
        # This alone cannot establish whether the test or the product is defective.
        $category = 'realFailure'
    }
    [pscustomobject]@{
        category = $category
        scope = $scope
        file = $binary
        wrapped = [bool]($policyLine -and $Text -match 'Assert\.Throws\w*\(')
        message = Get-IdmSafeError $Text
    }
}

function Get-IdmEvidence($Snapshot, $Start, $End, $Files, $Area) {
    foreach ($event in $Snapshot.events3077) {
        if (!$event -or $event.file -notin $Files -or [string]$event.record -notmatch '^\d+$') { continue }
        $utc = Get-IdmTime $event.utc
        if ($utc -lt $Start -or $utc -gt $End) { continue }
        # Only the flat hash can be compared with the whole-file SHA-256.
        $hash = if ($event.sha256Flat -match '^[a-fA-F0-9]{64}$') { $event.sha256Flat }
        $match = $Snapshot.files | Where-Object {
            $hash -and $_.area -eq $Area -and $_.file -eq $event.file -and $_.sha256 -eq $hash
        } | Select-Object -First 1
        $signatures = @(foreach ($sig in $event.events3089) {
            if ($sig -and [string]$sig.record -match '^\d+$') {
                [pscustomobject]@{
                    record = [long]$sig.record
                    count = if ($null -ne $sig.totalSignatureCount) { [int]$sig.totalSignatureCount }
                    verificationError = if ($null -ne $sig.verificationError) { [int]$sig.verificationError }
                }
            }
        })
        [pscustomobject]@{
            record = [long]$event.record
            utc = $utc.ToString('o')
            file = [string]$event.file
            policy = if ($event.policy -match '^VerifiedAndReputableDesktop(Evaluation)?$') { $event.policy } else { 'Other' }
            status = if ($event.status -match '^0x[0-9a-f]+$') { $event.status }
            sha256Flat = $hash
            sameHashAsTestBinary = [bool]$match
            authenticode = if ($match -and $match.authenticode -match '^\w+$') { $match.authenticode }
            events3089 = $signatures
        }
    }
}

function Get-IdmCounts($Rows) {
    [pscustomobject]@{
        total = $Rows.Count
        passed = @($Rows | Where-Object category -eq 'passed').Count
        policyBlocked = @($Rows | Where-Object category -eq 'policyBlocked').Count
        realFailure = @($Rows | Where-Object category -eq 'realFailure').Count
        unclear = @($Rows | Where-Object category -eq 'unclear').Count
    }
}

function Read-IdmRun([string]$Trx, [string]$Evidence) {
    $path = (Get-Item -LiteralPath $Trx).FullName
    $doc = [xml]::new()
    $doc.XmlResolver = $null
    $doc.Load($path)
    $run = $doc.TestRun
    if (!$run.ResultSummary.Counters) { throw 'Invalid TRX. Missing result counters.' }
    $start = Get-IdmTime $run.Times.start
    $end = Get-IdmTime $run.Times.finish
    if (!$Evidence) { $Evidence = Join-Path (Split-Path -Parent $path) 'app-control.json' }
    $snapshot = if (Test-Path -LiteralPath $Evidence -PathType Leaf) {
        Get-Content -LiteralPath $Evidence -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    $methods = @{}
    $area = 'tests'
    foreach ($test in $run.TestDefinitions.UnitTest) {
        if (!$test) { continue }
        if ($test.storage -match '[\\/]bin[\\/]Debug[\\/]') { $area = 'debugTests' }
        $methods[$test.id] = $test.TestMethod
    }
    $errors = [Collections.Generic.List[object]]::new()
    $rows = @(foreach ($row in $run.Results.UnitTestResult) {
        if (!$row) { continue }
        $method = $methods[$row.testId]
        $class = [string]$method.className
        $name = if ($method) { $method.GetAttribute('name') }
        if (!$name -or !$class) {
            $parts = ($row.testName -split '\(')[0] -split '\.'
            $name = $parts[-1]
            $class = if ($parts.Count -gt 1) { $parts[0..($parts.Count-2)] -join '.' } else { 'Unknown' }
        }
        $category = 'passed'
        $errorId = $null
        if ($row.outcome -ne 'Passed') {
            $message = [string]$row.Output.ErrorInfo.Message
            if (!$message) { $message = 'No test exception was recorded.' }
            $diagnosis = Get-IdmVerdict $message
            $category = $diagnosis.category
            $existing = $errors | Where-Object { $_.message -ceq $diagnosis.message } | Select-Object -First 1
            if (!$existing) {
                $errorId = 'E{0:D2}' -f ($errors.Count + 1)
                $existing = $diagnosis | Select-Object @{n='id';e={$errorId}}, @{n='count';e={0}}, *
                $errors.Add($existing)
            }
            $existing.count++
            $errorId = $existing.id
        }
        [pscustomobject]@{
            testId = ([guid]$row.testId).ToString('D')
            class = $class -replace '[^\w.+]', ''
            method = $name -replace '[^\w.]', ''
            outcome = $row.outcome -replace '[^\w]', ''
            category = $category
            errorId = $errorId
        }
    })
    $summary = $run.ResultSummary
    $counts = Get-IdmCounts $rows
    $classes = @(foreach ($group in ($rows | Group-Object class | Sort-Object Name)) {
        [pscustomobject]@{ class = $group.Name; counts = Get-IdmCounts $group.Group }
    })
    $runError = $null
    if (!$rows.Count -or $summary.outcome -eq 'Aborted') {
        $summaryLines = $summary.InnerText -split '\r?\n'
        $block = $summaryLines | Where-Object { $_ -match $policyPattern } | Select-Object -First 1
        if ($block) {
            # A discovery error is run-level evidence, never a fabricated test row.
            $runError = Get-IdmVerdict (($block -split '(?<=\))No test is available')[0])
        }
    }
    $blockedFiles = @($errors | Where-Object file | ForEach-Object file)
    if ($runError.file) { $blockedFiles += $runError.file }
    $events = @(Get-IdmEvidence $snapshot $start $end $blockedFiles $area)
    [pscustomobject]@{
        trxSha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        startUtc = $start.ToString('o')
        finishUtc = $end.ToString('o')
        outcome = $summary.outcome -replace '[^\w]', ''
        declaredTotal = [int]$summary.Counters.total
        declaredFailed = [int]$summary.Counters.failed
        testHost = if ($counts.passed -gt 0) { 'ran' }
                   elseif ($runError.scope -eq 'testHostProcess') { 'policyBlocked' }
                   elseif ($summary.InnerText -match '\[xUnit\.net ') { 'ran' } else { 'unconfirmed' }
        runError = $runError
        snapshotAvailable = [bool]$snapshot
        counts = $counts
        classes = $classes
        events3077 = $events
        errors = $errors.ToArray()
        tests = @($rows | Sort-Object class,method,testId)
    }
}

function Write-IdmRunMarkdown($Run, $Title) {
    "## $Title"
    ''
    "TRX SHA-256 $($Run.trxSha256)"
    ''
    "$($Run.startUtc) – $($Run.finishUtc). TRX sonucu $($Run.outcome). TRX sayacı toplam $($Run.declaredTotal), başarısız $($Run.declaredFailed)."
    ''
    switch ($Run.testHost) {
        'ran' { 'Test yürütücüsünün çalıştığına dair kanıt var.' }
        'policyBlocked' { 'Test yürütücüsü sürecinin başlatılmasını ilke engelledi.' }
        default { 'Test yürütücüsünün başlatıldığı doğrulanamadı.' }
    }
    if ($Run.runError) {
        ''
        "Koşu düzeyindeki sorun ($($Run.runError.scope))"
        ''
        '~~~text'
        $Run.runError.message
        '~~~'
    }
    ''
    '| Sınıf | Toplam | Geçti | İlke engeli | Test hatası | Belirsiz |'
    '| --- | ---: | ---: | ---: | ---: | ---: |'
    foreach ($item in @($Run.classes) + [pscustomobject]@{class='Toplam';counts=$Run.counts}) {
        $c = $item.counts
        "| $($item.class) | $($c.total) | $($c.passed) | $($c.policyBlocked) | $($c.realFailure) | $($c.unclear) |"
    }
    ''
    '### Windows olayları'
    ''
    if (!$Run.snapshotAvailable) { 'Uygulama Denetimi raporu bulunamadı.' }
    elseif (!$Run.events3077.Count) { 'Koşu süresi ve dosyayla eşleşen 3077 kaydı bulunamadı.' }
    foreach ($event in $Run.events3077) {
        "- 3077 kaydı $($event.record), $($event.utc), $($event.file), $($event.policy), $($event.status)."
        if ($event.sha256Flat) { "  - SHA-256 $($event.sha256Flat)" }
        if ($event.sameHashAsTestBinary) { "  - Test dosyasıyla aynı SHA-256. Authenticode sonucu $($event.authenticode)." }
        else { '  - Test dosyasının SHA-256 eşleşmesi doğrulanamadı.' }
        foreach ($sig in $event.events3089) {
            "  - 3089 kaydı $($sig.record), imza sayısı $($sig.count), doğrulama kodu $($sig.verificationError)."
        }
    }
    if ($Run.errors.Count) {
        ''
        '### Hata iletileri'
        foreach ($entry in $Run.errors) {
            ''
            "#### $($entry.id) · $($entry.count) test · $($entry.category) $($entry.scope)"
            if ($entry.wrapped) { 'xUnit, beklenen istisnanın yerine bir ilke engeli aldı.' }
            ''
            '~~~text'
            $entry.message -replace '~{3,}', ''
            '~~~'
        }
    }
    if ($Run.tests.Count) {
        ''
        '### Tüm test kayıtları'
        ''
        '| TRX test kimliği | Sınıf | Yöntem | TRX | Sınıflandırma | Hata |'
        '| --- | --- | --- | --- | --- | --- |'
        foreach ($row in $Run.tests) {
            "| $($row.testId) | $($row.class) | $($row.method) | $($row.outcome) | $($row.category) | $($row.errorId) |"
        }
    }
    ''
}

$before = Read-IdmRun $BeforeTrx $AppControl
$after = if ($AfterTrx) { Read-IdmRun $AfterTrx $AfterAppControl }
$comparison = if ($after) {
    $new = @{}
    foreach ($item in $after.tests) { $new[$item.testId] = $item.category }
    $transitions = foreach ($row in $before.tests) {
        $now = if ($new.ContainsKey($row.testId)) { $new[$row.testId] } else { 'missing' }
        [pscustomobject]@{ testId=$row.testId; before=$row.category; after=$now }
    }
    [pscustomobject]@{
        blockedThenPassed = @($transitions | Where-Object { $_.before -eq 'policyBlocked' -and $_.after -eq 'passed' }).Count
        missing = @($transitions | Where-Object after -eq 'missing').Count
        added = @($after.tests | Where-Object { $_.testId -notin $before.tests.testId }).Count
        transitions = @($transitions)
    }
}
$report = [ordered]@{ before=$before; after=$after; comparison=$comparison }
$markdown = @(
    '# Release test sonuçları'
    ''
    'Yalnızca TRX içinde Passed olan kayıtlar geçti. İlke engeli, testin hata iletisinde görülen Windows engelidir. Test hatası, doğrudan doğrulama hatasını veya açık bir kod istisnasını gösterir. Bunun uygulamadan mı testten mi kaynaklandığı ayrıca araştırılmalıdır. Diğer sonuçlar belirsizdir.'
    ''
    '3077 kayıtları dosya adı ve koşu zaman aralığıyla ilişkilendirilir. İmza bilgisi yalnız aynı SHA-256 değerindeki test dosyasıyla eşleştirilir. Bir olay birden fazla testi etkileyebilir. Yollar ve test parametreleri gizlenir.'
    ''
    if ($comparison) {
        "Önce engellenip sonra geçen $($comparison.blockedThenPassed) test var. İkinci koşuda $($comparison.missing) eski kimlik bulunamadı, $($comparison.added) yeni kimlik görüldü."
    }
    else { 'İkinci TRX kaydı sağlanmadı.' }
    ''
    Write-IdmRunMarkdown $before 'İlk koşu'
    if ($after) { Write-IdmRunMarkdown $after 'İkinci koşu' }
)
$directory = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$stem = Join-Path $directory 'release-test-classification'
$encoding = [Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText("$stem.json", ($report | ConvertTo-Json -Depth 10), $encoding)
[IO.File]::WriteAllLines("$stem.md", [string[]]$markdown, $encoding)
[pscustomobject]@{
    before = $before.counts
    after = $after.counts
    beforeEvents = $before.events3077.Count
    afterEvents = $after.events3077.Count
} | ConvertTo-Json -Depth 3
