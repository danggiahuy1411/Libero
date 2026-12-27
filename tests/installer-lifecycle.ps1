#requires -Version 7.0
#requires -RunAsAdministrator
param([Parameter(Mandatory)][string]$Previous)
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true') {
    throw 'Run only on a disposable GitHub-hosted Windows runner'
}
$root = Split-Path $PSScriptRoot
$current = (Get-Item -LiteralPath "$root/out/Libero-1.5.0-x64.msi").FullName
$Previous = (Get-Item -LiteralPath $Previous).FullName
$exe = "$env:ProgramFiles\Libero\Libero.exe"
$shortcut = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) Libero.lnk
function Get-LiberoRegistration {
    Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
        Where-Object DisplayName -eq Libero
}
if ((Get-LiberoRegistration) -or (Test-Path (Split-Path $exe)) -or (Test-Path $shortcut)) {
    throw 'Runner already has Libero'
}
foreach ($path in $Previous,$current) {
    if ((Get-FileHash $path).Hash -ne (Get-Content "$path.sha256" -Raw).Split(' ')[0]) { throw 'Checksum mismatch' }
}
function Invoke-MsiStep($step,$action,$path,$expected=0) {
    $log = "$root\obj\$step.log"
    Write-Host "Running $step on $path"
    $p = Start-Process msiexec.exe -ArgumentList "$action ""$path"" /qn /norestart /L*v ""$log""" -PassThru -Wait -WindowStyle Hidden
    if ($p.ExitCode -ne $expected) {
        if (Test-Path $log) { Get-Content $log -Tail 15 | Write-Host }
        throw "$step returned $($p.ExitCode)"
    }
    Write-Host "PASS $step"
}
function Assert-Client($version) {
    $apps = @(Get-LiberoRegistration)
    if (!$version) {
        if ($apps.Count -or (Test-Path $exe) -or (Test-Path $shortcut)) { throw 'Incomplete removal' }
        return
    }
    Write-Host "Registration $($apps.DisplayVersion), binary $((Get-Item $exe).VersionInfo.FileVersion), shortcut $(Test-Path $shortcut)"
    if ($apps.Count -ne 1 -or $apps[0].DisplayVersion -ne $version -or
        (Get-Item $exe).VersionInfo.FileVersion -ne "$version.0" -or !(Test-Path $shortcut)) {
        throw "Invalid installation for $version"
    }
}
Invoke-MsiStep fresh /i $current
Assert-Client '1.5.0'
Invoke-MsiStep uninstall /x $current
Assert-Client
Invoke-MsiStep baseline /i $Previous
Assert-Client '1.4.0'
Invoke-MsiStep upgrade /i $current
Assert-Client '1.5.0'
Invoke-MsiStep downgrade /i $Previous 1603
if (!(Select-String -SimpleMatch 'A newer version of Libero is already installed.' -Path "$root/obj/downgrade.log" -Quiet)) {
    throw 'Unexpected cause of downgrade failure'
}
Assert-Client '1.5.0'
Invoke-MsiStep cleanup /x $current
Assert-Client
