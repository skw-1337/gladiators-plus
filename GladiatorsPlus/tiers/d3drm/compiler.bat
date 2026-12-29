@echo off
rem Recompile d3drm.dll (x86, CRT statique) avec les outils de build Visual Studio 2022. Inutile pour compiler le lanceur.
rem Apres un changement : reporter le SHA-256 affiche dans src\Jeu.cs (ShaD3drm), un test le verifie.
setlocal
cd /d "%~dp0"
set VCV=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat
if not exist "%VCV%" set VCV=%ProgramFiles%\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars32.bat
call "%VCV%" >nul 2>&1
rc /nologo /fo d3drm.res d3drm.rc
if errorlevel 1 exit /b 1
cl /nologo /W3 /O1 /MT /GS /arch:IA32 /fp:precise /LD d3drm.c d3drm.res /link /DEF:d3drm.def /OUT:d3drm.dll /MACHINE:X86 /Brepro kernel32.lib user32.lib
set R=%ERRORLEVEL%
del d3drm.obj d3drm.res d3drm.lib d3drm.exp 2>nul
if "%R%"=="0" certutil -hashfile d3drm.dll SHA256
exit /b %R%
