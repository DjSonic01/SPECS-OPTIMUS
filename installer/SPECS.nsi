Unicode true
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!define APPNAME   "SPECS OPTIMUS"
!define FULLNAME  "SPECS OPTIMUS - Diagnóstico y Optimización del Sistema"
; La versión se escribe solo acá (o se pasa con -DVERSION=x.y.z)
!ifndef VERSION
  !define VERSION "3.4.0"
!endif
; Versión a mostrar: «3.2» para la 3.2.0 y «3.2.1» para una corrección
!searchparse "${VERSION}" "" VMAYOR "." VMENOR "." VPARCHE
!if "${VPARCHE}" == "0"
  !define VTEXTO "${VMAYOR}.${VMENOR}"
!else
  !define VTEXTO "${VERSION}"
!endif
!define REPO      "https://github.com/DjSonic01/SPECS-OPTIMUS"
!define COPYRIGHT "Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modifications)"
; Carpetas de trabajo de la copia segura
!define NUEVA     "$INSTDIR\_nueva"
!define ANTERIOR  "$INSTDIR\_anterior"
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
OutFile "SPECS-OPTIMUS-${VTEXTO}-Instalador.exe"
InstallDir "$PROGRAMFILES64\SPECS OPTIMUS"
InstallDirRegKey HKLM "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION}"

VIProductVersion "${VERSION}.0"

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

LangString WelcomeTitle ${LANG_SPANISH}      "Bienvenido al instalador de ${APPNAME} ${VTEXTO}"
LangString WelcomeTitle ${LANG_ENGLISH}      "Welcome to the ${APPNAME} ${VTEXTO} installer"
LangString WelcomeTitle ${LANG_PORTUGUESEBR} "Bem-vindo ao instalador do ${APPNAME} ${VTEXTO}"
LangString WelcomeText ${LANG_SPANISH}      "Este asistente instalará ${APPNAME} - Diagnóstico y Optimización del Sistema.$\r$\n$\r$\nAnaliza procesador, placa madre, memoria, gráficos, discos (salud SMART), sensores y red, con gráficos en tiempo real, contador de FPS con historial de partidas, widgets de escritorio, alertas, modo juego, inicio automático, desinstalador con búsqueda de restos, optimización del sistema, apagado programado, reinicio en modo seguro y apariencias personalizables, y se actualiza desde el propio programa.$\r$\n$\r$\nSi tenés instalada una versión anterior de SPECS, se reemplaza y se conservan tus preferencias.$\r$\n$\r$\nHacé clic en Siguiente para continuar."
LangString WelcomeText ${LANG_ENGLISH}      "This wizard will install ${APPNAME} - System Diagnostics and Optimization.$\r$\n$\r$\nIt analyzes the processor, motherboard, memory, graphics, disks (SMART health), sensors and network, with real-time charts, an FPS counter with game session history, desktop widgets, alerts, game mode, autostart manager, uninstaller with leftover search, system optimization, scheduled shutdown, restart into safe mode, customizable looks and updates from within the program.$\r$\n$\r$\nIf an earlier version of SPECS is installed, it's replaced and your preferences are kept.$\r$\n$\r$\nClick Next to continue."
LangString WelcomeText ${LANG_PORTUGUESEBR} "Este assistente vai instalar o ${APPNAME} - Diagnóstico e Otimização do Sistema.$\r$\n$\r$\nAnalisa processador, placa-mãe, memória, gráficos, discos (saúde SMART), sensores e rede, com gráficos em tempo real, contador de FPS com histórico de partidas, widgets de área de trabalho, alertas, modo jogo, inicialização automática, desinstalador com busca de restos, otimização do sistema, desligamento programado, reinício no modo de segurança, aparências personalizáveis e atualização pelo próprio programa.$\r$\n$\r$\nSe houver uma versão anterior do SPECS instalada, ela será substituída e suas preferências serão mantidas.$\r$\n$\r$\nClique em Avançar para continuar."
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
LangString ErrCopia ${LANG_SPANISH}      "No se pudieron copiar los archivos de ${APPNAME}. La instalación quedó como estaba. Comprobá que haya espacio en el disco y volvé a intentar."
LangString ErrCopia ${LANG_ENGLISH}      "The ${APPNAME} files could not be copied. Your installation was left as it was. Check the free disk space and try again."
LangString ErrCopia ${LANG_PORTUGUESEBR} "Não foi possível copiar os arquivos do ${APPNAME}. A instalação ficou como estava. Verifique o espaço em disco e tente de novo."
LangString ErrEnUso ${LANG_SPANISH}      "Hay archivos de ${APPNAME} en uso. Cerrá el programa y volvé a intentar. La instalación quedó como estaba."
LangString ErrEnUso ${LANG_ENGLISH}      "Some ${APPNAME} files are in use. Close the program and try again. Your installation was left as it was."
LangString ErrEnUso ${LANG_PORTUGUESEBR} "Há arquivos do ${APPNAME} em uso. Feche o programa e tente de novo. A instalação ficou como estava."
LangString AskDelete ${LANG_SPANISH}      "¿Borrar también tus preferencias y registros de ${APPNAME}?"
LangString AskDelete ${LANG_ENGLISH}      "Also delete your ${APPNAME} preferences and logs?"
LangString AskDelete ${LANG_PORTUGUESEBR} "Apagar também suas preferências e registros do ${APPNAME}?"

