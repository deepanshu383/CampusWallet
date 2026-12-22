@echo off
setlocal
cd /d "%~dp0"
call Run.cmd build
if errorlevel 1 (
    pause
    exit /b 1
)
start "" "bin\Release\CampusWallet.exe" --demo
