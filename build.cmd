@echo off
rem BetterRadio build: BetterRadio.exe + ..\BetterRadio-Setup.exe
rem Run from the source folder (next to BetterRadio.cs/.html/.ico/installer.nsi). No admin needed.
rem
rem Optional code signing (strongly recommended - unsigned, rare exes are what AV machine-learning flags):
rem   set SIGN_THUMBPRINT=<SHA1 thumbprint of a code-signing cert in Cert:\CurrentUser\My>
rem   set SIGN_TS=<RFC 3161 timestamp URL>      (optional, default http://timestamp.digicert.com)
rem   set SIGNTOOL=<full path to signtool.exe>  (optional, otherwise PATH / Windows SDK is searched)
rem Signs BetterRadio.exe, Uninstall.exe and BetterRadio-Setup.exe. Needs NSIS 3.08+.
rem No key or password is stored here: the private key stays in the cert store / token.
setlocal
cd /d "%~dp0"

for %%F in (BetterRadio.cs BetterRadio.html BetterRadio.ico installer.nsi) do (
  if not exist "%%F" ( echo [ERROR] Missing %%F & exit /b 1 )
)

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" ( echo [ERROR] .NET Framework 4.x csc.exe not found & exit /b 1 )

set "NSIS=%ProgramFiles(x86)%\NSIS\makensis.exe"
if not exist "%NSIS%" set "NSIS=%ProgramFiles%\NSIS\makensis.exe"
if not exist "%NSIS%" ( where makensis >nul 2>&1 && set "NSIS=makensis" )
if not exist "%NSIS%" if not "%NSIS%"=="makensis" ( echo [ERROR] makensis not found - install NSIS 3.x & exit /b 1 )

set "NSISDEFS="
if not defined SIGN_THUMBPRINT goto :nosign
if not defined SIGN_TS set "SIGN_TS=http://timestamp.digicert.com"
if defined SIGNTOOL if exist "%SIGNTOOL%" goto :havesigntool
set "SIGNTOOL="
for /f "delims=" %%S in ('where signtool 2^>nul') do if not defined SIGNTOOL set "SIGNTOOL=%%S"
if defined SIGNTOOL goto :havesigntool
rem Newest Windows SDK x64 signtool (dir sorts version folders ascending; last match wins)
for /f "delims=" %%S in ('dir /b /s /o:n "%ProgramFiles(x86)%\Windows Kits\10\bin\signtool.exe" 2^>nul ^| findstr /i "\\x64\\"') do set "SIGNTOOL=%%S"
if not defined SIGNTOOL ( echo [ERROR] SIGN_THUMBPRINT is set but signtool.exe was not found - install the Windows SDK or set SIGNTOOL & exit /b 1 )
:havesigntool
echo Signing with cert %SIGN_THUMBPRINT% using "%SIGNTOOL%"
set NSISDEFS="/DSIGN_THUMBPRINT=%SIGN_THUMBPRINT%" "/DSIGNTOOL=%SIGNTOOL%" "/DSIGN_TS=%SIGN_TS%"
goto :build
:nosign
echo [WARN] SIGN_THUMBPRINT not set - building UNSIGNED binaries (more likely to be flagged by AV/SmartScreen)

:build
echo [1/2] Compiling BetterRadio.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /out:BetterRadio.exe /win32icon:BetterRadio.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll BetterRadio.cs || exit /b 1

if not defined SIGN_THUMBPRINT goto :installer
"%SIGNTOOL%" sign /sha1 %SIGN_THUMBPRINT% /fd SHA256 /tr "%SIGN_TS%" /td SHA256 /q BetterRadio.exe || ( echo [ERROR] Signing BetterRadio.exe failed & exit /b 1 )
"%SIGNTOOL%" verify /pa /q BetterRadio.exe || ( echo [ERROR] Signature check failed on BetterRadio.exe & exit /b 1 )

:installer
echo [2/2] Building installer ...
"%NSIS%" /V2 %NSISDEFS% installer.nsi || exit /b 1

if not defined SIGN_THUMBPRINT goto :done
"%SIGNTOOL%" verify /pa /q "..\BetterRadio-Setup.exe" || ( echo [ERROR] Signature check failed on BetterRadio-Setup.exe & exit /b 1 )

:done
echo.
echo Done: %~dp0..\BetterRadio-Setup.exe
endlocal