VIAddVersionKey /LANG=${LANG_SPANISH} "ProductName" "${FULLNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "FileDescription" "Instalador de ${APPNAME}"
VIAddVersionKey /LANG=${LANG_SPANISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_SPANISH} "LegalCopyright" "${COPYRIGHT}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "ProductName" "${APPNAME} - System Diagnostics and Optimization"
VIAddVersionKey /LANG=${LANG_ENGLISH} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileDescription" "${APPNAME} installer"
VIAddVersionKey /LANG=${LANG_ENGLISH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_ENGLISH} "LegalCopyright" "${COPYRIGHT}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "ProductName" "${APPNAME} - Diagnóstico e Otimização do Sistema"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "CompanyName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "FileDescription" "Instalador do ${APPNAME}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_PORTUGUESEBR} "LegalCopyright" "${COPYRIGHT}"

Var StartupWanted
Var Actualizar   ; 1 con /ACTUALIZAR (la actualización la pide el propio programa)
Var Elevado      ; " --elevado" con /ELEVADO (el programa corría como administrador)
Var Codigo       ; 0 bien, 2 no se pudieron copiar los archivos, 3 había archivos en uso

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
  StrCpy $Codigo 0
  StrCpy $Actualizar 0
  StrCpy $Elevado ""
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/ACTUALIZAR" $R1
  ${IfNot} ${Errors}
    StrCpy $Actualizar 1
  ${EndIf}
  ClearErrors
  ${GetOptions} $R0 "/ELEVADO" $R1
  ${IfNot} ${Errors}
    StrCpy $Elevado " --elevado"
  ${EndIf}
  Call DetectLanguage
  !insertmacro MUI_LANGDLL_DISPLAY
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "$(Need64)"
    Abort
  ${EndIf}
  SetRegView 64
  ; Se actualiza donde ya está instalado (InstallDirRegKey no ve el registro de 64 bits); /D= tiene prioridad
  ReadRegStr $0 HKLM "${UNINSTKEY}" "InstallLocation"
  ${If} $0 != ""
  ${AndIf} $INSTDIR == "$PROGRAMFILES64\SPECS OPTIMUS"
    StrCpy $INSTDIR $0
  ${EndIf}
  ; Al actualizar, el idioma es el de la instalación
  ${If} $Actualizar == 1
    ReadRegStr $0 HKLM "${UNINSTKEY}" "InstallerLanguage"
    ${If} $0 != ""
      StrCpy $LANGUAGE $0
    ${EndIf}
  ${EndIf}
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

