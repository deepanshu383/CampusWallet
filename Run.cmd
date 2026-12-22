@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "bin\Release" mkdir "bin\Release"
"%compiler%" /nologo /target:winexe /codepage:65001 /optimize+ /out:bin\Release\CampusWallet.exe /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll,System.Net.Http.dll,System.Runtime.Serialization.dll,System.Xml.dll Program.cs CloudClient.cs AccountDialogs.cs Database.cs Ledger.cs Style.cs Dashboard.cs GuideDialog.cs MainForm.cs Dialogs.cs
if errorlevel 1 (
    echo Build failed. Close any running copy of Campus Wallet before rebuilding.
    if /i not "%~1"=="build" pause
    exit /b 1
)
if /i "%~1"=="build" exit /b 0
if exist "cloud-api.txt" copy /Y "cloud-api.txt" "bin\Release\cloud-api.txt" >nul
start "" "bin\Release\CampusWallet.exe"
