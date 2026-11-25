@echo off
rem BetterRadio build: BetterRadio.exe + ..\BetterRadio-Setup.exe
rem Run from the source folder (next to BetterRadio.cs/.html/.ico/installer.nsi). No admin needed.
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

echo [1/2] Compiling BetterRadio.exe ...
"%CSC%" /nologo /target:winexe /out:BetterRadio.exe /win32icon:BetterRadio.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll BetterRadio.cs || exit /b 1

echo [2/2] Building installer ...
"%NSIS%" /V2 installer.nsi || exit /b 1

echo.
echo Done: %~dp0..\BetterRadio-Setup.exe
endlocal
