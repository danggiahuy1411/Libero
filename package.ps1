#requires -Version 7.0
param([switch]$FrameworkDependent, [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version='1.1.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$kind = if ($FrameworkDependent) { 'desktop-runtime' } else { 'standalone' }
$folder = Join-Path $PSScriptRoot "obj/package/$([guid]::NewGuid().ToString('N'))"
$archive = Join-Path $PSScriptRoot "out/Libero-$Version-win-x64-$kind.zip"
New-Item -ItemType Directory -Force out | Out-Null
dotnet publish Libero.csproj -c Release -r win-x64 --self-contained (!$FrameworkDependent).ToString() -o $folder -p:DebugType=None -p:Version=$Version
if ($LASTEXITCODE) { throw 'Publish failed' }
if (!(Test-Path "$folder/Libero.exe")) { throw 'Missing executable' }
if (Get-ChildItem $folder -Recurse -Force -Include '.env*','*.log','*.pfx','Libero.API.*') {
    throw 'Unexpected server or private files in package'
}
[IO.Compression.ZipFile]::CreateFromDirectory($folder, "$folder.zip")
Move-Item -LiteralPath "$folder.zip" -Destination $archive -Force
$hash = (Get-FileHash $archive -Algorithm SHA256).Hash
"$hash  $(Split-Path $archive -Leaf)" | Set-Content "$archive.sha256" -Encoding ascii
Write-Host "$archive SHA256 $hash"
