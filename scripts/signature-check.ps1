# Only sign-windows.ps1 -SelfSignedTest creates the one-use certificate.
# Production builds (including CI and the Release job) require trust + timestamp.
function Get-IdmVerifiedSignature([string]$Path, [string]$TestThumbprint) {
    $file = Get-Item -LiteralPath $Path
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected signing link.' }
    $sig = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if (!$TestThumbprint) {
        if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or !$sig.SignerCertificate -or
            $sig.SignerCertificate.Subject -eq $sig.SignerCertificate.Issuer) {
            throw "Expected a trusted timestamped signature on $($file.Name) ($($sig.Status))."
        }
        return $sig
    }

    $root = Split-Path -Parent $PSScriptRoot
    $untrustedRoot = [ComponentModel.Win32Exception]::new([int]0x800B0109).Message
    if ($env:CI -or $env:GITHUB_ACTIONS -or $root -notmatch '\\TestResults\\selfsigned-([a-f0-9]{32})$' -or
        !$file.FullName.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $TestThumbprint -notmatch '^[0-9a-f]{40}$' -or $sig.SignerCertificate.Thumbprint -ne $TestThumbprint -or
        $sig.SignerCertificate.Subject -ne "CN=idmLite Local Test $(Split-Path $root -Leaf)" -or
        $sig.SignerCertificate.Subject -ne $sig.SignerCertificate.Issuer -or
        $sig.Status -notin 'UnknownError','NotTrusted' -or
        $sig.StatusMessage.Trim() -ne $untrustedRoot.Trim()) {
        throw "Unexpected test signature on $($file.Name): $($sig.Status) $($sig.StatusMessage)"
    }

    # Authenticate the embedded CMS signature even though Windows rejects this issuer.
    # Get-AuthenticodeSignature also checks the PE digest. Never accept HashMismatch.
    Add-Type -AssemblyName System.Security.Cryptography.Pkcs
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($file.FullName))
    try {
        $reader.BaseStream.Position = 0x3c
        $pe = $reader.ReadUInt32()
        $reader.BaseStream.Position = $pe
        if ($reader.ReadUInt32() -ne 0x4550) { throw 'Invalid PE signature.' }
        $reader.BaseStream.Position = $pe + 24
        $data = switch ($reader.ReadUInt16()) { 0x10b { 96 } 0x20b { 112 } default { throw 'Bad PE magic.' } }
        $reader.BaseStream.Position = $pe + 24 + $data + 4 * 8
        $offset = $reader.ReadUInt32()
        $size = $reader.ReadUInt32()
        if (!$offset -or $size -gt 4MB -or $offset + $size -gt $reader.BaseStream.Length) { throw 'Bad certificate table.' }
        $reader.BaseStream.Position = $offset
        $length = $reader.ReadUInt32()
        if ($length -le 8 -or $length -gt $size -or $reader.ReadUInt16() -ne 512 -or $reader.ReadUInt16() -ne 2) {
            throw 'Unexpected WIN_CERTIFICATE.'
        }
        $cms = [Security.Cryptography.Pkcs.SignedCms]::new()
        $cms.Decode($reader.ReadBytes($length - 8))
        if ($cms.SignerInfos.Count -ne 1 -or $cms.SignerInfos[0].Certificate.Thumbprint -ne $TestThumbprint -or
            $cms.SignerInfos[0].DigestAlgorithm.Value -ne '2.16.840.1.101.3.4.2.1') { throw 'Unexpected CMS signer or hash.' }
        $cms.CheckSignature($true)
    } finally { $reader.Dispose() }
    return $sig
}
