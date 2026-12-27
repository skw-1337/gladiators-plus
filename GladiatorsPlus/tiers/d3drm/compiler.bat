@echo off
rem Recompile d3drm.dll (x86, sans CRT) avec les outils de build Visual Studio 2022. Inutile pour compiler le lanceur.
setlocal
cd /d "%~dp0"
set VCV=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat
if not exist "%VCV%" set VCV=%ProgramFiles%\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars32.bat
call "%VCV%" >nul 2>&1
cl /nologo /O1 /GS- /arch:IA32 /fp:precise /LD d3drm.c /link /NODEFAULTLIB /ENTRY:DllMain /DEF:d3drm.def /OUT:d3drm.dll /MACHINE:X86 /Brepro kernel32.lib
set R=%ERRORLEVEL%
del d3drm.obj d3drm.lib d3drm.exp 2>nul
exit /b %R%
