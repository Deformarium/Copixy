@echo off
rem Builds the release files into dist\:
rem   Copixy.exe            the app itself (same file as before: settings in %APPDATA%)
rem   Copixy-Portable.zip   Copixy.exe + portable.txt (settings in a Data folder next to the exe) + LICENSE
rem   Copixy-Setup.exe      installer (Inno Setup 6 must be installed: https://jrsoftware.org/isdl.php, or "winget install JRSoftware.InnoSetup")
rem The version comes from Copixy.exe (AssemblyFileVersion in src\Program.cs).
setlocal
cd /d "%~dp0"

call build.cmd || exit /b 1

for /f "usebackq delims=" %%v in (`powershell -NoProfile -Command "$v=[version][Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path 'Copixy.exe').Path).FileVersion; $s=''+$v.Major+'.'+$v.Minor; if ($v.Build -gt 0) { $s+='.'+$v.Build }; $s"`) do set VER=%%v
if "%VER%"=="" (echo Could not read the version of Copixy.exe & exit /b 1)
echo Version %VER%

if exist dist rmdir /s /q dist
mkdir dist
copy /y Copixy.exe dist\Copixy.exe >nul

rem ---- portable zip ----
set PK=%TEMP%\copixy_portable
if exist "%PK%" rmdir /s /q "%PK%"
mkdir "%PK%\Copixy"
copy /y Copixy.exe "%PK%\Copixy\" >nul
copy /y installer\portable.txt "%PK%\Copixy\" >nul
copy /y LICENSE "%PK%\Copixy\LICENSE.txt" >nul
powershell -NoProfile -Command "Compress-Archive -Path '%PK%\Copixy' -DestinationPath 'dist\Copixy-Portable.zip' -Force" || exit /b 1
rmdir /s /q "%PK%"

rem ---- installer ----
set ISCC=
for %%p in ("%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" "%ProgramFiles%\Inno Setup 6\ISCC.exe" "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe") do if exist %%p set ISCC=%%~p
if not defined ISCC for /f "delims=" %%p in ('where ISCC.exe 2^>nul') do set ISCC=%%p
if not defined ISCC (
  echo.
  echo Inno Setup 6 not found - Copixy-Setup.exe was not built. Install it: winget install JRSoftware.InnoSetup
  exit /b 1
)
"%ISCC%" /Q /DAppVersion=%VER% installer\Copixy.iss || exit /b 1

echo.
echo Done: dist\Copixy.exe, dist\Copixy-Portable.zip, dist\Copixy-Setup.exe
dir /b dist
