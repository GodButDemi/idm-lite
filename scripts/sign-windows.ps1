#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Thumbprint = $env:IDMLITE_CERT_SHA1,
    [ValidateSet('CurrentUser','LocalMachine')][string]$Store = 'CurrentUser',
    [string]$TimestampUrl = 'https://timestamp.digicert.com',
    [string]$SignTool,
    [string]$Iscc = $env:ISCC,
    [switch]$SelfSignedTest,
    [switch]$BrowserTests,
    [switch]$Mv3Only,
    [switch]$TestsOnly,
    [switch]$UsePublished,
    [switch]$Plan
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Windows is required.' }
if ($Mv3Only -and (!$SelfSignedTest -or $BrowserTests)) {
    throw 'Use -SelfSignedTest -Mv3Only for the isolated extension tests.'
}
if ($BrowserTests -and !$SelfSignedTest) { throw 'Use -SelfSignedTest -BrowserTests for the local browser test loop.' }
if ($UsePublished -and $TestsOnly) { throw 'Test signing does not use the published folder.' }
$root = Split-Path -Parent $PSScriptRoot
$testCert = $null
$testThumb = $null
$records = [Collections.Generic.List[object]]::new()
if ($SelfSignedTest) {
    if ($env:GITHUB_ACTIONS -or $env:CI -or $Thumbprint -or $Store -ne 'CurrentUser' -or $UsePublished -or $TestsOnly -or $Plan) {
        throw 'Run -SelfSignedTest locally without production options, IDMLITE_CERT_SHA1 or CI.'
    }
    . "$PSScriptRoot\local-signing-test.ps1"
    $root = New-IdmSigningWorkspace $root
    Write-Host "Local test only: $root"
}
$scripts = Join-Path $root scripts
. "$scripts\signature-check.ps1"
Push-Location $root
try {
    $version = ([xml](Get-Content src/IdmLite.App/IdmLite.App.csproj -Raw)).Project.PropertyGroup.Version
    $Thumbprint = ($Thumbprint -replace '\s','').ToUpperInvariant()
    $timeServer = [uri]$TimestampUrl
    if (!$timeServer.IsAbsoluteUri -or $timeServer.Scheme -ne 'https' -or $timeServer.UserInfo) {
        throw 'Specify the HTTPS RFC 3161 endpoint supplied by your certificate provider.'
    }
    if (!$SignTool) {
        $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
        $SignTool = Get-ChildItem -LiteralPath $kits -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^\d+(\.\d+){3}$' } |
            Sort-Object { [version]$_.Name } -Descending |
            ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
    if (!$SignTool -or !(Test-Path -LiteralPath $SignTool -PathType Leaf)) { throw 'Install Windows SDK SignTool or pass -SignTool.' }
    $toolSignature = Get-AuthenticodeSignature -LiteralPath $SignTool
    if ($toolSignature.Status -ne 'Valid' -or $toolSignature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
        throw 'Expected a Microsoft-signed Windows SDK SignTool.'
    }
    $testNames = @('IdmLite.Tests.dll','IdmLite.Browser.dll','IdmLite.Core.dll','CrashWorker.dll')
    $appNames = @('idmLite.exe','idmLite.dll','IdmLite.Core.dll','IdmLite.Browser.dll','native-host\IdmLite.NativeHost.exe')
    $setupName = "idmLite-$version-win-x64-setup.exe"
    if ($Plan) {
        [ordered]@{
            version=$version; toolVersion=(Get-Item -LiteralPath $SignTool).VersionInfo.FileVersion
            files=if ($TestsOnly) { $testNames } else { $appNames + @('uninst-*.e32', $setupName) }
            certificateSelected=($Thumbprint.Length -ne 0); signed=$false
        } | ConvertTo-Json
        return
    }
    if ($SelfSignedTest) {
        dotnet build IdmLite.sln -c Release
        if ($LASTEXITCODE) { throw 'Local test build failed.' }
        & "$scripts\publish-windows.ps1" -Variant folder
        $UsePublished = $true
        $subject = "CN=idmLite Local Test $(Split-Path $root -Leaf)"
        $testCert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation 'Cert:\CurrentUser\My' `
            -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddDays(1)
        $Thumbprint = $testThumb = $testCert.Thumbprint
        if (!$Thumbprint -or $testCert.Subject -ne $subject) { throw 'Unexpected temporary certificate.' }
    } else {
        if ($Thumbprint -notmatch '^[a-fA-F0-9]{40}$') { throw 'Select your own trusted code-signing certificate with -Thumbprint.' }
        $cert = Get-Item -LiteralPath "Cert:\$Store\My\$Thumbprint"
        $usage = $cert.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] }
        if (!$cert.HasPrivateKey -or $cert.Subject -eq $cert.Issuer -or
            $usage.EnhancedKeyUsages.Value -notcontains '1.3.6.1.5.5.7.3.3' -or !$cert.Verify()) {
            throw 'A trusted, valid code-signing certificate with access to its private key is required.'
        }
    }

    function Set-IdmArtifactSignature([string]$Path) {
        $artifact = Get-Item -LiteralPath $Path
        if (($artifact.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-AuthenticodeSignature -LiteralPath $artifact.FullName).Status -ne 'NotSigned') {
            throw "Expected an unsigned regular file: $($artifact.Name)"
        }
        $signOptions = @('sign','/fd','SHA256','/sha1',$Thumbprint,'/s','My')
        if (!$SelfSignedTest) { $signOptions += @('/tr',$TimestampUrl,'/td','SHA256') }
        if ($Store -eq 'LocalMachine') { $signOptions += '/sm' }
        & $SignTool @signOptions $artifact.FullName
        if ($LASTEXITCODE -ne 0) { throw "SignTool failed: $($artifact.Name)" }
        if (!$SelfSignedTest) {
            & $SignTool verify /pa /all /tw $artifact.FullName
            if ($LASTEXITCODE -ne 0) { throw "SignTool verification failed: $($artifact.Name)" }
        }
        $signed = Get-IdmVerifiedSignature $artifact.FullName $testThumb
        if ($signed.SignerCertificate.Thumbprint -ne $Thumbprint) { throw "Unexpected signer: $($artifact.Name)" }
        $records.Add([ordered]@{
            file=[IO.Path]::GetRelativePath($root,$artifact.FullName).Replace('\','/')
            sha256=(Get-FileHash $artifact.FullName -Algorithm SHA256).Hash
            status=$signed.Status.ToString(); signer=$Thumbprint; timestamped=!!$signed.TimeStamperCertificate
            trust=if ($SelfSignedTest) { 'CERT_E_UNTRUSTEDROOT' } else { 'Valid' }
            signatureCheck=if ($SelfSignedTest) { 'CMS-SHA256' } else { 'SignTool /pa /all /tw' }
        })
        [void][IO.Directory]::CreateDirectory("$root\TestResults")
        ConvertTo-Json -InputObject $records -Depth 4 | Set-Content "$root\TestResults\signatures.json"
    }

    if ($TestsOnly) {
        dotnet build IdmLite.sln -c Release --no-incremental
        if ($LASTEXITCODE) { throw 'Build failed.' }
        foreach ($name in $testNames) {
            Set-IdmArtifactSignature (Join-Path 'tests\IdmLite.Tests\bin\Release\net8.0' $name)
        }
        & "$PSScriptRoot\test-windows.ps1" -Configuration Release
        return
    }

    foreach ($folder in 'publish\sign-input','publish\signed-app','publish\signed-setup') {
        if (Test-Path -LiteralPath $folder) { throw "Archive $folder before signing a new candidate." }
    }
    & "$scripts\package.ps1" -Iscc $Iscc -UsePublished:$UsePublished -PrepareSigning
    $uninstaller = @(Get-ChildItem -LiteralPath 'publish\sign-input' -File -Filter 'uninst-*.e32')
    if ($uninstaller.Count -ne 1) { throw 'One Inno uninstaller template expected.' }
    [void][IO.Directory]::CreateDirectory("$root\publish\signed-app\native-host")
    foreach ($name in ($appNames + $uninstaller[0].Name)) {
        $target = Join-Path 'publish\signed-app' $name
        Copy-Item -LiteralPath (Join-Path 'publish\sign-input' $name) -Destination $target
        Set-IdmArtifactSignature $target
    }
    & "$scripts\package.ps1" -Iscc $Iscc -UsePublished -SignedPayload 'publish\signed-app' -LocalTestThumbprint $testThumb
    [void][IO.Directory]::CreateDirectory("$root\publish\signed-setup")
    Copy-Item -LiteralPath "artifacts\windows\$setupName" -Destination 'publish\signed-setup'
    Set-IdmArtifactSignature "publish\signed-setup\$setupName"
    & "$scripts\finalize-windows.ps1" -SignedSetup 'publish\signed-setup' -LocalTestThumbprint $testThumb
    if ($SelfSignedTest) {
        foreach ($name in $testNames) {
            Set-IdmArtifactSignature (Join-Path 'tests\IdmLite.Tests\bin\Release\net8.0' $name)
        }
    }
    $records | ForEach-Object { "$($_.sha256)  $($_.file)" } | Set-Content 'TestResults\SHA256-SIGNED.txt' -Encoding ascii
} finally {
    try {
        if ($testCert) {
            $location = "Cert:\CurrentUser\My\$($testCert.Thumbprint)"
            if ($testCert.Subject -ne $subject -or (Get-Item -LiteralPath $location).Subject -ne $subject) {
                throw 'Test certificate identity mismatch. Refusing cleanup.'
            }
            Remove-Item -LiteralPath $location -DeleteKey -Force
            if (Test-Path -LiteralPath $location) { throw 'Temporary certificate cleanup failed.' }
            [ordered]@{ thumbprint=$testCert.Thumbprint; store='CurrentUser\My'; removed=$true; release=$false } |
                ConvertTo-Json | Set-Content "$root\TestResults\local-test.json"
        }
    } finally { Pop-Location }
}
if ($SelfSignedTest) {
    Invoke-IdmLocalVerification $root $records -BrowserTests:$BrowserTests -Mv3Only:$Mv3Only
} else {
    & "$scripts\test-native-host.ps1"
    & "$scripts\test-portable.ps1"
}
