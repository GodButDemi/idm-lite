# Local-only helpers. Never trust the disposable certificate on this machine.
function New-IdmSigningWorkspace([string]$Source) {
    $path = Join-Path $Source ('TestResults\selfsigned-' + [guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory((Split-Path $path))
    if ((Get-Item -LiteralPath (Split-Path $path)).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Unexpected TestResults link.'
    }
    $null = New-Item -ItemType Directory -Path $path
    foreach ($name in 'IdmLite.sln','installer.iss','global.json','Directory.Build.props','LICENSE','THIRD-PARTY-NOTICES.md') {
        Copy-Item -LiteralPath "$Source\$name" -Destination $path
    }
    foreach ($dir in 'src','tests','extension','scripts','licenses') {
        foreach ($file in Get-ChildItem -LiteralPath "$Source\$dir" -File -Recurse -Force) {
            $relative = [IO.Path]::GetRelativePath($Source,$file.FullName)
            if ($relative -match '\\(bin|obj|TestResults|node_modules)\\') { continue }
            if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $relative" }
            $target = Join-Path $path $relative
            $null = [IO.Directory]::CreateDirectory((Split-Path $target))
            Copy-Item -LiteralPath $file.FullName -Destination $target
        }
    }
    $null = [IO.Directory]::CreateDirectory("$path\TestResults")
    "TEST ONLY - untrusted local signatures. Do not release." | Set-Content "$path\NOT-FOR-RELEASE.txt"
    return $path
}

function Invoke-IdmBrowserChecks([string]$Root, $Checks, [switch]$Mv3Only) {
    # Run the tests in the same disposable source snapshot as the signed Windows binaries.
    $results = Join-Path $Root 'TestResults'
    # The capture suite uses an isolated Playwright Chromium profile, not a personal browser.
    $suites = [ordered]@{ 'extension-capture.cjs'=6 }
    if (!$Mv3Only) {
        $suites['extension.test.cjs'] = 34
        $suites['chrome-fixture.cjs'] = 3
    }
    foreach ($file in $suites.Keys) {
        $log = Join-Path $results "$file.tap"
        try {
            & node --test --test-reporter=tap "$Root\tests\browser\$file" *> $log
            if ($LASTEXITCODE -ne 0) { throw "Node failed for $file." }
            $tap = Get-Content -LiteralPath $log -Raw
            if ($tap -notmatch '(?m)^# tests (\d+)\s*$') { throw 'Missing Node test totals.' }
            $count = [int]$Matches[1]
            if ($count -lt $suites[$file] -or $tap -notmatch "(?m)^# pass $count\s*$") {
                throw "Incomplete test run for $file."
            }
            if ($file -eq 'extension-capture.cjs') {
                $profiles = [regex]::Matches($tap, '(?m)^# Verified --user-data-dir \(temporary\): ([^\r\n]+)')
                if (@($profiles | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique).Count -ne $count) {
                    throw 'Missing isolated Chrome profiles.'
                }
            }
            $Checks[$file] = 'Passed'
        } catch {
            $Checks[$file] = 'Failed'
            Write-Warning "$file failed. Inspect $log"
        }
    }
    if ($Mv3Only) { return }
    try {
        & node "$Root\scripts\browser-fixture.mjs" --check *> "$results\fixture.log"
        if ($LASTEXITCODE -ne 0) { throw 'Local fixture failed.' }
        $Checks['fixture'] = 'Passed'
    } catch {
        $Checks['fixture'] = 'Failed'
        Write-Warning 'Local fixture failed. Inspect TestResults\fixture.log'
    }
}

function Set-IdmBlockedChecks([string]$Results, $Checks, $Started) {
    # A policy being enabled is not proof it prevented a particular test.
    $evidence = Get-Content -LiteralPath "$Results\app-control.json" -Raw | ConvertFrom-Json
    if ($evidence.smartAppControl -ne 'On') { return }
    $targets = @{
        'test-windows' = @{ name='IdmLite.Tests.dll'; area='tests'; report='windows-Release.json' }
        'test-native-host' = @{ name='IdmLite.NativeHost.exe'; area='native'; report='native-host.json' }
        'test-portable' = @{ name='idmLite.exe'; area='app'; report='windows-portable.json' }
    }
    $reason = 'geçici imza SAC için yetersiz, gerçek sertifika bekleniyor'
    $blocked = foreach ($key in $targets.Keys) {
        if ($Checks[$key] -ne 'Failed') { continue }
        $target = $targets[$key]
        $report = Join-Path $Results $target.report
        if (!(Test-Path -LiteralPath $report)) { continue }
        $run = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        $events = @($evidence.events3077 | Where-Object {
            $_.source -eq 'LiveLog' -and $_.policy -eq 'VerifiedAndReputableDesktop' -and
            $_.sameHashAreas -contains $target.area -and [DateTimeOffset]$_.utc -ge $Started[$key]
        })
        if (!$events.Count) { continue }
        if ($key -eq 'test-windows') {
            $trx = Join-Path $Results ([IO.Path]::GetFileName($run.trx))
            $null = & "$PSScriptRoot\classify-release-tests.ps1" -BeforeTrx $trx -OutputDirectory $Results
            $analysis = (Get-Content "$Results\release-test-classification.json" -Raw | ConvertFrom-Json).before
            if ($run.total -gt 0) {
                # A discovery block produces no rows. A blocked dependency can instead
                # produce many failed rows, even inside an Assert.Throws wrapper.
                $counts = $analysis.counts
                if (!$counts.policyBlocked -or $counts.realFailure -or $counts.unclear -or
                    $run.total -lt $run.required -or $run.uniqueTests -ne $run.total -or
                    $counts.policyBlocked -ne $analysis.declaredFailed) { continue }
                $verified = @($analysis.events3077 | Where-Object sameHashAsTestBinary)
                $events = @($events | Where-Object { $_.record -in $verified.record })
                if (@($analysis.errors | Where-Object { !$_.file -or $_.file -notin $events.file }).Count) { continue }
            } else {
                $events = @($events | Where-Object file -eq $target.name)
            }
        } else {
            $events = @($events | Where-Object file -eq $target.name)
            if ($key -eq 'test-native-host' -and ($run.sha256 -notin $events.sha256Flat -or $run.exitedCleanly)) { continue }
            if ($key -eq 'test-portable' -and ($run.appSha256 -notin $events.sha256Flat -or $null -ne $run.smokeExitCode)) { continue }
        }
        if (!$events.Count) { continue }
        $Checks[$key] = 'Blocked'
        Write-Warning "$key engelli — $reason"
        [ordered]@{ check=$key; status='Engelli'; reason=$reason
            files=@($events.file | Sort-Object -Unique); event3077=@($events.record) }
    }
    if ($blocked) { ConvertTo-Json -InputObject @($blocked) | Set-Content "$Results\blocked.json" }
}

function Invoke-IdmLocalVerification([string]$Root, $Signatures, [switch]$BrowserTests, [switch]$Mv3Only) {
    $results = "$Root\TestResults"
    $checks = [ordered]@{}
    $started = @{}
    $desktopChecks = 'test-windows','test-native-host','test-portable','check-app-control'
    foreach ($test in $desktopChecks) {
        if ($Mv3Only) {
            $checks[$test] = 'NotRun'
            continue
        }
        $started[$test] = [DateTimeOffset]::UtcNow
        try {
            & "$Root\scripts\$test.ps1" *> "$results\$test.log"
            $checks[$test] = 'Passed'
        } catch {
            $checks[$test] = 'Failed'
            $_ | Out-String | Add-Content "$results\$test.log"
            Write-Warning "$test did not complete. Inspect TestResults\$test.log"
        }
    }
    if ($checks['check-app-control'] -eq 'Passed') {
        Set-IdmBlockedChecks $results $checks $started
    }
    if ($BrowserTests -or $Mv3Only) { Invoke-IdmBrowserChecks $Root $checks -Mv3Only:$Mv3Only }
    foreach ($item in $Signatures) {
        if ((Get-FileHash -LiteralPath (Join-Path $Root $item.file)).Hash -ne $item.sha256) { throw "Output changed during testing: $($item.file)" }
    }
    $checks | ConvertTo-Json | Tee-Object -FilePath "$results\checks.json"
    if ($checks.Values -contains 'Failed') { throw 'Signing test completed with failed checks. Not eligible for release.' }
    if ($checks.Values -contains 'Blocked') { throw 'Engelli — geçici imza SAC için yetersiz, gerçek sertifika bekleniyor.' }
}