; El programa puede arrancar con permisos de administrador: fuera de «Archivos de programa» la carpeta heredaría permiso
; de escritura para cualquiera, y otro programa podría cambiar SPECS.exe. Solo si la carpeta es la propia (\SPECS OPTIMUS).
Function Proteger
  StrLen $0 "$PROGRAMFILES64\"
  StrCpy $1 $INSTDIR $0
  StrCpy $2 $INSTDIR "" -14
  ${If} $1 != "$PROGRAMFILES64\"
  ${AndIf} $2 == "\${APPNAME}"
    nsExec::Exec '"$SYSDIR\icacls.exe" "$INSTDIR" /setowner *S-1-5-32-544 /T /C /Q'
    Pop $0
    nsExec::Exec '"$SYSDIR\icacls.exe" "$INSTDIR" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX /C /Q'
    Pop $0
    nsExec::Exec '"$SYSDIR\icacls.exe" "$INSTDIR\*" /reset /T /C /Q'
    Pop $0
  ${EndIf}
FunctionEnd

; ---- Copia segura ----
; Los archivos se extraen en _nueva y recién con todos en el disco se cambian por los instalados, que pasan a
; _anterior. Si algo falla se deshace. SPECS.exe sale primero y entra último: si el equipo se apaga en el medio,
; su falta indica que hay que restaurar. Los archivos que no son del programa no se tocan.

; Anota en $PLUGINSDIR\lista.txt las entradas de la carpeta $R9 (para moverlas sin recorrerla al mismo tiempo)
Function Listar
  InitPluginsDir
  FileOpen $R8 "$PLUGINSDIR\lista.txt" w
  FindFirst $R7 $R6 "$R9\*.*"
  ${DoWhile} $R6 != ""
    ${If} $R6 != "."
    ${AndIf} $R6 != ".."
      FileWriteUTF16LE $R8 "$R6$\r$\n"
    ${EndIf}
    FindNext $R7 $R6
  ${Loop}
  FindClose $R7
  FileClose $R8
FunctionEnd

; Siguiente nombre de la lista abierta en $R8, en $R1 (vacío al terminar)
Function Siguiente
  ClearErrors
  FileReadUTF16LE $R8 $R1
  ${If} ${Errors}
    StrCpy $R1 ""
  ${Else}
    StrCpy $R1 $R1 -2
  ${EndIf}
FunctionEnd

; Devuelve a su lugar todo lo que está en _anterior
Function RestaurarAnterior
  StrCpy $R9 "${ANTERIOR}"
  Call Listar
  FileOpen $R8 "$PLUGINSDIR\lista.txt" r
  ${Do}
    Call Siguiente
    ${IfThen} $R1 == "" ${|} ${ExitDo} ${|}
    ${If} ${FileExists} "$INSTDIR\$R1\*.*"
      RMDir /r "$INSTDIR\$R1"
    ${Else}
      Delete "$INSTDIR\$R1"
    ${EndIf}
    Rename "${ANTERIOR}\$R1" "$INSTDIR\$R1"
  ${Loop}
  FileClose $R8
FunctionEnd

; Restos de una instalación cortada a la mitad (apagón, proceso terminado)
Function RecuperarCorte
  ${IfNot} ${FileExists} "$INSTDIR\SPECS.exe"
  ${AndIf} ${FileExists} "${ANTERIOR}\SPECS.exe"
    Call RestaurarAnterior
    ${IfNot} ${FileExists} "$INSTDIR\SPECS.exe"
      StrCpy $Codigo 3
      Call Fallar
    ${EndIf}
  ${EndIf}
  RMDir /r "${NUEVA}"
  RMDir /r "${ANTERIOR}"
FunctionEnd

; $R0 = 1 si SPECS.exe o SPECS.dll no se pueden abrir para escribir (programa abierto o archivo tomado)
Function EnUso
  StrCpy $R0 0
  ${If} ${FileExists} "$INSTDIR\SPECS.exe"
    ClearErrors
    FileOpen $R1 "$INSTDIR\SPECS.exe" a
    ${If} ${Errors}
      StrCpy $R0 1
    ${Else}
      FileClose $R1
    ${EndIf}
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\SPECS.dll"
    ClearErrors
    FileOpen $R1 "$INSTDIR\SPECS.dll" a
    ${If} ${Errors}
      StrCpy $R0 1
    ${Else}
      FileClose $R1
    ${EndIf}
  ${EndIf}
FunctionEnd

