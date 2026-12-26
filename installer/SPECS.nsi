Unicode true
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"

!define APPNAME   "SPECS OPTIMUS"
!define FULLNAME  "SPECS OPTIMUS - Diagnóstico y Optimización del Sistema"
!define VERSION   "3.1.0"
!define PUBLISHER "Dj Sonic"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\SPECS-OPTIMUS"
!define RUNVALUE  "SPECS-OPTIMUS"
!define TASKNAME  "SPECS OPTIMUS"
; Nombres de versiones anteriores (2.x): se migran y se borran al instalar
!define OLDKEY    "Software\Microsoft\Windows\CurrentVersion\Uninstall\SPECS-DjSonic"
!define OLDRUN    "SPECS-DjSonic"
!define OLDTASK   "SPECS - Edicion Dj Sonic"
!ifndef SRCDIR
  !define SRCDIR "publish"
!endif
; Firma digital opcional (requiere un certificado de firma de código):
;   makensis -DSIGNCMD="firmar.cmd" SPECS.nsi   → firma el instalador y el desinstalador
!ifdef SIGNCMD
  !finalize '${SIGNCMD} "%1"'
  !uninstfinalize '${SIGNCMD} "%1"'
!endif

Name "${APPNAME}"
OutFile "SPECS-OPTIMUS-3.1-Instalador.exe"
InstallDir "$PROGRAMFILES64\SPECS OPTIMUS"
InstallDirRegKey HKLM "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION}"

VIProductVersion "3.1.0.0"

!define MUI_ICON   "optimus.ico"
!define MUI_UNICON "optimus.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "$(WelcomeTitle)"
!define MUI_WELCOMEPAGE_TEXT "$(WelcomeText)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\SPECS.exe"
!define MUI_FINISHPAGE_RUN_TEXT "$(FinishRun)"
; Cuadro para elegir el idioma: arranca marcado el que ya se usa en el programa o, en una instalación nueva, el de
; Windows (inglés si Windows está en otro idioma)
!define MUI_LANGDLL_WINDOWTITLE "SPECS OPTIMUS"
!define MUI_LANGDLL_INFO "Elegí el idioma · Choose the language · Escolha o idioma"
!define MUI_LANGDLL_ALWAYSSHOW

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE $(LicenseFile)
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
; El primero es el idioma de reserva (inglés, el universal)
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Spanish"
!insertmacro MUI_LANGUAGE "PortugueseBR"
!insertmacro MUI_RESERVEFILE_LANGDLL

LicenseLangString LicenseFile ${LANG_ENGLISH}      "LICENSE_en_u16.txt"
LicenseLangString LicenseFile ${LANG_SPANISH}      "LICENCIA_u16.txt"
LicenseLangString LicenseFile ${LANG_PORTUGUESEBR} "LICENCA_pt_u16.txt"

