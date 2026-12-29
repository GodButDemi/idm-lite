# Only for a fresh, disposable Windows CI runner. Never touch an existing installation.
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT' -or
    $env:GITHUB_ACTIONS -ne 'true' -or $env:CHECK_RUNNER -ne 'github-hosted') {
    throw 'Run this test only on a GitHub-hosted Windows runner.'
}
$repo = Split-Path -Parent $PSScriptRoot
$results = Join-Path $repo 'TestResults'
$dist = Join-Path $repo 'artifacts\windows'
$published = Join-Path $repo 'publish\folder\win-x64'
$project = [xml](Get-Content -LiteralPath "$repo\src\IdmLite.App\IdmLite.App.csproj" -Raw)
$version = $project.Project.PropertyGroup.Version
$app = Join-Path $env:LOCALAPPDATA 'idmLite'
$exe = Join-Path $app 'idmLite.exe'
$settings = Join-Path $env:APPDATA 'idmLite'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{1754A44C-8B94-4748-979B-32B4C4F44144}_is1'
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'idmLite.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'idmLite.lnk'
$startup = Join-Path ([Environment]::GetFolderPath('Startup')) 'idmLite.lnk'
foreach ($path in @($app, $settings, $key, $desktop, $startMenu, $startup)) {
    if (Test-Path -LiteralPath $path) { throw "Expected a clean runner. Found $path" }
}
$installer = @(Get-ChildItem -LiteralPath $dist -File -Filter '*-setup.exe')
if ($installer.Count -ne 1) { throw 'Expected one installer.' }
$setup = $installer[0]
$digest = (Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ((Get-Content -LiteralPath "$dist\SHA256SUMS.txt") -notcontains "$digest  $($setup.Name)") {
    throw 'Installer digest mismatch.'
}
$payload = @{}
foreach ($file in Get-ChildItem -LiteralPath $published -Recurse -File -Force) {
    $relative = [IO.Path]::GetRelativePath($published, $file.FullName)
    $payload[$relative] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
}
if (!$payload['idmLite.exe'] -or !$payload['coreclr.dll']) { throw 'Missing self-contained payload.' }
$uninstall = Join-Path $app 'unins000.exe'
$marker = Join-Path $app 'Downloads\sample.bin'
$config = Join-Path $settings 'config.json'
$shell = New-Object -ComObject WScript.Shell
[void][IO.Directory]::CreateDirectory($results)
New-Item -ItemType Directory -Path $settings | Out-Null
Set-Content -LiteralPath $config -Value '{}' -Encoding ascii
$configHash = (Get-FileHash -LiteralPath $config).Hash
function Invoke-TestSetup([string] $File, [string] $Options) {
    $parameters = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $Options"
    $process = Start-Process -FilePath $File -ArgumentList $parameters -PassThru -Wait -WindowStyle Hidden
    if ($process.ExitCode -ne 0) { throw "$File exited with $($process.ExitCode)" }
}
function Assert-Shortcut([string] $Path, [bool] $Expected) {
    if ((Test-Path -LiteralPath $Path -PathType Leaf) -ne $Expected) { throw 'Unexpected shortcut state.' }
    if ($Expected -and $shell.CreateShortcut($Path).TargetPath -ne $exe) { throw 'Wrong shortcut target.' }
}
$report = [ordered]@{
    utc = [DateTimeOffset]::UtcNow.ToString('o')
    windows = [Environment]::OSVersion.VersionString
    installer = $setup.Name
    sha256 = $digest
    version = $version
    filesExpected = $payload.Count
    startupCheck = 'Startup shortcut and target only. No sign-in was performed.'
    runs = @()
    passed = $false
}
try {
    foreach ($optional in @($false, $true)) {
        $run = [ordered]@{
            desktopAndStartupSelected = $optional
            hkcuVersionAndUninstallerVerified = $false
            shortcutsVerified = $false
            filesVerified = 0
            smokeExitCode = $null
            uninstallVerified = $false
            userDataPreserved = $false
        }
        $report.runs += $run
        $tasks = if ($optional) { '/TASKS="desktopicon,startup"' } else { '' }
        Invoke-TestSetup $setup.FullName $tasks
        $registration = Get-ItemProperty -LiteralPath $key
        if ($registration.DisplayVersion -ne $version -or $registration.UninstallString.Trim('"') -ne $uninstall -or
            !(Test-Path -LiteralPath $uninstall -PathType Leaf)) { throw 'Incorrect HKCU registration.' }
        $run.hkcuVersionAndUninstallerVerified = $true
        Assert-Shortcut $startMenu $true
        Assert-Shortcut $desktop $optional
        Assert-Shortcut $startup $optional
        $run.shortcutsVerified = $true
        foreach ($entry in $payload.GetEnumerator()) {
            $copy = Join-Path $app $entry.Key
            if ((Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash -ne $entry.Value) {
                throw "Installed file mismatch for $($entry.Key)"
            }
            $run.filesVerified++
        }
        $owned = @(Get-ChildItem -LiteralPath $app -Recurse -File -Force |
            Where-Object FullName -ne $marker | Select-Object -ExpandProperty FullName)
        $process = Start-Process -FilePath $exe -ArgumentList '--smoke-test' -WorkingDirectory $app -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(90000)) { throw 'Installed WPF smoke test timed out.' }
        $run.smokeExitCode = $process.ExitCode
        if ($process.ExitCode -ne 0) { throw 'Installed WPF smoke test failed.' }
        if (!$optional) {
            New-Item -ItemType Directory -Path (Split-Path -Parent $marker) | Out-Null
            Set-Content -LiteralPath $marker -Value 'keep'
            $markerHash = (Get-FileHash -LiteralPath $marker).Hash
        }
        Invoke-TestSetup $uninstall ''
        foreach ($path in ($owned + @($exe, $key, $desktop, $startMenu, $startup))) {
            if (Test-Path -LiteralPath $path) { throw "Uninstall left $path" }
        }
        $run.uninstallVerified = $true
        if ((Get-FileHash -LiteralPath $config).Hash -ne $configHash -or
            (Get-FileHash -LiteralPath $marker).Hash -ne $markerHash) { throw 'User data changed.' }
        $run.userDataPreserved = $true
    }
    $report.passed = $true
} finally {
    $report | ConvertTo-Json -Depth 5 | Tee-Object -FilePath "$results\windows-install.json"
}
