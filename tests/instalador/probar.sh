#!/usr/bin/env bash
# Pruebas del instalador en Wine: instalación, actualización, fallas con vuelta atrás y desinstalación.
#
#   bash tests/instalador/probar.sh --pub <publicación> --prefix <prefijo wine> [opciones]
#
#   --pub DIR      publicación del programa (con OFL-fuentes.txt), preferentemente con -p:Pruebas=true
#   --prefix DIR   prefijo de Wine DESCARTABLE: se borran la instalación y las preferencias que tenga
#   --base DIR     prefijo ya preparado que se copia a --prefix si este todavía no existe
#   --previo EXE   instalador de la versión anterior, para probar el paso desde ella
#
# Variables: WINE (ejecuta los instaladores; "wine"), WINE64 (reg y el programa; igual que WINE),
# WINESERVER ("wineserver"). Hace falta makensis y, para la prueba con el programa abierto, un DISPLAY.
# Las fallas se prueban con una publicación de mentira (chica), compilada con el mismo SPECS.nsi.
set -u
RAIZ="$(cd "$(dirname "$0")/../.." && pwd)"
PUB="" PREFIX="" BASE="" PREVIO=""
while [ $# -gt 0 ]; do
  case "$1" in
    --pub) PUB="$(cd "$2" && pwd)";; --prefix) PREFIX="$2";; --base) BASE="$2";; --previo) PREVIO="$(realpath "$2")";;
    *) echo "Argumento desconocido: $1"; exit 2;;
  esac; shift 2
done
[ -n "$PUB" ] && [ -n "$PREFIX" ] || { sed -n 2,14p "$0"; exit 2; }
WINE="${WINE:-wine}" WINE64="${WINE64:-$WINE}" WINESERVER="${WINESERVER:-wineserver}"
[ -d "$PREFIX" ] || { [ -n "$BASE" ] && cp -a "$BASE" "$PREFIX"; }
mkdir -p "$PREFIX"
# versión que arma SPECS.nsi y la siguiente, para probar la actualización
VER="$(sed -n 's/^ *!define VERSION "\(.*\)"/\1/p' "$RAIZ/installer/SPECS.nsi" | head -1)"; SIG="${VER%.*}.$((${VER##*.} + 1))"
export WINEPREFIX="$(realpath "$PREFIX")" WINEDEBUG=-all
TMP="$(mktemp -d)"; LOG="$TMP/wine.log"
trap '"$WINESERVER" -k >/dev/null 2>&1; rm -rf "$TMP"' EXIT

UKEY='HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\SPECS-OPTIMUS'
RUNKEY='HKCU\Software\Microsoft\Windows\CurrentVersion\Run'
DIR="$WINEPREFIX/drive_c/Program Files/SPECS OPTIMUS"
FALLAS=0 TOTAL=0

ok()      { TOTAL=$((TOTAL+1)); if eval "$2" >/dev/null 2>&1; then echo "  ok    $1"; else echo "  FALLA $1"; FALLAS=$((FALLAS+1)); fi; }
titulo()  { echo; echo "== $1"; }
# instalar EXE [args]: devuelve el código de salida del instalador
instalar(){ timeout 600 "$WINE" "$@" >>"$LOG" 2>&1; local r=$?; sleep 2; return $r; }
reg()     { "$WINE64" reg "$@" 2>>"$LOG" | tr -d '\r'; }
valor()   { reg query "$1" /v "$2" /reg:64 | sed -n "s/^ *$2 *REG_[A-Z_]* *//p"; }
# huella de todos los archivos de la carpeta (sin el registro de llamadas del programa de mentira)
huella()  { (cd "$1" && find . -type f ! -name llamadas.txt -print0 | sort -z | xargs -0 -r sha256sum; find . -type d | sort); }
sin_restos() { [ ! -e "$1/_nueva" ] && [ ! -e "$1/_anterior" ]; }
# todos los archivos publicados están instalados e idénticos
como_publicado() { (cd "$1" && find . -type f -print0 | xargs -0 sha256sum) | (cd "$2" && sha256sum -c --quiet -); }
accesos() { find -L "$WINEPREFIX/drive_c/users" "$WINEPREFIX/drive_c/ProgramData" -name "$1" 2>/dev/null; }
limpiar() {
  "$WINESERVER" -k >/dev/null 2>&1; sleep 1
  rm -rf "$DIR" "$WINEPREFIX/drive_c/Otra"
  accesos '*SPECS OPTIMUS*.lnk' | while read -r f; do rm -f "$f"; done
  reg delete "$UKEY" /f /reg:64 >/dev/null
  reg delete "$RUNKEY" /v SPECS-OPTIMUS /f >/dev/null
  reg delete 'HKCU\Software\SPECS OPTIMUS' /f >/dev/null
}

