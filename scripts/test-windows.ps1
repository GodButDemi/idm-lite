[CmdletBinding()]
param([ValidateSet('Release','Debug')][string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Native Windows is required.' }
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $testDir = 'TestResults'
    [void][IO.Directory]::CreateDirectory((Join-Path $PWD $testDir))
    $name = 'windows-{0}-{1}.trx' -f $Configuration, [guid]::NewGuid().ToString('N')
    $report = Join-Path $testDir $name
    dotnet test IdmLite.sln -c $Configuration --no-build --logger "trx;LogFileName=$name" --results-directory $testDir
    $exit = $LASTEXITCODE
    if (!(Test-Path -LiteralPath $report)) { throw 'No TRX was produced.' }
    [xml]$trx = Get-Content -LiteralPath $report -Raw
    $rows = @($trx.TestRun.Results.UnitTestResult | Where-Object { $_ })
    $ok = @($rows | Where-Object outcome -eq 'Passed').Count
    $minimum = 229
    $checks = [ordered]@{
        'FeedbackTests\.OnlyAnExplicitAcceptanceIsSuccessful' = 5
        'FeedbackTests\.ThirtySecondCooldownAppliesEvenAfterFailedAttempt' = 2
        'ManualCookieInputTests\.' = 6
        'BrowserProtocolTests\.CookieHandoffThroughNativeFrameAndPipeDownloadsExpectedFile' = 3
        'BrowserProtocolTests\.BrowserCookieBudgetIncludesEnvelopeAndPreservesLegacyV2' = 1
        'DownloadTests\.BrowserCookieIsBoundToCapturedPathAndNotStoredForRestart' = 1
        'DownloadTests\.DesktopSessionDownloadsOnlyTheSyntheticMarkerOrAnEmptyFile' = 2
        'LongUnicodeTargetPathSupportsPartFilesAndFinalMove' = 1
        'RemoteNamesCannotSelectDevicesOrEscapeTheirDirectory' = 8
        'FileNameTests\.' = 20
        'RedirectPreservesHeadersAndUsesSanitizedDispositionName' = 1
        'ProcessExitAtFortyPercentResumesFromDisk' = 1
        'BrowserProtocolTests\.' = 45
        'WindowsPipeChecksActualClientProcessAndReferenceImage' = 3
        'BrowserTransferTests\.' = 2
        'AdaptiveConnectionTests\.' = 4
        'OnboardingTests\.' = 4
        'HostHealthTests\.' = 3
        'OptionalBrowserTests\.' = 5
        'DesktopPreferencesTests\.' = 8
        'BrowserExtensionFileTests\.' = 4
        'VideoTests\.' = 18
        'HttpStillWorksWhenVideoProviderIsUnavailable' = 1
    }
    $uniqueTests = @($rows.testId | Where-Object { $_ } | Sort-Object -Unique).Count
    $missing = $uniqueTests -ne $rows.Count
    $details = foreach ($check in $checks.GetEnumerator()) {
        $group = @($rows | Where-Object testName -match $check.Key)
        $passed = @($group | Where-Object outcome -eq 'Passed').Count
        if ($passed -ne $group.Count -or $passed -lt $check.Value) { $missing = $true }
        [ordered]@{ test = $check.Key; required = $check.Value; ran = $group.Count; passed = $passed }
    }
    $result = [ordered]@{
        utc = [DateTimeOffset]::UtcNow.ToString('o')
        windows = [Environment]::OSVersion.VersionString
        configuration = $Configuration
        trx = $name
        total = $rows.Count
        passed = $ok
        required = $minimum
        uniqueTests = $uniqueTests
        cases = @($details)
    }
    $result | ConvertTo-Json -Depth 5 | Tee-Object -FilePath "$testDir/windows-$Configuration.json"
    if ($exit -ne 0 -or $missing -or $ok -lt $minimum -or $ok -ne $rows.Count -or
        [int]$trx.TestRun.ResultSummary.Counters.total -ne $ok) {
        throw 'Native Windows test evidence incomplete. See the TRX and Windows Code Integrity events.'
    }
} finally { Pop-Location }
