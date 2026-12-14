@echo off
rem Builds only, does not run tests.
cd /d "%~dp0.."
call "%CD%\build.cmd" || exit /b 1
if not exist tests\out\fonts mkdir tests\out\fonts
copy /y src\fonts\*.ttf tests\out\fonts\ >nul || exit /b 1
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /platform:x64 /target:exe /codepage:65001 /main:Tests /r:System.Management.dll /r:System.Security.dll /lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll /out:tests\out\IslesTests.exe tests\*.cs src\*.cs