# ---------- compilación de los instaladores de prueba ----------
compilar() {  # compilar CARPETA_SALIDA PUBLICACIÓN [VERSIÓN]
  mkdir -p "$1"; cp "$RAIZ"/installer/* "$1/"
  (cd "$1" && makensis -V2 ${3:+-DVERSION=$3} -DSRCDIR="$2" SPECS.nsi) || { echo "No compiló el instalador"; exit 1; }
}
echo "Compilando instaladores de prueba..."
compilar "$TMP/real" "$PUB";         REAL="$(ls "$TMP"/real/SPECS-OPTIMUS-*.exe)"
compilar "$TMP/parche" "$PUB" $SIG; PARCHE="$TMP/parche/SPECS-OPTIMUS-$SIG-Instalador.exe"

# Publicación de mentira: SPECS.exe solo anota con qué argumentos lo llaman
F="$TMP/falsa"; mkdir -p "$F/es" "$F/amd64" "$TMP/aux"
cat > "$TMP/aux/specs.nsi" <<'NSI'
Unicode true
!include "FileFunc.nsh"
OutFile "${SALIDA}"
SilentInstall silent
RequestExecutionLevel user
CRCCheck off
Section
  ${GetParameters} $0
  FileOpen $1 "$EXEDIR\llamadas.txt" a
  FileSeek $1 0 END
  FileWrite $1 "$0$\r$\n"
  FileClose $1
SectionEnd
NSI
# Programa que toma un archivo (como un antivirus) y no lo suelta
cat > "$TMP/aux/tomar.nsi" <<'NSI'
Unicode true
OutFile "tomar.exe"
SilentInstall silent
RequestExecutionLevel user
Section
  FileOpen $1 "$EXEDIR\cual.txt" r
  FileRead $1 $0
  FileClose $1
  FileOpen $1 $0 r
  IfErrors fin
  FileOpen $2 "$EXEDIR\tomado.txt" w
  FileClose $2
  Sleep 600000
fin:
SectionEnd
NSI
makensis -V1 -DSALIDA="$F/SPECS.exe" "$TMP/aux/specs.nsi" && makensis -V1 "$TMP/aux/tomar.nsi" || exit 1
for f in SPECS.dll SPECS.runtimeconfig.json A.dll M.dll Z.dll es/recursos.dll amd64/nativa.dll OFL-fuentes.txt; do echo "nuevo $f" > "$F/$f"; done
compilar "$TMP/f1" "$F"; V1="$(ls "$TMP"/f1/SPECS-OPTIMUS-*.exe)"
compilar "$TMP/f2" "$F" $SIG; V2="$TMP/f2/SPECS-OPTIMUS-$SIG-Instalador.exe"

tomar() {  # tomar ARCHIVO_DE_LA_CARPETA
  rm -f "$TMP/aux/tomado.txt"; printf 'C:\\Program Files\\SPECS OPTIMUS\\%s' "$1" > "$TMP/aux/cual.txt"
  "$WINE" "$TMP/aux/tomar.exe" >>"$LOG" 2>&1 & TOMADOR=$!
  for _ in $(seq 60); do [ -e "$TMP/aux/tomado.txt" ] && return 0; sleep 0.5; done
  echo "  FALLA no se pudo tomar $1"; FALLAS=$((FALLAS+1))
}
soltar() { "$WINE64" taskkill /IM tomar.exe /F >>"$LOG" 2>&1; wait $TOMADOR 2>/dev/null; }
# instala la versión de mentira y marca los archivos, para que se note si alguno fue reemplazado
vieja() { limpiar; instalar "$V1" /S; for f in SPECS.dll A.dll M.dll Z.dll es/recursos.dll amd64/nativa.dll; do echo viejo >> "$DIR/$f"; done; echo mio > "$DIR/mis-notas.txt"; }
llamada() { sleep 2; tail -n 1 "$DIR/llamadas.txt" 2>/dev/null | tr -d '\r'; }

# ---------- instalación real ----------
titulo "Instalación nueva"
limpiar; instalar "$REAL" /S; R=$?
ok "código 0 (dio $R)" '[ $R = 0 ]'
ok "archivos idénticos a los publicados (sha256)" 'como_publicado "$PUB" "$DIR"'
ok "sin _nueva ni _anterior" 'sin_restos "$DIR"'
ok "idioma, licencias y desinstalador" '[ -f "$DIR/idioma.txt" ] && [ -f "$DIR/LICENCIA.txt" ] && [ -f "$DIR/Desinstalar.exe" ]'
ok "versión registrada $VER" '[ "$(valor "$UKEY" DisplayVersion)" = $VER ]'
ok "enlaces al repositorio" '[ "$(valor "$UKEY" URLInfoAbout)" = https://github.com/DjSonic01/SPECS-OPTIMUS ] && [ "$(valor "$UKEY" URLUpdateInfo)" = https://github.com/DjSonic01/SPECS-OPTIMUS/releases ]'
ok "accesos directos" '[ -n "$(accesos "SPECS OPTIMUS.lnk")" ]'

if [ -n "$PREVIO" ]; then
  titulo "Desde la versión anterior (/S)"
  limpiar; instalar "$PREVIO" /S; ANTES="$(valor "$UKEY" DisplayVersion)"
  echo mio > "$DIR/mis-notas.txt"
  APPD="$(find "$WINEPREFIX/drive_c/users" -maxdepth 3 -type d -path '*AppData/Roaming' | grep -v Public | head -1)"
  mkdir -p "$APPD/SPECS"; echo '{"Theme":"Claro"}' > "$APPD/SPECS/settings.json"
  instalar "$REAL" /S; R=$?
  ok "código 0 (antes $ANTES)" '[ $R = 0 ] && [ "$(valor "$UKEY" DisplayVersion)" = $VER ]'
  ok "archivos idénticos a los publicados" 'como_publicado "$PUB" "$DIR"'
  ok "archivo ajeno intacto" '[ "$(cat "$DIR/mis-notas.txt")" = mio ]'
  ok "preferencias intactas" '[ "$(cat "$APPD/SPECS/settings.json")" = "{\"Theme\":\"Claro\"}" ]'
  ok "sin restos" 'sin_restos "$DIR"'
  rm -rf "$APPD/SPECS"
fi

titulo "Actualización $VER a $SIG (/S /ACTUALIZAR)"
limpiar; instalar "$REAL" /S
instalar "$PARCHE" /S /ACTUALIZAR; R=$?
ok "código 0 y versión $SIG (dio $R)" '[ $R = 0 ] && [ "$(valor "$UKEY" DisplayVersion)" = $SIG ]'
ok "archivos idénticos a los publicados" 'como_publicado "$PUB" "$DIR"'
ok "sin restos" 'sin_restos "$DIR"'
"$WINESERVER" -k >/dev/null 2>&1; sleep 1

if [ -n "${DISPLAY:-}" ]; then
  titulo "Actualización con el programa abierto"
  limpiar; instalar "$REAL" /S
  "$WINE64" "$DIR/SPECS.exe" >>"$LOG" 2>&1 &
  sleep 40
  ok "el programa quedó abierto" '"$WINE64" tasklist 2>/dev/null | grep -qi SPECS.exe'
  instalar "$PARCHE" /S /ACTUALIZAR; R=$?
  ok "lo cierra y actualiza (código $R)" '[ $R = 0 ] && [ "$(valor "$UKEY" DisplayVersion)" = $SIG ] && como_publicado "$PUB" "$DIR"'
  "$WINESERVER" -k >/dev/null 2>&1; sleep 1
fi

titulo "SPECS.dll en uso, instalación real"
limpiar; instalar "$REAL" /S; echo viejo >> "$DIR/SPECS.dll"; H="$(huella "$DIR")"
tomar SPECS.dll; instalar "$PARCHE" /S; R=$?; soltar
ok "código 3 (dio $R)" '[ $R = 3 ]'
ok "versión anterior intacta" '[ "$(huella "$DIR")" = "$H" ] && [ "$(valor "$UKEY" DisplayVersion)" = $VER ]'

# ---------- actualización: qué no cambia y cómo se llama al programa ----------
titulo "/ACTUALIZAR: nada del usuario cambia y se vuelve a abrir el programa"
limpiar; instalar "$V1" /S
printf pt > "$DIR/idioma.txt"; echo mio > "$DIR/mis-notas.txt"
accesos '*SPECS OPTIMUS*.lnk' | grep -iE 'desktop|uninstall|desinstalar' | while read -r f; do rm -f "$f"; done
reg delete "$RUNKEY" /v SPECS-OPTIMUS /f >/dev/null
LNK="$(accesos '*SPECS OPTIMUS*.lnk' | sort)"; IDI="$(valor "$UKEY" InstallerLanguage)"
rm -f "$DIR/llamadas.txt"; instalar "$V2" /S /ACTUALIZAR; R=$?; L="$(llamada)"
ok "código 0 (dio $R)" '[ $R = 0 ]'
ok "llama --abrir-tras-actualizar 0 (dio: $L)" '[ "$L" = "--abrir-tras-actualizar 0" ]'
ok "idioma.txt sin cambios" '[ "$(cat "$DIR/idioma.txt")" = pt ] && [ "$(valor "$UKEY" InstallerLanguage)" = "$IDI" ]'
ok "no recrea accesos directos borrados" '[ "$(accesos "*SPECS OPTIMUS*.lnk" | sort)" = "$LNK" ]'
ok "no agrega inicio con Windows" '[ -z "$(valor "$RUNKEY" SPECS-OPTIMUS)" ]'
ok "archivo ajeno intacto" '[ "$(cat "$DIR/mis-notas.txt")" = mio ]'
rm -f "$DIR/llamadas.txt"; instalar "$V2" /S /ACTUALIZAR /ELEVADO; L="$(llamada)"
ok "con /ELEVADO agrega --elevado (dio: $L)" '[ "$L" = "--abrir-tras-actualizar 0 --elevado" ]'

titulo "Archivo en uso"
for EN in SPECS.dll SPECS.exe; do
  vieja; H="$(huella "$DIR")"; rm -f "$DIR/llamadas.txt"
  tomar "$EN"; instalar "$V2" /S /ACTUALIZAR; R=$?; L="$(llamada)"; soltar
  ok "$EN tomado: código 3 (dio $R)" '[ $R = 3 ]'
  ok "$EN tomado: versión anterior intacta, sin restos" '[ "$(huella "$DIR")" = "$H" ] && sin_restos "$DIR"'
  ok "$EN tomado: avisa al programa (dio: $L)" '[ "$L" = "--abrir-tras-actualizar 3" ]'
done

titulo "Falla a mitad del cambio: vuelve atrás"
vieja; H="$(huella "$DIR")"; rm -f "$DIR/llamadas.txt"
tomar M.dll; instalar "$V2" /S /ACTUALIZAR; R=$?; L="$(llamada)"; soltar
ok "archivo que no se deja mover: código 2 (dio $R)" '[ $R = 2 ]'
ok "todo como estaba, sin restos" '[ "$(huella "$DIR")" = "$H" ] && sin_restos "$DIR"'
ok "avisa al programa (dio: $L)" '[ "$L" = "--abrir-tras-actualizar 2" ]'
ok "versión registrada sin cambios" '[ "$(valor "$UKEY" DisplayVersion)" = $VER ]'
vieja; rm "$DIR/M.dll"; mkdir "$DIR/M.dll"; echo ajeno > "$DIR/M.dll/foto.txt"; H="$(huella "$DIR")"
instalar "$V2" /S; R=$?
ok "carpeta donde va un archivo: código 2 (dio $R)" '[ $R = 2 ]'
ok "todo como estaba, sin restos" '[ "$(huella "$DIR")" = "$H" ] && sin_restos "$DIR"'
vieja; echo ocupado > "$DIR/_nueva"; H="$(huella "$DIR")"; instalar "$V2" /S; R=$?
ok "no se puede extraer: código 2 (dio $R) y nada cambia" '[ $R = 2 ] && [ "$(huella "$DIR")" = "$H" ]'

titulo "Restos de un corte"
corte() {  # deja la carpeta como si el equipo se hubiera apagado durante el cambio
  vieja; H="$(huella "$DIR")"
  mkdir -p "$DIR/_anterior" "$DIR/_nueva"
  mv "$DIR/SPECS.exe" "$DIR/A.dll" "$DIR/es" "$DIR/_anterior/"
  echo a-medias > "$DIR/A.dll"; echo resto > "$DIR/_nueva/M.dll"
}
corte; tomar SPECS.dll; instalar "$V2" /S; R=$?; soltar
ok "restaura la versión anterior antes de seguir (código $R)" '[ $R = 3 ] && [ "$(huella "$DIR")" = "$H" ]'
corte; instalar "$V2" /S; R=$?
ok "después instala bien, sin restos (dio $R)" '[ $R = 0 ] && como_publicado "$F" "$DIR" && sin_restos "$DIR"'
vieja; mkdir -p "$DIR/_anterior" "$DIR/_nueva"; echo x > "$DIR/_anterior/A.dll"; echo y > "$DIR/_nueva/Z.dll"
instalar "$V2" /S; R=$?
ok "restos con el programa presente: se borran (dio $R)" '[ $R = 0 ] && como_publicado "$F" "$DIR" && sin_restos "$DIR"'

titulo "Instalada en otra carpeta"
limpiar; instalar "$V1" /S '/D=C:\Otra\SPECS'; OTRA="$WINEPREFIX/drive_c/Otra/SPECS"
instalar "$V2" /S /ACTUALIZAR; R=$?
ok "actualiza donde estaba (dio $R)" '[ $R = 0 ] && [ "$(valor "$UKEY" DisplayVersion)" = $SIG ] && [ -f "$OTRA/SPECS.exe" ] && [ ! -e "$DIR" ]'

titulo "Desinstalar"
limpiar; instalar "$REAL" /S
instalar "$DIR/Desinstalar.exe" /S; R=$?
# el desinstalador sigue desde una copia en la carpeta temporal: se espera a que termine
for _ in $(seq 60); do [ -z "$(valor "$UKEY" DisplayVersion)" ] && break; sleep 2; done; sleep 3
ok "código 0 (dio $R)" '[ $R = 0 ]'
ok "no quedan archivos del programa" '[ -z "$(find "$DIR" -type f ! -name Desinstalar.exe 2>/dev/null)" ]'
ok "sin clave de desinstalación ni accesos directos" '[ -z "$(valor "$UKEY" DisplayVersion)" ] && [ -z "$(accesos "SPECS OPTIMUS.lnk")" ]'
limpiar

echo; echo "$((TOTAL-FALLAS)) de $TOTAL bien, $FALLAS fallas"
[ $FALLAS = 0 ]