LangString WelcomeTitle ${LANG_SPANISH}      "Bienvenido al instalador de ${APPNAME} 3.1"
LangString WelcomeTitle ${LANG_ENGLISH}      "Welcome to the ${APPNAME} 3.1 installer"
LangString WelcomeTitle ${LANG_PORTUGUESEBR} "Bem-vindo ao instalador do ${APPNAME} 3.1"
LangString WelcomeText ${LANG_SPANISH}      "Este asistente instalará ${APPNAME} - Diagnóstico y Optimización del Sistema.$\r$\n$\r$\nAnaliza procesador, placa madre, memoria, gráficos, discos (salud SMART), sensores y red, con gráficos en tiempo real, contador de FPS con historial de partidas, widgets de escritorio, alertas, modo juego, inicio automático, desinstalador con búsqueda de restos, optimización del sistema, apagado programado, reinicio en modo seguro y apariencias personalizables.$\r$\n$\r$\nSi tenés instalada una versión anterior de SPECS, se reemplaza y se conservan tus preferencias.$\r$\n$\r$\nHacé clic en Siguiente para continuar."
LangString WelcomeText ${LANG_ENGLISH}      "This wizard will install ${APPNAME} - System Diagnostics and Optimization.$\r$\n$\r$\nIt analyzes the processor, motherboard, memory, graphics, disks (SMART health), sensors and network, with real-time charts, an FPS counter with game session history, desktop widgets, alerts, game mode, autostart manager, uninstaller with leftover search, system optimization, scheduled shutdown, restart into safe mode and customizable looks.$\r$\n$\r$\nIf an earlier version of SPECS is installed, it's replaced and your preferences are kept.$\r$\n$\r$\nClick Next to continue."
LangString WelcomeText ${LANG_PORTUGUESEBR} "Este assistente vai instalar o ${APPNAME} - Diagnóstico e Otimização do Sistema.$\r$\n$\r$\nAnalisa processador, placa-mãe, memória, gráficos, discos (saúde SMART), sensores e rede, com gráficos em tempo real, contador de FPS com histórico de partidas, widgets de área de trabalho, alertas, modo jogo, inicialização automática, desinstalador com busca de restos, otimização do sistema, desligamento programado, reinício no modo de segurança e aparências personalizáveis.$\r$\n$\r$\nSe houver uma versão anterior do SPECS instalada, ela será substituída e suas preferências serão mantidas.$\r$\n$\r$\nClique em Avançar para continuar."
LangString FinishRun ${LANG_SPANISH}      "Abrir ${APPNAME} ahora"
LangString FinishRun ${LANG_ENGLISH}      "Open ${APPNAME} now"
LangString FinishRun ${LANG_PORTUGUESEBR} "Abrir o ${APPNAME} agora"
LangString Need64 ${LANG_SPANISH}      "${APPNAME} requiere Windows 10 u 11 de 64 bits."
LangString Need64 ${LANG_ENGLISH}      "${APPNAME} requires 64-bit Windows 10 or 11."
LangString Need64 ${LANG_PORTUGUESEBR} "O ${APPNAME} requer Windows 10 ou 11 de 64 bits."
LangString SecMainName ${LANG_SPANISH}      "${APPNAME} (obligatorio)"
LangString SecMainName ${LANG_ENGLISH}      "${APPNAME} (required)"
LangString SecMainName ${LANG_PORTUGUESEBR} "${APPNAME} (obrigatório)"
LangString SecDesktopName ${LANG_SPANISH}      "Acceso directo en el escritorio"
LangString SecDesktopName ${LANG_ENGLISH}      "Desktop shortcut"
LangString SecDesktopName ${LANG_PORTUGUESEBR} "Atalho na área de trabalho"
LangString SecStartupName ${LANG_SPANISH}      "Iniciar ${APPNAME} con Windows"
LangString SecStartupName ${LANG_ENGLISH}      "Start ${APPNAME} with Windows"
LangString SecStartupName ${LANG_PORTUGUESEBR} "Iniciar o ${APPNAME} com o Windows"
LangString DescMain ${LANG_SPANISH}      "Archivos del programa, menú Inicio y desinstalador. Reemplaza versiones anteriores de SPECS."
LangString DescMain ${LANG_ENGLISH}      "Program files, Start menu and uninstaller. Replaces earlier versions of SPECS."
LangString DescMain ${LANG_PORTUGUESEBR} "Arquivos do programa, menu Iniciar e desinstalador. Substitui versões anteriores do SPECS."
LangString DescDesktop ${LANG_SPANISH}      "Crea un ícono de ${APPNAME} en el escritorio."
LangString DescDesktop ${LANG_ENGLISH}      "Creates a ${APPNAME} icon on the desktop."
LangString DescDesktop ${LANG_PORTUGUESEBR} "Cria um ícone do ${APPNAME} na área de trabalho."
LangString DescStartup ${LANG_SPANISH}      "Abre ${APPNAME} en la bandeja de notificaciones al encender la PC. Se puede cambiar después en Configuración."
LangString DescStartup ${LANG_ENGLISH}      "Opens ${APPNAME} in the notification area when the PC starts. It can be changed later in Settings."
LangString DescStartup ${LANG_PORTUGUESEBR} "Abre o ${APPNAME} na área de notificação ao ligar o PC. Pode ser alterado depois em Configurações."
LangString UninstLink ${LANG_SPANISH}      "Desinstalar ${APPNAME}"
LangString UninstLink ${LANG_ENGLISH}      "Uninstall ${APPNAME}"
LangString UninstLink ${LANG_PORTUGUESEBR} "Desinstalar o ${APPNAME}"
LangString AskDelete ${LANG_SPANISH}      "¿Borrar también tus preferencias y registros de ${APPNAME}?"
LangString AskDelete ${LANG_ENGLISH}      "Also delete your ${APPNAME} preferences and logs?"
LangString AskDelete ${LANG_PORTUGUESEBR} "Apagar também suas preferências e registros do ${APPNAME}?"

