#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Production')]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version='1.0.0',
    [Parameter(Mandatory,ParameterSetName='Test')][switch]$TestOnly,
    [Parameter(Mandatory,ParameterSetName='Production')][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$Thumbprint,
    [Parameter(Mandatory,ParameterSetName='Production')][ValidatePattern('^https://')][string]$TimestampUrl
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$tool = Get-ChildItem 'C:/Program Files (x86)/Windows Kits/10/bin/*/x64/signtool.exe' |
    Sort-Object FullName -Descending | Select-Object -First 1
if (!$tool) { throw 'Install Windows SDK signing tools' }
$base = Join-Path $PWD "out/Libero-$Version-x64"
$source = "$base.msi"
if ((Get-FileHash $source).Hash -ne (Get-Content "$source.sha256" -Raw).Split(' ')[0]) { throw 'Checksum mismatch' }
$temp = Join-Path $PWD "obj/$([guid]::NewGuid()).msi"
Copy-Item $source $temp
$testCert = $null
try {
    $options = @()
    if ($TestOnly) {
        $testCert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Libero Test Only' -CertStoreLocation Cert:\CurrentUser\My -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddDays(7)
        $Thumbprint = $testCert.Thumbprint
        $output = "$base-TEST.msi"
    } else {
        $options = @('/tr',$TimestampUrl,'/td','SHA256')
        $output = "$base-signed.msi"
    }
    & $tool.FullName sign /fd SHA256 /sha1 $Thumbprint @options $temp
    if ($LASTEXITCODE) { throw 'Signing failed' }
    $signature = Get-AuthenticodeSignature $temp
    if ($signature.SignerCertificate.Thumbprint -ne $Thumbprint) { throw 'Signer mismatch' }
    if (!$TestOnly) {
        & $tool.FullName verify /pa /all /tw $temp
        if ($LASTEXITCODE -or !$signature.TimeStamperCertificate -or $signature.Status -ne 'Valid') { throw 'Trust or timestamp verification failed' }
    }
    Move-Item -LiteralPath $temp -Destination $output -Force
    "$((Get-FileHash $output).Hash)  $(Split-Path $output -Leaf)" | Set-Content "$output.sha256" -Encoding ascii
    Write-Host "$output Authenticode: $($signature.Status)"
} finally {
    if ($testCert) { Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($testCert.Thumbprint)" -DeleteKey }
    if (Test-Path $temp) { Remove-Item -LiteralPath $temp }
}
