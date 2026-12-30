#!/usr/bin/env bash
# Publica el programa de prueba de escenas y lo corre en Wine.
#   bash tests/escenas/ver.sh <clave> <ancho> <alto> <salida.png> <t1> [t2 …] [--carga 0.9]
#   bash tests/escenas/ver.sh bench
# La carpeta de publicación sale de la ruta del proyecto (o de ESCENAS_PUB), así cada copia usa la suya.
set -e
root=$(cd "$(dirname "$0")/../.." && pwd)
pub=${ESCENAS_PUB:-/tmp/escenas-$(printf %s "$root" | md5sum | cut -c1-8)}
# Entorno: WINE_ENV es un script opcional que define DISPLAY, WINEPREFIX y W (el ejecutable de Wine de 64 bits).
export DOTNET_CLI_TELEMETRY_OPTOUT=1
"${DOTNET_ROOT:+$DOTNET_ROOT/}dotnet" publish "$root/tests/escenas/escenas.csproj" -c Release -r win-x64 --self-contained true -o "$pub" -nologo -v q -clp:ErrorsOnly

args=("$@")
out=""
if [ $# -ge 4 ]; then
  out=$(realpath -m "$4")
  rm -f "$out"
  args[3]="Z:${out//\//\\}"
fi
[ -z "$WINE_ENV" ] || . "$WINE_ENV"
timeout 300 ${W:-wine64} "$pub/escenas.exe" "${args[@]}"
[ -z "$out" ] || [ -f "$out" ] || { echo "No se generó $out" >&2; exit 1; }
