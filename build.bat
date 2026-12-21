@echo off
setlocal
cd /d "%~dp0"

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [ERROR] .NET Framework 4.x compiler ^(csc.exe^) not found.
  exit /b 1
)

"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32manifest:app.manifest ^
  /win32icon:app.ico /resource:app.ico,app.ico /out:VoiceRecorder.exe ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  src\*.cs src\Audio\*.cs src\Storage\*.cs

if errorlevel 1 (
  echo [ERROR] Build failed.
  exit /b 1
)
echo [OK] Built VoiceRecorder.exe
