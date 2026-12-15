Unicode true
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"

!define APPNAME   "SPECS"
!define FULLNAME  "SPECS - Diagnóstico del sistema"
!define VERSION   "2.9.0"
!define PUBLISHER "Dj Sonic"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\SPECS-DjSonic"
!ifndef SRCDIR
  !define SRCDIR "publish"
!endif

Name "${FULLNAME} (Edición Dj Sonic)"
OutFile "SPECS-2.9-Instalador-DjSonic.exe"
InstallDir "$PROGRAMFILES64\SPECS"
InstallDirRegKey HKLM "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "SPECS 2.9 · Edición Dj Sonic"

VIProductVersion "2.9.0.0"
VIAddVersionKey /LANG=1034 "ProductName" "${FULLNAME}"
VIAddVersionKey /LANG=1034 "CompanyName" "${PUBLISHER}"
VIAddVersionKey /LANG=1034 "FileDescription" "Instalador de SPECS - Edición Dj Sonic"
VIAddVersionKey /LANG=1034 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1034 "LegalCopyright" "© 2026 Dj Sonic · basado en SPECS © unupunct (MIT)"

!define MUI_ICON   "djsonic.ico"
!define MUI_UNICON "djsonic.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Bienvenido al instalador de SPECS 2.9"
!define MUI_WELCOMEPAGE_TEXT "Este asistente instalará SPECS — Diagnóstico del sistema, Edición Dj Sonic.$\r$\n$\r$\nAnaliza procesador, placa madre, memoria, gráficos, discos (salud SMART), sensores y red, con gráficos en tiempo real, widget de escritorio, optimización del sistema y skins personalizables.$\r$\n$\r$\nHacé clic en Siguiente para continuar."
!define MUI_FINISHPAGE_RUN "$INSTDIR\SPECS.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir SPECS ahora"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "LICENCIA_u16.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Spanish"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "SPECS requiere Windows 10 u 11 de 64 bits."
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

Section "SPECS (obligatorio)" SecMain
  SectionIn RO
  ; Si hay una versión anterior abierta, cerrarla
  nsExec::Exec 'taskkill /IM SPECS.exe /F'
  SetOutPath "$INSTDIR"
  RMDir /r "$INSTDIR\runtimes"
  File /r "${SRCDIR}\*.*"
  File "LICENCIA.txt"
  File "djsonic.ico"
  ; Erradicar el ícono original: borrar el archivo viejo y los accesos directos de versiones anteriores
  Delete "$INSTDIR\specs.ico"
  Delete "$DESKTOP\SPECS.lnk"
  Delete "$SMPROGRAMS\SPECS\*.lnk"

  CreateDirectory "$SMPROGRAMS\SPECS"
  CreateShortcut "$SMPROGRAMS\SPECS\SPECS - Diagnóstico del sistema.lnk" "$INSTDIR\SPECS.exe" "" "$INSTDIR\SPECS.exe" 0
  CreateShortcut "$SMPROGRAMS\SPECS\Desinstalar SPECS.lnk" "$INSTDIR\Desinstalar.exe"

  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayName"     "${FULLNAME} (Edición Dj Sonic)"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayVersion"  "${VERSION}"
  WriteRegStr   HKLM "${UNINSTKEY}" "Publisher"       "${PUBLISHER}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayIcon"     "$INSTDIR\SPECS.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr   HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr   HKLM "${UNINSTKEY}" "URLInfoAbout"    "https://github.com/unupunct/SPECS"
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 155000
SectionEnd

Section "Acceso directo en el escritorio" SecDesktop
  CreateShortcut "$DESKTOP\SPECS.lnk" "$INSTDIR\SPECS.exe" "" "$INSTDIR\SPECS.exe" 0
SectionEnd

Section /o "Iniciar SPECS con Windows" SecStartup
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "SPECS-DjSonic" '"$INSTDIR\SPECS.exe" --inicio-windows'
SectionEnd

Section "-RefrescarIconos"
  ; Pide a Windows que vuelva a leer los íconos (evita que quede el ícono viejo en caché)
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0x1000, p 0, p 0)'
  nsExec::Exec '"$SYSDIR\ie4uinit.exe" -show'
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain}    "Archivos del programa, menú Inicio y desinstalador."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Crea un ícono de SPECS en el escritorio."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "Abre SPECS en la bandeja de notificaciones al encender la PC. Se puede cambiar después en Apariencia."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  nsExec::Exec 'taskkill /IM SPECS.exe /F'
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "SPECS-DjSonic"
  nsExec::Exec 'schtasks /Delete /TN "SPECS - Edicion Dj Sonic" /F'
  Delete "$DESKTOP\SPECS.lnk"
  RMDir /r "$SMPROGRAMS\SPECS"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "${UNINSTKEY}"
  MessageBox MB_YESNO|MB_ICONQUESTION "¿Borrar también tus preferencias y registros de SPECS?" IDNO +3
    RMDir /r "$APPDATA\SPECS"
    RMDir /r "$LOCALAPPDATA\SPECS"
SectionEnd
