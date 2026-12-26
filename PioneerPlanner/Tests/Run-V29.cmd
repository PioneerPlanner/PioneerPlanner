@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0.." || exit /b 1
title PioneerPlanner V1.0.1 - Verification
set "FAILED="
set "LOGDIR=%TEMP%\PioneerPlanner-V1.0.1-%RANDOM%-%RANDOM%"
mkdir "%LOGDIR%" 2>nul
if errorlevel 1 (
    echo Impossible de creer le dossier des journaux temporaires.
    popd
    pause
    exit /b 1
)
echo PioneerPlanner V1.0.1 - 5 suites de tests
echo Fermez PioneerPlanner avant les tests si sa compilation est bloquee.
echo Les calculs peuvent prendre plusieurs minutes.
echo Journaux dans "%LOGDIR%"
echo.
call :suite 1 Regression PioneerPlanner.Regression
call :suite 2 Optimizer PioneerPlanner.Optimizer.Tests
call :suite 3 MagFeeder PioneerPlanner.MagFeeder.Tests
call :suite 4 Shops PioneerPlanner.Shops.Tests
call :suite 5 Techniques PioneerPlanner.Techniques.Tests
echo.
echo Journaux dans "%LOGDIR%"
popd
if defined FAILED (
    echo ECHEC - suites a verifier %FAILED%
    pause
    exit /b 1
)
echo V1.0.1 - 5 suites sur 5 reussies.
pause
exit /b 0

:suite
echo [%1/5] %2 en cours...
dotnet run --project "Tests\%2\%3.csproj" --configuration Release -- "%CD%\Data" >"%LOGDIR%\%2.log" 2>&1
if errorlevel 1 goto failed
if "%2"=="Regression" (
    findstr /C:"RESULT: 251 groups passed, 0 failed." "%LOGDIR%\%2.log"
    if errorlevel 1 goto failed
)
echo [OK] %2
exit /b 0

:failed
echo [ECHEC] %2
type "%LOGDIR%\%2.log"
set "FAILED=%FAILED% %2"
exit /b 1
