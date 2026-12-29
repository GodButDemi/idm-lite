[CmdletBinding()]
param([ValidateSet('single','folder','both')][string]$Variant = 'both')

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $revision = $env:GITHUB_SHA
    if (!$revision -and (Test-Path -LiteralPath '.git') -and (Get-Command git -ErrorAction SilentlyContinue)) {
        $revision = git rev-parse --verify HEAD 2>$null
    }
    if ($revision -and $revision -notmatch '^[a-fA-F0-9]{40,64}$') { throw 'Invalid commit ID.' }
    $variants = if ($Variant -eq 'both') { 'single','folder' } else { $Variant }
    foreach ($kind in $variants) {
        $output = "publish\$kind\win-x64"
        if (Test-Path -LiteralPath $output) {
            throw "Existing output at $output. Use a clean checkout or archive the previous folder before publishing."
        }
        $single = ($kind -eq 'single').ToString().ToLowerInvariant()
        dotnet publish src/IdmLite.App/IdmLite.App.csproj -c Release -r win-x64 --self-contained true "-p:IdmLiteCommit=$revision" "-p:PublishSingleFile=$single" -p:PublishTrimmed=false -p:PublishReadyToRun=true -p:DebugType=None -p:DebugSymbols=false -o $output
        if ($LASTEXITCODE) { throw "Publish failed for $kind." }
        $exe = Get-Item -LiteralPath "$output\idmLite.exe"
        $info = $exe.VersionInfo
        foreach ($field in 'CompanyName','ProductName','FileDescription','Comments','LegalCopyright','FileVersion') {
            if ([string]::IsNullOrWhiteSpace($info.$field)) { throw "Missing $field in $kind" }
        }
        if ($kind -eq 'single' -and @(Get-ChildItem $output -File).Count -ne 1) { throw 'Not a single application executable.' }
        dotnet publish src/IdmLite.NativeHost/IdmLite.NativeHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o "$output\native-host"
        if ($LASTEXITCODE) { throw "Native host publish failed for $kind." }
        if (@(Get-ChildItem -LiteralPath "$output\native-host" -Recurse -Force -File).Count -ne 1) {
            throw 'Expected one standalone native host executable.'
        }
        foreach ($file in 'native-host\IdmLite.NativeHost.exe','extension\chrome\manifest.json','extension\firefox\manifest.json') {
            if (!(Test-Path -LiteralPath (Join-Path $output $file))) { throw "Missing $file" }
        }
        if ($kind -eq 'folder') {
            foreach ($file in 'idmLite.dll','IdmLite.Core.dll','coreclr.dll','PresentationFramework.dll','e_sqlite3.dll') {
                if (!(Test-Path -LiteralPath (Join-Path $output $file))) { throw "Missing $file" }
            }
        }
        $info | Select-Object CompanyName,ProductName,FileDescription,Comments,LegalCopyright,FileVersion | Format-List
    }
} finally { Pop-Location }
