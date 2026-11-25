Unicode true
!include "MUI2.nsh"

!define APP_VERSION "2.0.3"

Name "Better Radio"
OutFile "..\BetterRadio-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\BetterRadio"
; Upgrade in place: reuse the folder of an existing install if there is one
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\BetterRadio" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "Better Radio Player"

VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "Better Radio"
VIAddVersionKey "FileDescription" "Better Radio Setup"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "© 2026"

!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\BetterRadio"

!define MUI_ICON "BetterRadio.ico"
!define MUI_UNICON "BetterRadio.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_FUNCTION LaunchApp
!define MUI_FINISHPAGE_RUN_TEXT "Launch Better Radio"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function LaunchApp
  Exec '"$INSTDIR\BetterRadio.exe"'
FunctionEnd

Section "BetterRadio" SecMain
  SectionIn RO

  ; Close BetterRadio if running
  FindWindow $0 "" "BetterRadio"
  StrCmp $0 0 +2
    SendMessage $0 16 0 0  ; WM_CLOSE
  nsExec::ExecToLog 'taskkill /F /IM BetterRadio.exe'
  Sleep 500

  SetOutPath "$INSTDIR"
  File "BetterRadio.exe"
  File "BetterRadio.html"
  File "BetterRadio.ico"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Shortcuts (Start Menu + Desktop) - recreated so they pick up the new icon.
  ; Icon comes from the .ico file, not the exe: Windows' icon cache is keyed by path,
  ; and "BetterRadio.exe,0" can stay stuck on an old icon after an update.
  CreateDirectory "$SMPROGRAMS\Better Radio"
  CreateShortcut "$SMPROGRAMS\Better Radio\Better Radio.lnk" "$INSTDIR\BetterRadio.exe" "" "$INSTDIR\BetterRadio.ico" 0 SW_SHOWNORMAL "" "Better Radio internet radio player"
  CreateShortcut "$SMPROGRAMS\Better Radio\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\Better Radio.lnk" "$INSTDIR\BetterRadio.exe" "" "$INSTDIR\BetterRadio.ico" 0 SW_SHOWNORMAL "" "Better Radio internet radio player"

  ; Apps & Features entry
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "Better Radio"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\BetterRadio.exe"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "Better Radio"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1

  ; Tell Explorer icons changed (SHCNE_ASSOCCHANGED) so shortcuts refresh without a reboot
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
  ; Refresh the per-user icon cache (Win10/11); harmless if it fails
  nsExec::Exec '"$SYSDIR\ie4uinit.exe" -show'
SectionEnd

Section "Uninstall"
  Delete "$INSTDIR\BetterRadio.exe"
  Delete "$INSTDIR\BetterRadio.html"
  Delete "$INSTDIR\BetterRadio.ico"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\Better Radio\Better Radio.lnk"
  Delete "$SMPROGRAMS\Better Radio\Uninstall.lnk"
  RMDir "$SMPROGRAMS\Better Radio"
  Delete "$DESKTOP\Better Radio.lnk"
  ; Clean up old shortcuts from v1
  Delete "$SMPROGRAMS\BetterRadio\BetterRadio.lnk"
  Delete "$SMPROGRAMS\BetterRadio\Uninstall.lnk"
  RMDir "$SMPROGRAMS\BetterRadio"
  Delete "$DESKTOP\BetterRadio.lnk"
  DeleteRegKey HKCU "${UNINST_KEY}"
  ; Notification identity registered by the app at startup
  DeleteRegKey HKCU "Software\Classes\AppUserModelId\BetterRadio.App"
  DeleteRegKey HKCU "Software\Classes\AppUserModelId\BetterRadio.Player"
  Delete "$LOCALAPPDATA\BetterRadio\notify-icon.png"
  RMDir "$LOCALAPPDATA\BetterRadio"
SectionEnd
