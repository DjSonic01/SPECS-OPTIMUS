**English** · [Español](COMPILAR.md)

# Building SPECS OPTIMUS 3.4

> The delivered product is the **installer** (self-contained folder publish packaged with NSIS): see
> "Building" and "Testing" in `README.md`. Output: `installer/SPECS-OPTIMUS-3.4-Instalador.exe`.
> The version is set in `src/SPECS/SPECS.csproj` and `installer/SPECS.nsi` (`makensis -DVERSION=x.y.z` overrides the latter).
> Tests: `tests/actualizacion`, `tests/borrado`, `tests/datos`, `tests/diagnostico`, `tests/energia`, `tests/historial`, `tests/perfiles`, `tests/privacidad`,
> `tests/skins`, `tests/traducciones`, `tests/ventana`, `tests/contraste.py`, `tests/silencio.py`, `tests/escenas`, `tests/extremo`, `tests/instalador`.
> `-p:Pruebas=true` enables test-only behavior such as the environment variables `SPECS_ENERGIA_PRUEBA` and `SPECS_MODO_SEGURO`;
> never ship that build.

## Prerequisites

- Windows 10/11 x64
- [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0) (any 10.0.x)
- [NSIS 3](https://nsis.sourceforge.io/) to build the installer
- Internet access **only for the first restore** (NuGet packages: `LibreHardwareMonitorLib`, `Microsoft.Diagnostics.Tracing.TraceEvent`, `System.Management`)

Visual Studio 2026 with the ".NET desktop development" workload also works, but is not required.

## Commands

```powershell
# Debug build + run
dotnet run --project src/SPECS/SPECS.csproj

# Release build
dotnet build SPECS.sln -c Release

# Folder publish used by the installer
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi
```

## What the publish produces

A self-contained folder with `SPECS.exe`, the .NET 10 runtime and its dependencies (`PublishSingleFile` is off).
The manifest is `asInvoker`, per-monitor-V2 DPI aware.

## Verification checklist

1. `publish\SPECS.exe` starts in under 2 s to a visible window (scan continues in background).
2. Dashboard populates with real hardware data within ~5–15 s (WMI speed varies).
3. Storage page lists every disk; without admin a yellow note explains the reduced SMART detail.
4. Export Report produces HTML/PDF/JSON/CSV/TXT.
5. Idle memory stays below ~200 MB with the sensor engine loaded.

## Notes

- **Don't enable trimming** (`PublishTrimmed`) — WPF does not support it.
- LibreHardwareMonitor loads its kernel driver only when running elevated; without admin the app simply shows fewer sensors (by design).
- The disk benchmark writes ~0.5 GB per run to a temp file it deletes afterwards — safe for SSDs.