; Espera hasta que se liberen; $R2 = cantidad de intentos de medio segundo
Function EsperarLibre
  ${Do}
    Call EnUso
    ${IfThen} $R0 = 0 ${|} ${ExitDo} ${|}
    ${IfThen} $R2 = 0 ${|} ${ExitDo} ${|}
    IntOp $R2 $R2 - 1
    Sleep 500
  ${Loop}
FunctionEnd

; Cambia la versión instalada por la de _nueva; si algo falla deja todo como estaba
Function Reemplazar
  CreateDirectory "${ANTERIOR}"
  StrCpy $R9 "${NUEVA}"
  Call Listar
  ClearErrors
  ${If} ${FileExists} "$INSTDIR\SPECS.exe\*.*"
    Goto deshacer
  ${ElseIf} ${FileExists} "$INSTDIR\SPECS.exe"
    Rename "$INSTDIR\SPECS.exe" "${ANTERIOR}\SPECS.exe"
    IfErrors deshacer
  ${EndIf}
  ; Bibliotecas nativas de una versión anterior que la nueva ya no trae
  ${IfNot} ${FileExists} "${NUEVA}\runtimes"
  ${AndIf} ${FileExists} "$INSTDIR\runtimes\*.*"
    Rename "$INSTDIR\runtimes" "${ANTERIOR}\runtimes"
    IfErrors deshacer
  ${EndIf}
  FileOpen $R8 "$PLUGINSDIR\lista.txt" r
  ${Do}
    Call Siguiente
    ${IfThen} $R1 == "" ${|} ${ExitDo} ${|}
    ${If} $R1 != "SPECS.exe"
      ${If} ${FileExists} "$INSTDIR\$R1"
        ; una carpeta donde va un archivo (o al revés) no la puso el programa: no se toca
        StrCpy $R2 0
        ${IfThen} ${FileExists} "$INSTDIR\$R1\*.*" ${|} StrCpy $R2 1 ${|}
        StrCpy $R3 0
        ${IfThen} ${FileExists} "${NUEVA}\$R1\*.*" ${|} StrCpy $R3 1 ${|}
        ${If} $R2 != $R3
          FileClose $R8
          Goto deshacer
        ${EndIf}
        ClearErrors
        Rename "$INSTDIR\$R1" "${ANTERIOR}\$R1"
        ${If} ${Errors}
          FileClose $R8
          Goto deshacer
        ${EndIf}
      ${EndIf}
      ClearErrors
      Rename "${NUEVA}\$R1" "$INSTDIR\$R1"
      ${If} ${Errors}
        FileClose $R8
        Goto deshacer
      ${EndIf}
    ${EndIf}
  ${Loop}
  FileClose $R8
  ClearErrors
  Rename "${NUEVA}\SPECS.exe" "$INSTDIR\SPECS.exe"
  IfErrors deshacer
  Return
deshacer:
  ; primero salen los nuevos que ya entraron (los que no están más en _nueva) y después vuelven los anteriores
  FileOpen $R8 "$PLUGINSDIR\lista.txt" r
  ${Do}
    Call Siguiente
    ${IfThen} $R1 == "" ${|} ${ExitDo} ${|}
    ${IfNot} ${FileExists} "${NUEVA}\$R1"
      Rename "$INSTDIR\$R1" "${NUEVA}\$R1"
    ${EndIf}
  ${Loop}
  FileClose $R8
  Call RestaurarAnterior
  StrCpy $Codigo 2
  Call Fallar
FunctionEnd

; Borra lo extraído. _anterior solo se quita si quedó vacía: nunca se pierde un archivo sin restaurar.
Function LimpiarFalla
  SetOutPath "$TEMP"
  RMDir /r "${NUEVA}"
  RMDir "${ANTERIOR}"
  RMDir "$INSTDIR"
FunctionEnd

Function Fallar
  Call LimpiarFalla
  SetErrorLevel $Codigo
  ${If} $Codigo = 3
    MessageBox MB_ICONSTOP "$(ErrEnUso)" /SD IDOK
  ${Else}
    MessageBox MB_ICONSTOP "$(ErrCopia)" /SD IDOK
  ${EndIf}
  Abort
FunctionEnd

