Unicode true
!include "MUI2.nsh"

!define APP_VERSION "2.0.4"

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
VIAddVersionKey "CompanyName" "Better Radio"
VIAddVersionKey "FileDescription" "Better Radio Setup"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "© 2026"

; Optional Authenticode signing of the uninstaller and the setup exe.
; build.cmd passes these defines when SIGN_THUMBPRINT is set; otherwise nothing is signed.
!ifdef SIGN_THUMBPRINT
  !if ${NSIS_PACKEDVERSION} < 0x03008000
    !error "Signing needs NSIS 3.08 or newer (!uninstfinalize)"
  !endif
  !ifndef SIGNTOOL
    !define SIGNTOOL "signtool.exe"
  !endif
  !ifndef SIGN_TS
    !define SIGN_TS "http://timestamp.digicert.com"
  !endif
  !define SIGN_CMD '"${SIGNTOOL}" sign /sha1 ${SIGN_THUMBPRINT} /fd SHA256 /tr ${SIGN_TS} /td SHA256 /q "%1"'
  !uninstfinalize '${SIGN_CMD}' = 0
  !finalize '${SIGN_CMD}' = 0
!endif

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

; Close a running Better Radio gracefully (no taskkill: force-killing processes from an
; installer is a behaviour-monitoring red flag).
; 1. Broadcast the app's registered "BetterRadio.Quit" message (builds that include this change
;    exit even when hidden in the tray).
; 2. Older builds: WM_CLOSE to the main window (only works when it isn't closing to tray).
; 3. Wait up to 5 s for the single-instance mutex to go away; then ask the user (Retry/Cancel).
!macro CloseRunningApp
  StrCpy $3 0
  System::Call 'user32::RegisterWindowMessage(t "BetterRadio.Quit") i .r1'
  IntCmp $1 0 +2
    System::Call 'user32::PostMessage(p 0xFFFF, i r1, p 0, p 0)'   ; HWND_BROADCAST
  FindWindow $0 "" "BetterRadio"
  IntCmp $0 0 +2
    SendMessage $0 16 0 0 /TIMEOUT=2000   ; WM_CLOSE
  close_wait:
    System::Call 'kernel32::OpenMutex(i 0x00100000, i 0, t "BetterRadio_SingleInstance") p .r0'   ; SYNCHRONIZE
    IntCmp $0 0 close_done
    System::Call 'kernel32::CloseHandle(p r0)'
    IntOp $3 $3 + 1
    IntCmp $3 50 0 close_sleep 0
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Better Radio is still running.$\r$\n$\r$\nExit it from its tray icon (right-click > Exit), then click Retry." /SD IDCANCEL IDRETRY +2
      Abort
    StrCpy $3 0
    System::Call 'user32::PostMessage(p 0xFFFF, i r1, p 0, p 0)'
  close_sleep:
    Sleep 100
    Goto close_wait
  close_done:
!macroend

Section "BetterRadio" SecMain
  SectionIn RO

  !insertmacro CloseRunningApp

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

  ; Tell Explorer icons changed (SHCNE_ASSOCCHANGED) so shortcuts refresh without a reboot.
  ; (ie4uinit.exe -show was removed: it is a known LOLBin and launching it looks suspicious.)
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
SectionEnd

Section "Uninstall"
  !insertmacro CloseRunningApp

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
