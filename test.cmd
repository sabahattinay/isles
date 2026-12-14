@echo off
rem Automated tests. The real taskbar, registry, clipboard, mouse and keyboard are not used.
setlocal
cd /d "%~dp0"
set /p VER=<src\version.txt
call "%~dp0build.cmd" || exit /b 1
if not exist tests\out\fonts mkdir tests\out\fonts
copy /y src\fonts\*.ttf tests\out\fonts\ >nul || exit /b 1
if not exist tests\out mkdir tests\out
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /platform:x64 /target:exe /codepage:65001 /main:Tests /r:System.Management.dll /r:System.Security.dll /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll /out:tests\out\IslesTests.exe tests\*.cs src\*.cs || exit /b 1
tests\out\IslesTests.exe surum-%VER%\Isles.exe
exit /b %errorlevel%
