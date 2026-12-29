@echo off
rem Compile et lance les tests (aucun fichier du jeu).
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
if not exist build\game-files mkdir build\game-files
copy /y tiers\d3drm\d3drm.dll build\game-files\ >nul
"%FW%\csc.exe" /nologo /target:exe /platform:x86 /optimize+ /codepage:65001 /main:GladiatorsPlus.Tests /out:build\Tests.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:"%FW%\System.IO.Compression.dll" /r:"%FW%\System.IO.Compression.FileSystem.dll" tests\Tests.cs src\*.cs
if errorlevel 1 exit /b 1
build\Tests.exe
exit /b %ERRORLEVEL%
