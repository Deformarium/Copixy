@echo off
rem Moves leftovers out of the project folder into _work\Trash\<date_time>\ (nothing is deleted).
rem   - test builds in the root: Copixy-*.exe (Copixy.exe from build.cmd stays)
rem   - compiler leftovers in the root: *.pdb, *.rsp
rem   - files that are no longer part of the project (list below)
setlocal EnableDelayedExpansion
cd /d "%~dp0"

rem Files removed from the project (sources, old README screenshots). Add new names here, separated by spaces.
set OBSOLETE=src\FontPicker.cs docs\screenshots\02_Features.jpg docs\screenshots\04_Menu.jpg docs\screenshots\05_Settings.jpg docs\screenshots\03_Zoom.jpg docs\screenshots\05_Features.jpg docs\screenshots\06_Settings.jpg docs\screenshots\07_DarkTheme.jpg docs\screenshots\08_Start.jpg

for /f %%t in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HHmmss"') do set TS=%%t
set TRASH=_work\Trash\%TS%
set /a N=0
set /a FAIL=0

for %%f in (Copixy-*.exe *.pdb *.rsp %OBSOLETE%) do (
    if exist "%%f" (
        if not exist "!TRASH!" mkdir "!TRASH!"
        move /y "%%f" "!TRASH!\%%~nxf" >nul 2>&1
        if exist "%%f" (
            echo   skipped ^(in use?^): %%f
            set /a FAIL+=1
        ) else (
            echo   moved: %%f
            set /a N+=1
        )
    )
)

if !N!==0 if !FAIL!==0 echo Nothing to clean up.
if !N! gtr 0 echo.& echo !N! file^(s^) moved to !TRASH!
if !FAIL! gtr 0 echo !FAIL! file^(s^) could not be moved - close Copixy and run again.
echo.
pause
