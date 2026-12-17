# Windows Installer database built with the Windows Installer COM API.
# A per-user MSI with one file, one desktop shortcut and no custom actions.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'out'
$version = '0.1.0'
$msi = Join-Path $out "SteamVR-Sim-Mode-$version-x64.msi"
$app = Get-Item -LiteralPath (Join-Path $out 'SteamVRSimMode.exe')
$icon = Join-Path $root 'assets\SimMode.ico'
$build = Join-Path $out ('msi-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $build
$staging = Join-Path $build 'package.msi'
function Invoke-Installer($obj, [string]$method, [object[]]$values = @()) {
    # Unwrap PowerShell-decorated strings before passing them as COM variants.
    for ($i = 0; $i -lt $values.Length; $i++) {
        $values[$i] = $values[$i].PSObject.BaseObject
    }
    $obj.GetType().InvokeMember($method, 'InvokeMethod', $null, $obj, $values)
}
function Import-Table([string]$data) {
    $lines = $data.TrimEnd([char[]]"`r`n") -split "\r?\n"
    $name = ($lines[2] -split '~')[0]
    $file = $name + '.idt'
    $idt = (($lines -join "`r`n") + "`r`n").Replace('~',"`t")
    [IO.File]::WriteAllText((Join-Path $build $file), $idt, [Text.Encoding]::ASCII)
    try { Invoke-Installer $database 'Import' @($build,$file) }
    catch { throw "Cannot import $name. $_" }
}
function Add-Binary([string]$query,[string]$source) {
    $view = Invoke-Installer $database 'OpenView' @($query)
    $record = Invoke-Installer $installer 'CreateRecord' @(1)
    Invoke-Installer $record 'SetStream' @(1,$source)
    Invoke-Installer $view 'Execute' @($record)
    Invoke-Installer $view 'Close'
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($record)
}
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = Invoke-Installer $installer 'OpenDatabase' @($staging,3)
try {
    $info = $database.GetType().InvokeMember('SummaryInformation','GetProperty',$null,$database,@(20))
    # PID_WORDCOUNT = 2 (embedded cabinet) + 8 (no elevation).
    $summary = @{ 1=1252; 2='Installation Database'; 3='Sim Mode for SteamVR';
        4='SteamVR Sim Mode project'; 7='x64;1033'; 9=[guid]::NewGuid().ToString('B').ToUpperInvariant();
        14=500; 15=10; 18='Windows Installer'; 19=2 }
    foreach ($id in $summary.Keys) {
        $null = $info.GetType().InvokeMember('Property','SetProperty',$null,$info,@([int]$id,$summary[$id]))
    }
    Invoke-Installer $info 'Persist'
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($info)

    Import-Table @"
Property~Value
s72~l0
Property~Property
ProductCode~{2EFD75F7-257F-43A2-85B9-579200C7AD66}
UpgradeCode~{CF2DB948-FBCD-4D8D-A7D5-1A03E808F827}
ProductName~Sim Mode for SteamVR
ProductVersion~$version
Manufacturer~SteamVR Sim Mode project
ProductLanguage~1033
ARPProductIcon~SimMode.ico
ARPNOMODIFY~1
INSTALLLEVEL~1
"@
    Import-Table @'
Directory~Directory_Parent~DefaultDir
s72~S72~l255
Directory~Directory
TARGETDIR~~SourceDir
LocalAppDataFolder~TARGETDIR~.
DesktopFolder~TARGETDIR~.
LINKDIR~DesktopFolder~.
UserPrograms~LocalAppDataFolder~Programs
INSTALLDIR~UserPrograms~SIMMODE|SteamVRSimMode
'@
    Import-Table @'
Feature~Feature_Parent~Title~Description~Display~Level~Directory_~Attributes
s38~S38~L64~L255~I2~i2~S72~i2
Feature~Feature
Main~~Sim Mode for SteamVR~Sim dashboard helper~1~1~INSTALLDIR~0
'@
    Import-Table @'
Component~ComponentId~Directory_~Attributes~Condition~KeyPath
s72~S38~s72~i2~S255~S72
Component~Component
App~{EDCBAEF2-715A-4D59-A6E6-62D73D190510}~INSTALLDIR~260~~InstallMarker
'@
    Import-Table @'
Feature_~Component_
s38~s72
FeatureComponents~Feature_~Component_
Main~App
'@
    Import-Table @"
File~Component_~FileName~FileSize~Version~Language~Attributes~Sequence
s72~s72~l255~i4~S72~S20~I2~i2
File~File
SimExe~App~SIMMODE.EXE|SteamVRSimMode.exe~$($app.Length)~$version.0~~512~1
"@
    Import-Table @'
DiskId~LastSequence~DiskPrompt~Cabinet~VolumeLabel~Source
i2~i4~L64~S255~S32~S72
Media~DiskId
1~1~~#Sim.cab~~
'@
    Import-Table @"
Registry~Root~Key~Name~Value~Component_
s72~i2~l255~L255~L0~s72
Registry~Registry
InstallMarker~1~Software\SteamVRSimMode~Version~$version~App
"@
    Import-Table @'
Shortcut~Directory_~Name~Component_~Target~Arguments~Description~Hotkey~Icon_~IconIndex~ShowCmd~WkDir
s72~s72~l128~s72~s72~S255~L255~I2~S72~I2~I2~S72
Shortcut~Shortcut
DesktopLink~LINKDIR~SIMMODE|Sim Mode for SteamVR~App~[#SimExe]~~Dismiss the dashboard in supported VR sims. Open again to stop.~~SimMode.ico~0~1~INSTALLDIR
'@
    Import-Table @'
FileKey~Component_~FileName~DirProperty~InstallMode
s72~s72~L255~s72~i2
RemoveFile~FileKey
RemoveAppDir~App~~INSTALLDIR~2
'@
    Import-Table @'
Action~Condition~Sequence
s72~S255~I2
InstallExecuteSequence~Action
CostInitialize~~800
FileCost~~900
CostFinalize~~1000
InstallValidate~~1400
InstallInitialize~~1500
ProcessComponents~~1600
UnpublishFeatures~~1800
RemoveRegistryValues~~2600
RemoveShortcuts~~3200
RemoveFiles~~3500
InstallFiles~~4000
CreateShortcuts~~4500
WriteRegistryValues~~5000
RegisterUser~~6000
RegisterProduct~~6100
PublishFeatures~~6300
PublishProduct~~6400
InstallFinalize~~6600
'@
    Import-Table @'
Action~Condition~Sequence
s72~S255~I2
InstallUISequence~Action
CostInitialize~~800
FileCost~~900
CostFinalize~~1000
ExecuteAction~~1300
'@
    Import-Table @'
Action~Condition~Sequence
s72~S255~I2
AdminExecuteSequence~Action
CostInitialize~~800
FileCost~~900
CostFinalize~~1000
InstallValidate~~1400
InstallInitialize~~1500
InstallAdminPackage~~3900
InstallFiles~~4000
InstallFinalize~~6600
'@
    $view = Invoke-Installer $database 'OpenView' @('CREATE TABLE `Icon` (`Name` CHAR(72) NOT NULL, `Data` OBJECT NOT NULL PRIMARY KEY `Name`)')
    Invoke-Installer $view 'Execute'
    Invoke-Installer $view 'Close'
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
    Add-Binary 'INSERT INTO `Icon` (`Name`,`Data`) VALUES (''SimMode.ico'',?)' $icon
    $cab = Join-Path $build 'Sim.cab'
    Copy-Item -LiteralPath $app.FullName -Destination (Join-Path $build 'SimExe')
    Push-Location -LiteralPath $build
    try {
        & "$env:WINDIR\System32\makecab.exe" /D CompressionType=MSZIP SimExe Sim.cab | Out-Null
        if ($LASTEXITCODE) { throw 'Cabinet creation failed.' }
    } finally { Pop-Location }
    Add-Binary 'INSERT INTO `_Streams` (`Name`,`Data`) VALUES (''Sim.cab'',?)' $cab
    Invoke-Installer $database 'Commit'
} finally {
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
    $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
}
Copy-Item -LiteralPath $staging -Destination $msi -Force
Remove-Item -LiteralPath $build -Recurse -Force
$hash = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($msi+'.sha256', $hash+'  '+[IO.Path]::GetFileName($msi)+"`n", [Text.Encoding]::ASCII)
Write-Host "Built $msi"
Write-Host "SHA256 $hash"
