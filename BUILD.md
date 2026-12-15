# Building SPECS

## Prerequisites

- Windows 10/11 x64
- [.NET SDK 8.0](https://dotnet.microsoft.com/download/dotnet/8.0) (any 8.0.x)
- Internet access **only for the first restore** (NuGet packages: `LibreHardwareMonitorLib`, `System.Management`, `System.Diagnostics.PerformanceCounter`)

Visual Studio 2022 17.8+ with the ".NET desktop development" workload also works, but is not required.

## Commands

```powershell
# Debug build + run
dotnet run --project src/SPECS/SPECS.csproj

# Release build
dotnet build SPECS.sln -c Release

# Portable single-file EXE  →  publish\SPECS.exe
.\publish.ps1
# equivalent to:
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 -o publish
```

In Visual Studio: right-click the **SPECS** project → *Publish…* → the **Portable** profile
(`src/SPECS/Properties/PublishProfiles/Portable.pubxml`) is pre-configured.

## What the publish produces

A single `SPECS.exe` (~64 MB):

- self-contained .NET 8 runtime (no install needed on the target machine)
- all managed and native dependencies embedded (`IncludeNativeLibrariesForSelfExtract`)
- compressed single file, embedded PDB
- app icon and Win10/11 manifest (`asInvoker` — no UAC prompt, per-monitor-V2 DPI aware)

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
