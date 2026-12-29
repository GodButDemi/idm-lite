[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'Native Windows is required.' }

function Get-IdmPolicyEvents([datetime]$Since) {
    $events=Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-CodeIntegrity/Operational';StartTime=$Since;Id=3077} -ErrorAction SilentlyContinue
    foreach($event in $events) {
        $xml=[xml]$event.ToXml()
        $entries=@{}
        foreach ($entry in $xml.Event.EventData.Data) { $entries[$entry.Name]=$entry.'#text' }
        $file=$entries['File Name']
        if($file -notmatch 'idm[-]?lite|CrashWorker\.dll') { continue }
        [pscustomobject]@{
            Record=$event.RecordId
            Time=$event.TimeCreated.ToString("o")
            File=[IO.Path]::GetFileName($file)
            Policy=$entries.PolicyName
            Status=$entries.Status
            SHA256=$entries['SHA256 Flat Hash']
        }
    }
}

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PWD 'TestResults'))
    $results = foreach ($kind in 'single','folder') {
        $dir = (Resolve-Path "publish\$kind\win-x64").Path
        $exe = Get-Item "$dir\idmLite.exe"
        $files = @(Get-ChildItem $dir -Recurse -File)
        $hash = (Get-FileHash $exe.FullName -Algorithm SHA256).Hash
        $start = Get-Date
        $exitCode = $nativeError = $null
        $result = 'Failed'
        try {
            $process = Start-Process -FilePath $exe.FullName -WorkingDirectory $dir -ArgumentList '--smoke-test' -WindowStyle Hidden -PassThru -RedirectStandardError "$PWD\TestResults\$kind-stderr.log"
            if ($process.WaitForExit(90000)) {
                $exitCode = $process.ExitCode
                if ($exitCode -eq 0) { $result = 'Passed' }
            } else { $result = 'Timeout' }
        } catch {
            $last = $_.Exception.GetBaseException()
            $nativeError = $last.NativeErrorCode
            Write-Warning "$kind - $($last.Message)"
        }
        Start-Sleep -Milliseconds 750
        $events = @(Get-IdmPolicyEvents $start)
        $evidence = foreach ($event in $events) {
            $file = $files | Where-Object Name -eq $event.File | Where-Object {
                (Get-FileHash -LiteralPath $_.FullName).Hash -eq $event.SHA256
            } | Select-Object -First 1
            if ($file) { $event }
        }
        if ($nativeError -eq 4551 -or ($evidence -and $result -ne 'Passed')) { $result = 'Blocked' }
        [ordered]@{
            variant = $kind
            time = $start.ToString('o')
            windows = [Environment]::OSVersion.VersionString
            version = $exe.VersionInfo.FileVersion
            files = $files.Count
            bytes = ($files | Measure-Object Length -Sum).Sum
            exeBytes = $exe.Length
            sha256 = $hash
            signature = (Get-AuthenticodeSignature $exe.FullName).Status.ToString()
            smoke = $result
            exitCode = $exitCode
            win32Error = $nativeError
            events3077 = @($evidence | Where-Object { $_ })
        }
    }
    $results | ConvertTo-Json -Depth 5 | Tee-Object -FilePath 'TestResults/windows-packages.json'
    if (!($results | Where-Object { $_.smoke -eq 'Passed' })) { throw 'Neither package passed the Windows smoke test.' }
} finally { Pop-Location }