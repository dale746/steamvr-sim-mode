@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Missing the 64-bit .NET Framework compiler.
  exit /b 1
)
if not exist out mkdir out
"%CSC%" /nologo /warn:4 /warnaserror+ /target:winexe /platform:x64 /optimize+ /debug- /out:out\SteamVRSimMode.exe /win32icon:assets\SimMode.ico /win32manifest:src\app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll src\Program.cs src\SimRuntime.cs
if errorlevel 1 exit /b 1
start "" /wait "out\SteamVRSimMode.exe" --self-test
if errorlevel 1 (
  echo Sim mode checks failed.
  exit /b 1
)
echo Windows checks passed.
if /i "%~1"=="portable" exit /b 0
"%WINDIR%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -File "%~dp0tools\Build-Msi.ps1"
if errorlevel 1 exit /b 1
popd
endlocal
