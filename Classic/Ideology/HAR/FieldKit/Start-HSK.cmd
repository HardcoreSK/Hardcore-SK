@echo off
setlocal
cd /d "%~dp0" || exit /b 1
if not exist "RimWorld.exe" goto missing
if not exist "Data\Ideology\About\About.xml" goto missing
if not exist "Data\Ideology\Assets.zip" goto missing
if not exist "IdeologyDefaults\Config\ModsConfig.xml" goto profile
rem Copy only missing files. Keep the player's settings even if the defaults are newer.
"%SystemRoot%\System32\robocopy.exe" "IdeologyDefaults" "IdeologyData" /S /XC /XN /XO /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
if errorlevel 8 goto failed

:profile
if not exist "IdeologyData\Config\ModsConfig.xml" goto missing
if /i "%~1"=="--prepare-only" exit /b 0
if not exist "Mods\HSK_FieldKit\Assemblies\HSKFieldKit.dll" goto missing
if not exist "Mods\HSK_FieldKit\HSKVersionDispatch.dll" goto missing
if defined DOTNET_STARTUP_HOOKS (
    set "DOTNET_STARTUP_HOOKS=%DOTNET_STARTUP_HOOKS%;%~dp0Mods\HSK_FieldKit\HSKVersionDispatch.dll"
) else (
    set "DOTNET_STARTUP_HOOKS=%~dp0Mods\HSK_FieldKit\HSKVersionDispatch.dll"
)
start "" "RimWorld.exe" "-savedatafolder=%~dp0IdeologyData"
exit /b

:failed
echo Could not copy HSK presets. Check write access to IdeologyData and free disk space.
goto error

:missing
echo Extract the HSK Ideology package next to RimWorld.exe in a RimWorld 1.7 folder with Ideology installed.
:error
if /i "%~1"=="--prepare-only" exit /b 1
pause
exit /b 1
