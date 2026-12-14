@echo off
rem Clean build. The version is read from src\version.txt and the output goes to the surum-X.Y.Z folder.
setlocal
cd /d "%~dp0"
set /p VER=<src\version.txt
set FW=%WINDIR%\Microsoft.NET
set OUT=surum-%VER%
if not exist "%OUT%" mkdir "%OUT%"
"%FW%\Framework\v4.0.30319\csc.exe" /nologo /warn:4 /optimize+ /platform:x86 /target:winexe /codepage:65001 /out:"%OUT%\IslesGuard.exe" src\guard\GuardMain.cs src\Bars.cs || exit /b 1
"%FW%\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /warn:4 /optimize+ /platform:x64 /target:winexe /codepage:65001 /r:System.Security.dll /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll /out:"%OUT%\Isles.exe" src\*.cs || exit /b 1
copy /y src\cmd\*.cmd "%OUT%" >nul
if not exist "%OUT%\fonts" mkdir "%OUT%\fonts"
copy /y src\fonts\* "%OUT%\fonts\" >nul || exit /b 1
exit /b 0

