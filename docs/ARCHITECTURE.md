# SPECS Architecture

## Layout

```
SPECS.sln
└── src/SPECS/                 WPF app, .NET 10, MVVM
    ├── App.xaml(.cs)          startup, theme, VM→View DataTemplates, global exception guard
    ├── app.manifest           asInvoker, PerMonitorV2 DPI, Win10/11
    ├── Core/                  ObservableObject, RelayCommand, Log, converters, localization, AppInfo (version),
    │                          SafeMode, and the pure power logic (PowerRules, SafeBoot, PowerSupport)
    ├── Models/                InfoItem/InfoGroup (generic fact cards), StorageDevice + SmartAttribute,
    │                          benchmark results, score models
    ├── Services/              all data collection & processing (no UI dependencies)
    ├── ViewModels/            MainViewModel (nav/search/export) + one VM per page
    ├── Views/                 MainWindow + one UserControl per page
    ├── Controls/              custom-drawn charts and gauges, SkinBackdrop and Scenes/ (animated skins)
    ├── Themes/Dark.xaml       palette + control templates (buttons, combo, meter, nav, scrollbar)
    └── Assets/                optimus.ico, logo.png, Fonts/, Lang/strings.tsv
installer/                     NSIS script and licenses
tests/                         one console project per area, plus escenas, extremo, instalador and the Python checks
```

## Design decisions

**Generic fact model.** Almost every page renders `InfoGroup` cards containing `InfoItem`
(name/value/severity) rows. Collectors return these directly, which gives three things for free:
one shared `SectionView`, trivial global search (iterate all items), and uniform report export.

**Everything is fail-safe.** `Wmi.Query` never throws; every collector catches per-device errors and
returns partial data; missing sensors render as "n/a" or are omitted. The app must never crash
because a machine lacks a battery, TPM, or SMART access.

**Async-first loading.** `App.OnStartup` shows the window immediately, then `MainViewModel.LoadAsync`
fans out all collectors on the thread pool (`Task.Run`) and awaits them; slow items (LibreHardwareMonitor
open, score) run after the first paint. Startup < 2 s is the window, not the scan.

## Storage / SMART pipeline

1. `StorageService` enumerates `Win32_DiskDrive`, joins `MSFT_PhysicalDisk` (media/bus type),
   maps partitions → volumes via ASSOCIATORS, reads partition style from `MSFT_Disk`,
   TRIM via `fsutil behavior query`.
2. `SmartService` enriches from two WMI sources:
   - `MSFT_StorageReliabilityCounter` — temperature, power-on hours, wear (Win10+, often user-readable)
   - `MSStorageDriver_FailurePredictData/Status` (`root\wmi`) — raw ATA SMART 12-byte attribute entries,
     parsed into the SMART table (usually needs admin)
3. `SensorService` (LibreHardwareMonitor) fills gaps: NVMe temperature, percentage used, spare,
   data read/written.
4. `HealthAnalyzer` converts the merged data into Health % (reallocated/pending/uncorrectable/media
   errors, wear, SMART verdict, HDD age), Remaining Life %, Performance % (temp, TRIM, pending),
   a severity rating, and human-readable notes. `EstimateLifespan` projects SSD life from wear rate.

## Benchmarks

