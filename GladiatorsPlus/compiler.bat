@echo off
setlocal
rem Compile Gladiators Plus avec le csc fourni par Windows (.NET Framework 4)
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
"%FW%\csc.exe" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /out:GladiatorsPlus.exe /win32icon:src\gladiators-plus.ico /win32manifest:src\app.manifest /resource:tiers\d3drm\d3drm.dll,d3drm.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:"%FW%\System.IO.Compression.dll" /r:"%FW%\System.IO.Compression.FileSystem.dll" src\*.cs
exit /b %ERRORLEVEL%
