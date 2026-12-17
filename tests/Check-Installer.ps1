# Run on a clean Windows test account. Uses temporary app and shortcut paths and
# the normal per-user product registration. Never remove a pre-existing install.
[CmdletBinding()]
param([switch]$UseDefaultPaths)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$msi = (Get-Item -LiteralPath (Join-Path $root 'out\SteamVR-Sim-Mode-0.1.0-x64.msi')).FullName
$original = Join-Path $root 'out\SteamVRSimMode.exe'
$product = '{2EFD75F7-257F-43A2-85B9-579200C7AD66}'
$marker = 'HKCU:\Software\SteamVRSimMode'
$installer = New-Object -ComObject WindowsInstaller.Installer
function ProductState {
    $installer.GetType().InvokeMember('ProductState','GetProperty',$null,$installer,@($product))
}
if ((ProductState) -ne -1 -or (Test-Path -LiteralPath $marker)) { throw 'Existing installation detected.' }
$existing = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Sim Mode for SteamVR.lnk'
if (Test-Path -LiteralPath $existing) { throw 'An existing shortcut would conflict with this test.' }
$test = Join-Path $root ('out\check ' + [guid]::NewGuid().ToString('N'))
$app = Join-Path $test 'Application'
$links = Join-Path $test 'Desktop'
# Directory overrides apply to one msiexec invocation. Pass the same values on removal.
$paths = ' INSTALLDIR="' + $app + '" LINKDIR="' + $links + '"'
if ($UseDefaultPaths) {
    $app = Join-Path $env:LOCALAPPDATA 'Programs\SteamVRSimMode'
    if (Test-Path -LiteralPath $app) { throw 'Default install directory exists.' }
    $links = [Environment]::GetFolderPath('DesktopDirectory')
    $paths = ''
}
$exe = Join-Path $app 'SteamVRSimMode.exe'
$lnk = Join-Path $links 'Sim Mode for SteamVR.lnk'
$null = New-Item -ItemType Directory -Path $test
if (-not $UseDefaultPaths) { $null = New-Item -ItemType Directory -Path $links }
function Run-Msi([string]$operation,[string]$log) {
    $params = $operation + ' /qn /norestart /L*v "' + (Join-Path $test $log) + '"'
    $p = Start-Process -FilePath "$env:WINDIR\System32\msiexec.exe" -ArgumentList $params -Wait -PassThru
    if ($p.ExitCode -ne 0) {
        Select-String -Path (Join-Path $test $log) -Pattern 'Return value 3|Error [0-9]{4}|Installation failed' -Context 3,0 | Select-Object -First 4 | Out-String | Write-Host
        throw "Windows Installer exit $($p.ExitCode). Log folder $test"
    }
}
try {
    Run-Msi ('/i "' + $msi + '"' + $paths) 'install.log'
    if ((ProductState) -ne 5) { throw 'Product missing after installation.' }
    if (!(Test-Path -LiteralPath $lnk)) { throw 'Test shortcut missing.' }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($lnk)
    if ($shortcut.TargetPath -ne $exe) { throw "Wrong shortcut target $($shortcut.TargetPath)" }
    if ((Get-FileHash -LiteralPath $exe).Hash -ne (Get-FileHash -LiteralPath $original).Hash) { throw 'Installed file differs.' }
    $proc = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru -Wait
    if ($proc.ExitCode -ne 0) { throw "Self-test exit $($proc.ExitCode)" }
    Write-Host 'Installer, desktop shortcut, file hash and installed app checks passed.'
} finally {
    if ((ProductState) -eq 5) {
        Run-Msi ('/x ' + $product + $paths) 'uninstall.log'
    }
}
if ((ProductState) -ne -1 -or (Test-Path $exe) -or (Test-Path $lnk) -or (Test-Path $existing) -or (Test-Path $marker)) {
    throw 'Product registration or installed contents remain.'
}
Remove-Item -LiteralPath $test -Force -Recurse
Write-Host 'Uninstall checks passed.'