VIAddVersionKey /LANG=${LANG_SPANISH} "ProductName" "${FULLNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "FileDescription" "Instalador de ${APPNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_SPANISH} "LegalCopyright" "Basado en SPECS © unupunct (MIT) · Créditos: Dj Sonic"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductName" "${APPNAME} - System Diagnostics and Optimization"
VIAddVersionKey /LANG=${LANG_ENGLISH} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileDescription" "${APPNAME} installer"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "LegalCopyright" "Based on SPECS © unupunct (MIT) · Credits: Dj Sonic"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "ProductName" "${APPNAME} - Diagnóstico e Otimização do Sistema"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "FileDescription" "Instalador do ${APPNAME}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "LegalCopyright" "Baseado no SPECS © unupunct (MIT) · Créditos: Dj Sonic"

Var StartupWanted

; Idioma del instalador: el que ya se usa en SPECS OPTIMUS (si está instalado) o, si no, el de Windows: español y
; portugués por su idioma principal (cualquier variante regional); cualquier otro idioma, inglés.
Function DetectLanguage
  ; Si SPECS OPTIMUS ya está instalado, se propone el idioma que se está usando en el programa (el elegido en
  ; Configuración): así una actualización no lo vuelve a cambiar al de Windows.
  ReadRegStr $0 HKCU "Software\SPECS OPTIMUS" "Language"
  ${If} $0 == "es"
    StrCpy $LANGUAGE ${LANG_SPANISH}
    Return
  ${ElseIf} $0 == "pt"
    StrCpy $LANGUAGE ${LANG_PORTUGUESEBR}
    Return
  ${ElseIf} $0 == "en"
    StrCpy $LANGUAGE ${LANG_ENGLISH}
    Return
  ${EndIf}
  System::Call 'kernel32::GetUserDefaultUILanguage() i .r0'
  IntOp $1 $0 & 0x3FF
  ${If} $1 = 0x0A
    StrCpy $LANGUAGE ${LANG_SPANISH}
  ${ElseIf} $1 = 0x16
    StrCpy $LANGUAGE ${LANG_PORTUGUESEBR}
  ${Else}
    StrCpy $LANGUAGE ${LANG_ENGLISH}
  ${EndIf}
FunctionEnd

Function .onInit
  Call DetectLanguage
  !insertmacro MUI_LANGDLL_DISPLAY
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "$(Need64)"
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

Function un.onInit
  SetRegView 64
  ; el desinstalador habla el idioma elegido al instalar
  ReadRegStr $0 HKLM "${UNINSTKEY}" "InstallerLanguage"
  ${If} $0 != ""
    StrCpy $LANGUAGE $0
  ${EndIf}
FunctionEnd

; Quita la versión anterior (SPECS 2.x): archivos, accesos directos, registro e inicio automático.
; Si tenía el inicio con Windows activo, se recuerda para activarlo con el nombre nuevo.
Function MigrateOld
  StrCpy $StartupWanted "0"
  nsExec::ExecToStack '"$SYSDIR\schtasks.exe" /Query /TN "${OLDTASK}"'
  Pop $0
  Pop $1
  ${If} $0 == 0
    StrCpy $StartupWanted "1"
    nsExec::Exec '"$SYSDIR\schtasks.exe" /Delete /TN "${OLDTASK}" /F'
  ${EndIf}
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${OLDRUN}"
  ${If} $0 != ""
    StrCpy $StartupWanted "1"
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${OLDRUN}"
  ${EndIf}

  ReadRegStr $0 HKLM "${OLDKEY}" "InstallLocation"
  ${If} $0 != ""
  ${AndIf} $0 != $INSTDIR
    ; sólo se borra una carpeta que termine en \SPECS y contenga SPECS.exe
    StrCpy $1 $0 "" -6
    ${If} $1 == "\SPECS"
    ${AndIf} ${FileExists} "$0\SPECS.exe"
      RMDir /r "$0"
    ${EndIf}
  ${EndIf}
  DeleteRegKey HKLM "${OLDKEY}"
  Delete "$DESKTOP\SPECS.lnk"
  RMDir /r "$SMPROGRAMS\SPECS"
FunctionEnd

