#requires -Version 7.0
param([string]$Version = '1.3.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$archive = Join-Path $PWD "out/Libero-$Version-win-x64-standalone.zip"
if ((Get-FileHash $archive).Hash -ne (Get-Content "$archive.sha256" -Raw).Split(' ')[0]) {
    throw 'Package checksum mismatch'
}
if (!(Test-Path obj/wix/wix.exe)) {
    dotnet tool install wix --version 5.0.2 --tool-path obj/wix
    if ($LASTEXITCODE) { throw 'WiX installation failed' }
}
$work = Join-Path $PWD "obj/msi/$([guid]::NewGuid().ToString('N'))"
[IO.Compression.ZipFile]::ExtractToDirectory($archive,"$work/client")
$msi = Join-Path $PWD "out/Libero-$Version-x64.msi"
./obj/wix/wix.exe build Libero.wxs -arch x64 -d "Version=$Version" -d "Source=$work/client" -intermediateFolder "$work/build" -pdbtype none -o $msi
if ($LASTEXITCODE) { throw 'MSI build failed' }
"$((Get-FileHash $msi).Hash)  $(Split-Path $msi -Leaf)" | Set-Content "$msi.sha256" -Encoding ascii
Write-Host $msi
