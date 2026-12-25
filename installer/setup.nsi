; All-In-One Manual HDD Repair Tool - Windows x64 NSIS Modern UI 2 Installer
!include "MUI2.nsh"
!include "x64.nsh"

!define APP_NAME "All-In-One Manual HDD Repair Tool"
!define APP_SHORT "HDDRepairTool"
!define APP_VERSION "1.0.0"
!define APP_PUBLISHER "HDD Lab Tools"
!define APP_EXE "AllInOneHDDRepairTool.exe"
!define UNINSTALL_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_SHORT}"

Name "${APP_NAME} v${APP_VERSION}"
OutFile "/home/antigravity/HDDRepairTool/dist/AllInOne-HDD-Repair-Tool-Setup-v1.0.exe"
InstallDir "$PROGRAMFILES64\${APP_NAME}"
InstallDirRegKey HKLM "Software\${APP_SHORT}" "InstallDir"
RequestExecutionLevel admin
Unicode True
SetCompressor /SOLID lzma

; Branding & Icons
!define MUI_ICON "/home/antigravity/HDDRepairTool/Assets/app.ico"
!define MUI_UNICON "/home/antigravity/HDDRepairTool/Assets/app.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "/home/antigravity/HDDRepairTool/installer/welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "/home/antigravity/HDDRepairTool/installer/welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "/home/antigravity/HDDRepairTool/installer/header.bmp"
!define MUI_HEADERIMAGE_RIGHT
!define MUI_ABORTWARNING

; Welcome & Finish customization
!define MUI_WELCOMEPAGE_TITLE "Welcome to ${APP_NAME} Setup"
!define MUI_WELCOMEPAGE_TEXT "This wizard will install ${APP_NAME} v${APP_VERSION} (64-bit) on your PC.$\r$\n$\r$\nIncluded Modules:$\r$\n• Multi-Brand Drive Diagnostics (WD, Seagate, Toshiba, Hitachi/HGST)$\r$\n• Live S.M.A.R.T. & Self-Test Engine$\r$\n• Surface Scan & Bad Sector Latency Map$\r$\n• Raw Hex Sector Editor & MBR/GPT Decoder$\r$\n• Bad-Sector Resilient HDD Imager & Data Recovery Carver$\r$\n• PCB ROM/BIOS Analyzer & USB-TTL COM Terminal$\r$\n$\r$\nClick Next to continue."

!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Launch ${APP_NAME}"

; Installer Pages
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "/home/antigravity/HDDRepairTool/installer/LICENSE.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

; Uninstaller Pages
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

; Version metadata on Setup.exe
VIProductVersion "1.0.0.0"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductName" "${APP_NAME}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileDescription" "${APP_NAME} Windows Installer"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "LegalCopyright" "Copyright (c) 2026 ${APP_PUBLISHER}"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP|MB_OK "This application requires 64-bit Windows (x64)."
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

Section "Core Application (Required)" SecCore
  SectionIn RO
  SetOutPath "$INSTDIR"

  ; Copy compiled self-contained Windows x64 executable and icon
  File "/home/antigravity/HDDRepairTool/publish/win-x64/${APP_EXE}"
  File "/home/antigravity/HDDRepairTool/Assets/app.ico"
  File "/home/antigravity/HDDRepairTool/installer/LICENSE.txt"

  ; Write installation path and Add/Remove Programs entries
  WriteRegStr HKLM "Software\${APP_SHORT}" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayIcon" "$INSTDIR\app.ico"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINSTALL_REG_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTALL_REG_KEY}" "NoRepair" 1

  WriteUninstaller "$INSTDIR\Uninstall.exe"
SectionEnd

Section "Start Menu Shortcuts" SecStartMenu
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\app.ico" 0
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\Uninstall ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\app.ico" 0
SectionEnd

Section "Desktop Shortcut" SecDesktop
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\app.ico" 0
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecCore} "Installs the self-contained 64-bit All-In-One Manual HDD Repair Tool executable (no separate .NET runtime required)."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartMenu} "Creates Start Menu shortcuts for launching and uninstalling the application."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Places a convenient Desktop shortcut icon."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  SetRegView 64
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\Uninstall ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"

  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\app.ico"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"

  DeleteRegKey HKLM "${UNINSTALL_REG_KEY}"
  DeleteRegKey HKLM "Software\${APP_SHORT}"
SectionEnd