- **Disk** (`DiskBenchmarkService`): 256 MB test file. Sequential write (write-through) → sequential read
  (FILE_FLAG_NO_BUFFERING so the OS cache can't fake results) → random 4K read → random 4K write,
  ~2 s per phase. Reports MB/s, IOPS, µs latency. Total ≈ 0.5 GB written per run — negligible TBW.
- **CPU** (`CpuBenchmarkService`): SHA-256 hash loops; 3 s single-core, 4 s all-cores. Score normalized
  to ≈1000 per mid-range 2020 core. Throttling = second half of the single-core run >8 % slower than the first.
- **RAM** (`RamBenchmarkService`): 256 MB block copy / strided read / fill for bandwidth; latency from a
  4M-hop dependent pointer chase over a 32 MB shuffled chain (defeats prefetching).

## Scoring

`ScoreService` computes CPU / RAM / Storage / GPU / Windows-config sub-scores (0–100, benchmark results
sharpen them when available) and emits recommendations: XMP disabled, HDD system drive, volume > 90 % full,
degraded SMART health, power-saver plan, outdated build, old BIOS, CPU throttling, < 16 GB RAM.

## Reports

`ReportService` serializes one `ReportData` snapshot to TXT, CSV, JSON (System.Text.Json), styled dark
HTML with CSS bar charts, and PDF via `PdfWriter` — a ~150-line dependency-free PDF 1.4 generator
(Helvetica text, severity dots, auto page breaks) so no PDF library ships in the exe.

## Live monitoring

`LiveMonitorService` samples once per second on a background task: performance counters (CPU, disk,
available RAM), `NetworkInterface` byte deltas, GPU load from LHM or the `GPU Engine` counter category,
temperatures from LHM. `LiveMonitorViewModel` keeps 60-sample ring buffers rendered by the `Sparkline`
control (custom `OnRender`, no chart library). The timer only runs while the page is visible.

## Scheduled shutdown (3.1)

In short:

- Pure rules live in `Core/` (no WPF, no Windows API) so `tests/energia` runs them anywhere.
- `PowerActionService.Execute` is the only door to shutdown/restart/sleep. Our own countdown replaces
  `shutdown /t`, because a timeout above 0 implies `/f` and loses unsaved work.
- Timed plans use Windows Task Scheduler (`SPECS.exe --energia <id>`), handled before the single-instance mutex.
  Conditions are sampled by the main instance, where "no data" is never read as zero.
- Plans and history: `%APPDATA%\SPECS\energia.json`.
- Safe mode restart uses a temporary boot entry plus `/bootsequence`, so it applies to one boot only and the
  normal entry is never modified.

## Safe mode

`SafeMode.Active` (`SM_CLEANBOOT`) is checked at startup: software rendering, still skins and no background
services (widgets, FPS, alerts, drivers, schedules).

## Skin scenes

Each scene implements `ISkinScene` (a cached still layer plus a moving layer at 20 fps) and is registered in
`Controls/Scenes/SceneCatalog.cs`. `HistorietaScene` is the base of the three comics and `EquipoScene` of the two PC
interiors. `Core/StageRules.cs` decides how characters enter and leave, so nobody pops up in the middle of a scene.

## Profiles, history and comparisons (3.4)

- `ProfileRules` works out what a profile changes and what to put back; `ProfileService` applies it and keeps the
  original values until they are restored. A profile's skin wins over the change by time of day (`SkinScheduleService`).
- `HistoryService` keeps one line per minute for 30 days and one per hour for a year, only on the PC. `MonthlyRules` and
  `CompareRules` build the monthly summary and the before and after comparison from it.

## Security notes

- `Links.Open` is the only way to open pages and folders: with administrator rights it goes through Explorer, so the
  browser doesn't inherit them.
- `SafeDelete` opens each file without following links, checks where it really is and deletes that same file.
- Outside Program Files the installer restricts write access to the program folder to administrators.
- Errors are never dropped in silence: `tests/silencio.py` fails on an empty `catch` without a reason.

## Installer

Every install is staged: files are extracted to `_nueva`, and only when all of them are on disk are the installed
top-level entries moved to `_anterior` and replaced. Any failure rolls the swap back. `SPECS.exe` leaves first and
arrives last, so a missing `SPECS.exe` tells the next run to restore `_anterior`. Exit codes: 2 files could not be
copied, 3 files in use. `/S /ACTUALIZAR` (used by the program to update itself) keeps language, shortcuts and startup
settings, and reopens the program with `--abrir-tras-actualizar <code>`.