Section "$(SecMainName)" SecMain
  SectionIn RO
  ; Si hay una versión abierta, cerrarla
  nsExec::Exec '"$SYSDIR\taskkill.exe" /IM SPECS.exe /F'
  Sleep 500
  Call MigrateOld
  SetOutPath "$INSTDIR"
  RMDir /r "$INSTDIR\runtimes"
  File /r "${SRCDIR}\*.*"
  File "LICENCIA.txt"
  File "LICENSE_en.txt"
  File "LICENCA_pt.txt"
  ; Idioma elegido en la instalación: SPECS OPTIMUS lo adopta la próxima vez que se abre (después se cambia en Configuración)
  ${If} $LANGUAGE == ${LANG_SPANISH}
    StrCpy $2 "es"
  ${ElseIf} $LANGUAGE == ${LANG_PORTUGUESEBR}
    StrCpy $2 "pt"
  ${Else}
    StrCpy $2 "en"
  ${EndIf}
  FileOpen $3 "$INSTDIR\idioma.txt" w
  FileWrite $3 $2
  FileClose $3
  File "optimus.ico"
  Delete "$INSTDIR\specs.ico"
  Delete "$INSTDIR\djsonic.ico"
  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}\*.lnk"

  CreateDirectory "$SMPROGRAMS\${APPNAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\${APPNAME}.lnk" "$INSTDIR\SPECS.exe" "" "$INSTDIR\SPECS.exe" 0
  Delete "$SMPROGRAMS\${APPNAME}\Desinstalar ${APPNAME}.lnk"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\$(UninstLink).lnk" "$INSTDIR\Desinstalar.exe"

  ; Inicio automático que venía de la versión anterior: la app lo pasa a la tarea programada al abrirse como administrador
  ${If} $StartupWanted == "1"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${RUNVALUE}" '"$INSTDIR\SPECS.exe" --inicio-windows'
  ${EndIf}

  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayName"     "${APPNAME}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayVersion"  "${VERSION}"
  WriteRegStr   HKLM "${UNINSTKEY}" "Publisher"       "${PUBLISHER}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayIcon"     "$INSTDIR\SPECS.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr   HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr   HKLM "${UNINSTKEY}" "URLInfoAbout"    "https://github.com/unupunct/SPECS"
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 160000
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallerLanguage" "$LANGUAGE"
SectionEnd

Section "$(SecDesktopName)" SecDesktop
  CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\SPECS.exe" "" "$INSTDIR\SPECS.exe" 0
SectionEnd

Section /o "$(SecStartupName)" SecStartup
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${RUNVALUE}" '"$INSTDIR\SPECS.exe" --inicio-windows'
SectionEnd

Section "-RefrescarIconos"
  ; Pide a Windows que vuelva a leer los íconos (evita que quede el ícono viejo en caché)
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0x1000, p 0, p 0)'
  nsExec::Exec '"$SYSDIR\ie4uinit.exe" -show'
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain}    "$(DescMain)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(DescDesktop)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "$(DescStartup)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  nsExec::Exec '"$SYSDIR\taskkill.exe" /IM SPECS.exe /F'
  ; Apagado programado: borra las tareas, la entrada de arranque del modo seguro y el RunOnce
  ExecWait '"$INSTDIR\SPECS.exe" --desinstalar-energia'
  ; Por si el programa no pudo hacerlo: RunOnce del modo seguro y marca en HKLM.
  ; En modo seguro la tarea de limpieza, que solo usa programas de Windows, no depende de estos restos.
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\RunOnce" "*SPECSOPTIMUS"
  DeleteRegKey HKLM "SOFTWARE\SPECS OPTIMUS"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${RUNVALUE}"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${OLDRUN}"
  nsExec::Exec '"$SYSDIR\schtasks.exe" /Delete /TN "${TASKNAME}" /F'
  nsExec::Exec '"$SYSDIR\schtasks.exe" /Delete /TN "${OLDTASK}" /F'
  Delete "$DESKTOP\${APPNAME}.lnk"
  RMDir /r "$SMPROGRAMS\${APPNAME}"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\SPECS OPTIMUS"   ; idioma recordado para el instalador
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "$(AskDelete)" /SD IDNO IDNO fin
    ; «RMDir /r» entra en las uniones y borraría la carpeta de destino; «rd» quita solo la unión. Son carpetas que
    ; cualquier programa del usuario puede cambiar y esto corre como administrador. /d: sin comandos automáticos de cmd.
    nsExec::Exec '"$SYSDIR\cmd.exe" /d /c rd /s /q "$APPDATA\SPECS"'
    nsExec::Exec '"$SYSDIR\cmd.exe" /d /c rd /s /q "$LOCALAPPDATA\SPECS"'
  fin:
SectionEnd
