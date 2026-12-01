@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project "Tests\Regression\PioneerPlanner.Regression.csproj" --configuration Release -- "%CD%\Data"
set "RESULT=%ERRORLEVEL%"
echo.
if "%RESULT%"=="0" (echo All regression groups passed.) else (echo Regression tests failed or could not build. Exit code: %RESULT%)
pause
exit /b %RESULT%
