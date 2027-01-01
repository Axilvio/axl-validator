@echo off
chcp 65001 >nul
echo Starting axl_validator...
echo If the window does not appear, check:
echo %LOCALAPPDATA%\axl_validator\logs\startup.log
echo.

set EXE=bin\Release\net8.0-windows\win-x64\publish\axl_validator.exe

if exist "%EXE%" (
    "%EXE%"
) else (
    echo EXE not found: %EXE%
    echo Build first:
    echo .\build-win-x64.ps1
    pause
)