; Al actualizar desde el programa, se lo vuelve a abrir haya salido bien o mal
Function Reabrir
  ${If} $Actualizar == 1
  ${AndIf} ${FileExists} "$INSTDIR\SPECS.exe"
    SetOutPath "$INSTDIR"
    Exec '"$INSTDIR\SPECS.exe" --abrir-tras-actualizar $Codigo$Elevado'
  ${EndIf}
FunctionEnd

Function .onInstSuccess
  Call Reabrir
FunctionEnd

Function .onInstFailed
  ; también llega acá si el propio NSIS corta la extracción (por ejemplo, disco lleno)
  ${If} $Codigo = 0
    StrCpy $Codigo 2
    Call LimpiarFalla
  ${EndIf}
  Call Reabrir
FunctionEnd

Section "$(SecMainName)" SecMain
  SectionIn RO
  Call RecuperarCorte

  ; 1. Todo a _nueva
  SetOverwrite try
  ClearErrors
  SetOutPath "${NUEVA}"
  File /r "${SRCDIR}\*.*"
  File "LICENCIA.txt"
  File "LICENSE_en.txt"
  File "LICENCA_pt.txt"
  File "optimus.ico"
  ; Idioma elegido en la instalación: SPECS OPTIMUS lo adopta la próxima vez que se abre (después se cambia en
  ; Configuración). Al actualizar no se toca.
  ${If} $Actualizar != 1
    ${If} $LANGUAGE == ${LANG_SPANISH}
      StrCpy $2 "es"
    ${ElseIf} $LANGUAGE == ${LANG_PORTUGUESEBR}
      StrCpy $2 "pt"
    ${Else}
      StrCpy $2 "en"
    ${EndIf}
    FileOpen $3 "${NUEVA}\idioma.txt" w
    FileWrite $3 $2
    FileClose $3
  ${EndIf}
  WriteUninstaller "${NUEVA}\Desinstalar.exe"
  ${If} ${Errors}
    StrCpy $Codigo 2
    Call Fallar
  ${EndIf}
  SetOverwrite on
  SetOutPath "$TEMP"

  ; 2. Cerrar el programa. Al actualizar se cierra solo: se le dan 15 s antes de terminarlo.
  StrCpy $R0 1
  ${If} $Actualizar == 1
    StrCpy $R2 30
    Call EsperarLibre
  ${EndIf}
  ${If} $R0 = 1
    nsExec::Exec '"$SYSDIR\taskkill.exe" /IM SPECS.exe /F'
    Pop $0
    Sleep 500
  ${EndIf}
  StrCpy $R2 40
  Call EsperarLibre
  ${If} $R0 = 1
    StrCpy $Codigo 3
    Call Fallar
  ${EndIf}

  ; 3. Cambiar la versión
  Call Reemplazar
  RMDir /r "${ANTERIOR}"
  RMDir /r "${NUEVA}"
  Call Proteger
  SetOutPath "$INSTDIR"
  Delete "$INSTDIR\specs.ico"
  Delete "$INSTDIR\djsonic.ico"

  ; Al actualizar no se cambian accesos directos ni el inicio con Windows
  ${If} $Actualizar != 1
    Call MigrateOld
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
  ${EndIf}

  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayName"     "${APPNAME}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayVersion"  "${VERSION}"
  WriteRegStr   HKLM "${UNINSTKEY}" "Publisher"       "${PUBLISHER}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayIcon"     "$INSTDIR\SPECS.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr   HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegStr   HKLM "${UNINSTKEY}" "URLInfoAbout"    "${REPO}"
  WriteRegStr   HKLM "${UNINSTKEY}" "URLUpdateInfo"   "${REPO}/releases"
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 160000
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallerLanguage" "$LANGUAGE"
SectionEnd

Section "$(SecDesktopName)" SecDesktop
  ${If} $Actualizar != 1
    CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\SPECS.exe" "" "$INSTDIR\SPECS.exe" 0
  ${EndIf}
SectionEnd

Section /o "$(SecStartupName)" SecStartup
  ${If} $Actualizar != 1
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${RUNVALUE}" '"$INSTDIR\SPECS.exe" --inicio-windows'
  ${EndIf}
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
