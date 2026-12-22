@echo off
setlocal
cd /d "%~dp0"
node -e "if (+process.versions.node.split('.')[0] < 22) process.exit(1)" >nul 2>nul
if errorlevel 1 (
    echo Install Node.js 22 or newer from https://nodejs.org/ and open this file again.
    pause
    exit /b 1
)
where npm.cmd >nul 2>nul
if errorlevel 1 (
    echo The Node.js installer must include npm.
    pause
    exit /b 1
)
if not exist "server\node_modules\mongodb\package.json" (
    echo Installing MongoDB driver for the first run...
    call npm.cmd ci --prefix server --omit=dev --ignore-scripts --no-audit --no-fund
    if errorlevel 1 goto failed
)
call Run.cmd build
if errorlevel 1 goto failed
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%compiler%" /nologo /target:exe /codepage:65001 /out:bin\Release\StartCloud.exe server\Start.cs
if errorlevel 1 goto failed
"bin\Release\StartCloud.exe"
if errorlevel 1 goto failed
exit /b 0
:failed
echo Cloud startup did not finish. See CLOUD_SETUP.md. For local access, open Run.cmd.
pause
exit /b 1
