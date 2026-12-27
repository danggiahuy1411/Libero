#requires -Version 7.0
param([string]$Version = '1.5.0', [ValidateSet('unsigned','signed','TEST')][string]$Variant = 'unsigned')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$suffix = if ($Variant -eq 'unsigned') { '' } else { "-$Variant" }
$msi = Join-Path $PWD "out/Libero-$Version-x64$suffix.msi"
if ((Get-FileHash $msi).Hash -ne (Get-Content "$msi.sha256" -Raw).Split(' ')[0]) { throw 'MSI checksum mismatch' }
$work = Join-Path $PWD "obj/verify-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $work | Out-Null
$process = Start-Process msiexec.exe -WindowStyle Hidden -PassThru -Wait -ArgumentList "/a `"$msi`" /qn /norestart TARGETDIR=`"$work`" /L*v `"$work/install.log`""
if ($process.ExitCode) { throw "MSI extraction failed ($($process.ExitCode)): $work/install.log" }
$exe = Get-ChildItem $work -Recurse -File -Filter Libero.exe
if ($exe.Count -ne 1) { throw 'Expected one executable' }
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path "out/Libero-$Version-win-x64-standalone.zip").Path)
try {
    $payload = @(Get-ChildItem $exe.DirectoryName -File -Recurse -Force)
    $files = @($zip.Entries | Where-Object Name)
    if ($payload.Count -ne $files.Count) { throw 'Unexpected MSI payload count' }
    if ($exe.VersionInfo.FileVersion -ne "$Version.0") { throw 'Executable version mismatch' }
    foreach ($entry in $zip.Entries) {
        if (!$entry.Name) { continue }
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
        $path = Join-Path $exe.DirectoryName $entry.FullName
        if ((Get-FileHash -LiteralPath $path).Hash -ne $hash) { throw "Payload mismatch: $path" }
    }
    Write-Host "PASS administrative extraction and SHA256 for $($zip.Entries.Count) entries"
} finally { $zip.Dispose() }
