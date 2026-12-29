@echo off
setlocal
rem Compile Gladiators Plus et prepare le dossier a distribuer : build\GladiatorsPlus
rem Avec les outils de build Visual Studio, le resultat est identique a chaque fois ; sinon, le csc fourni par Windows suffit.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
set CSC=%FW%\csc.exe
set OPT=
set VSW=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe
if exist "%VSW%" for /f "delims=" %%i in ('call "%VSW%" -latest -products * -find MSBuild\Current\Bin\Roslyn\csc.exe') do set CSC=%%i
if /i not "%CSC%"=="%FW%\csc.exe" set OPT=/noconfig /langversion:5 /deterministic+ /pathmap:"%~dp0."=. /lib:"%FW%" /r:System.dll
set D=build\GladiatorsPlus
if not exist %D%\game-files mkdir %D%\game-files
"%CSC%" /nologo %OPT% /target:winexe /platform:x86 /optimize+ /codepage:65001 /out:%D%\GladiatorsPlus.exe /win32icon:src\gladiators-plus.ico /win32manifest:src\app.manifest /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:"%FW%\System.IO.Compression.dll" /r:"%FW%\System.IO.Compression.FileSystem.dll" src\*.cs
if errorlevel 1 exit /b 1
copy /y tiers\d3drm\d3drm.dll %D%\game-files\ >nul && copy /y paquet\README.txt %D%\ >nul && copy /y ..\LICENSE %D%\ >nul
exit /b %ERRORLEVEL%
