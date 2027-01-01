@echo off
setlocal
cd /d "%~dp0" || exit /b 1
if not exist "RimWorld.exe" goto missing
if not exist "ClassicDefaults\Config\ModsConfig.xml" goto profile
rem Copy only missing files. Keep the player's settings even if the defaults are newer.
"%SystemRoot%\System32\robocopy.exe" "ClassicDefaults" "ClassicData" /S /XC /XN /XO /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
if errorlevel 8 goto failed

:profile
if not exist "ClassicData\Config\ModsConfig.xml" goto missing
if /i "%~1"=="--prepare-only" exit /b 0
start "" "RimWorld.exe" "-savedatafolder=%~dp0ClassicData"
exit /b

:failed
echo Could not copy HSK presets. Check write access to ClassicData and free disk space.
goto error

:missing
echo Extract the HSK Classic package next to RimWorld.exe in a RimWorld 1.7 folder.
:error
if /i "%~1"=="--prepare-only" exit /b 1
pause
exit /b 1
