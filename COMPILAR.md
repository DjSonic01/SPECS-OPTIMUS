[English](BUILD.md) · **Español**

# Cómo compilar SPECS OPTIMUS 3.4

> Lo que se entrega es el **instalador** (publicación autónoma en carpeta, empaquetada con NSIS): ver
> «Compilar» y «Probar» en `LEEME.md`. Resultado: `installer/SPECS-OPTIMUS-3.4-Instalador.exe`.
> La versión se define en `src/SPECS/SPECS.csproj` y en `installer/SPECS.nsi` (`makensis -DVERSION=x.y.z` reemplaza la del instalador).
> Pruebas: `tests/actualizacion`, `tests/borrado`, `tests/datos`, `tests/diagnostico`, `tests/energia`, `tests/historial`, `tests/perfiles`, `tests/privacidad`,
> `tests/skins`, `tests/traducciones`, `tests/ventana`, `tests/contraste.py`, `tests/silencio.py`, `tests/escenas`, `tests/extremo`, `tests/instalador`.
> `-p:Pruebas=true` habilita comportamientos solo para pruebas, como las variables `SPECS_ENERGIA_PRUEBA` y `SPECS_MODO_SEGURO`;
> esa compilación nunca se entrega.

## Requisitos

- Windows 10/11 x64
- [SDK de .NET 10.0](https://dotnet.microsoft.com/download/dotnet/10.0) (cualquier 10.0.x)
- [NSIS 3](https://nsis.sourceforge.io/) para generar el instalador
- Internet **solo para la primera restauración** (paquetes NuGet: `LibreHardwareMonitorLib`, `Microsoft.Diagnostics.Tracing.TraceEvent`, `System.Management`)

También sirve Visual Studio 2026 con la carga «Desarrollo de escritorio de .NET», pero no hace falta.

## Comandos

```powershell
# Compilar en modo Debug y ejecutar
dotnet run --project src/SPECS/SPECS.csproj

# Compilar en modo Release
dotnet build SPECS.sln -c Release

# Publicación en carpeta que usa el instalador
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi
```

## Qué genera la publicación

Una carpeta autónoma con `SPECS.exe`, el entorno de .NET 10 y sus dependencias (`PublishSingleFile` está desactivado).
El manifiesto es `asInvoker`, con soporte de DPI por monitor (V2).

## Lista de comprobación

1. `publish\SPECS.exe` muestra la ventana en menos de 2 s (el análisis sigue en segundo plano).
2. El Panel se completa con datos reales del equipo en unos 5 a 15 s (depende de la velocidad de WMI).
3. La página de almacenamiento lista todos los discos; sin permisos de administrador, una nota amarilla explica que hay menos detalle SMART.
4. Exportar informe genera HTML, PDF, JSON, CSV y TXT.
5. En reposo, la memoria queda por debajo de unos 200 MB con el motor de sensores cargado.

## Notas

- **No actives el recorte** (`PublishTrimmed`): WPF no lo admite.
- LibreHardwareMonitor carga su controlador solo con permisos de administrador; sin ellos el programa muestra menos sensores (es a propósito).
- La prueba de disco escribe unos 0,5 GB por corrida en un archivo temporal que después borra: es segura para SSD.
