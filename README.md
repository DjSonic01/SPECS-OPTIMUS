**English** · [Español](LEEME.md)

# SPECS OPTIMUS 3.3 — System Diagnostics and Optimization

<img src="docs/img/logo.png" alt="SPECS OPTIMUS logo" width="180" align="right">

An open-source Windows program that shows what your PC has and how it is running, and helps you keep it in shape: live gauges, temperatures, drive health, cleanup, scheduled shutdown and 37 skins. Available in English, Spanish and Portuguese.

SPECS OPTIMUS is a free, non-profit project, made as a hobby and shared as open source.

It is an edition of [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), by unupunct.

**[Download](https://github.com/DjSonic01/SPECS-OPTIMUS/releases/latest)** · [Screenshots](#screenshots) · [Features](#features) · [What changed](CHANGELOG.md)

<br clear="right">

## Screenshots

<p align="center">
  <a href="docs/img/en/dashboard.png"><img src="docs/img/en/dashboard.png" alt="Dashboard with usage, temperature and score gauges, and the detail of each core"></a><br>
  <b>Dashboard</b><br>Theme: Midnight
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/en/live-monitor.png"><img src="docs/img/en/live-monitor.png" alt="Live monitor, with the skin Perito Moreno Glacier"></a><br>
      <b>Live monitor</b><br>Skin: Perito Moreno Glacier
    </td>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/en/score.png"><img src="docs/img/en/score.png" alt="System score, with the skin Buenos Aires by Night"></a><br>
      <b>System score</b><br>Skin: Buenos Aires by Night
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/en/shutdown.png"><img src="docs/img/en/shutdown.png" alt="Scheduled shutdown, with the skin 16-Bit Speed"></a><br>
      <b>Scheduled shutdown</b><br>Skin: 16-Bit Speed
    </td>
    <td width="50%" align="center" valign="top">
      <a href="docs/img/en/appearance.png"><img src="docs/img/en/appearance.png" alt="Appearance, with the skin Abyssal City"></a><br>
      <b>Appearance</b><br>Skin: Abyssal City
    </td>
  </tr>
</table>

Screenshots of version 3.2 with a sample computer. Click an image to see it full size.

## Features

- Fully translated interface (screens, recommendations, SMART attributes, HTML/PDF/TXT/CSV reports).
- A dashboard with live circular gauges (CPU, RAM, GPU, temperature and score), disk space donuts and cards that lead to each section.
- Live monitor with a combined chart, minimum/average/maximum, network and temperatures; adjustable interval and pause.
- System score with a gauge and a radar chart.
- 7 themes (Midnight, Graphite, Light, Ocean, Retro Neon, Forest, High contrast) and 8 accent colors, with saved preferences.
- Grouped, collapsible menu, search with Ctrl+F, double click to copy values, "Run as administrator" button.
- **Installable** (not portable): NSIS installer with Start menu, desktop and uninstaller, which never leaves a version half installed.
- **System → Windows → Autostart**: an Autoruns-style list (Run registry keys, Startup folders and scheduled tasks) with program, description, publisher, install path and last opened; each entry is turned on or off with a checkbox, like in Task Manager (nothing is deleted).
- **System → Windows → Uninstall programs**: opens the original uninstaller and then looks for leftovers (folders, shortcuts, registry, autostart and tasks) with a confidence level. Files go to the Recycle Bin, and the registry and tasks are backed up in `%APPDATA%\SPECS\respaldos` before being removed.
- Animated skins: **Classic Desktop XP** and three **Frutiger Aero** ones (aquatic, nature and aurora).
- Animated skins: three **DJ Neon** variants (laser, vinyl and pulse) and two original underwater ones, **Abyssal City** and **Bioluminescent Trench**.
- **Usage by program**: which program uses the processor, memory, disk, graphics card and network (network only as administrator), with the processes of a program grouped together and a notice in plain words when something is at its limit. It doesn't close programs: it has a button that opens Task Manager for that. "Disk" counts everything the program reads and writes.
- **History**: usage and temperatures for today, 7 days, 30 days or a year, with the three programs that used the PC most at each moment, drive health and battery capacity. It keeps one record per minute while SPECS OPTIMUS is open, only on your PC (`%LOCALAPPDATA%\SPECS\historial`), and can be turned off or deleted in Settings.
- **System → Windows → Problems**: what Windows logged in the last 30 or 90 days about blue screens, unexpected shutdowns, drives, drivers and crashing programs, explained in plain words and with things to try. Read-only. The causes are a guide, not a diagnosis.
- **System → Network → Diagnosis**: tests the connection for 1, 10 or 60 minutes against your router, 1.1.1.1 (Cloudflare) and your DNS server; marks outages with their time, tells where the fault seems to be and saves a report for your provider.
- **Report for sharing**: when exporting, "Hide my personal data" (on by default) removes names, serial numbers, addresses, the Wi-Fi network and user folders, and checks the file before saving it.
- **Preferences backup** (Settings): exports and imports appearance, widgets, FPS, alerts and shortcuts in a `.specsoptimus` file, with a way back. It carries no computer data and nothing that makes the program act.
- **Notification bell**, top right: the last 50 notices. Without the tray icon, notices are shown in their own window.
- **Report a problem** (About): builds the text, shows it in full and opens GitHub so that you send it yourself.
- **Speed test** (System → Network, "Speed test" tab) over Cloudflare's network: download, upload, latency and jitter, loaded latency (what feels like lag while downloading), rating for gaming, video calls, streaming and broadcasting, comparison with your plan's speed, Wi-Fi and metered connection warnings, short test and history. It only connects when you start it; if Cloudflare rejects the test, it offers to open speed.cloudflare.com in the browser.
- **Languages: Spanish, English and Portuguese (Brazil).** The installer asks for the language and preselects the one the program already uses (on a new install, the Windows one, or English if Windows is in another language); you can change it later in **Settings → Program language**: SPECS OPTIMUS offers to restart and reopens with menus, windows, widget and tray in the new language. The texts are in `src/SPECS/Assets/Lang/strings.tsv` (columns: Spanish, English, Portuguese): editing that file is enough to fix or add a translation. Missing ones are logged to `%LOCALAPPDATA%\SPECS\logs\traducciones-faltantes-xx.txt`.
- **Widget:** the time is shown as a clock (with date, or as an analog clock, never as bars) and the text size can be set globally and per item.
- **Drivers → "Update automatically"** (one button per driver): looks for a new version of that driver on Windows Update (official Microsoft API) and, if there is one, downloads and installs it after creating a restore point. If it isn't on Windows Update, there is still "Download site".
- **Processor cores** (Dashboard, Live monitor and widget), SpeedFan style: usage of each core and thread, and per-core temperature on Intel (per CCD on AMD Ryzen). Temperature needs the PawnIO driver and running the program as administrator; the Dashboard shows a notice with an icon to download the driver if it is missing. In the widget, turn on "CPU cores".
- **CPU temperature without PawnIO**: if the driver can't be installed (it happens on some laptops), SPECS OPTIMUS reads each core's temperature from **Core Temp** (free, by ALCPU) while it is open, through its documented shared memory. The "Won't install? See alternative" button on the Dashboard (and "Temperature options" in Live monitor and About) opens a window with the computer's status, the PawnIO download, the `winget install namazso.PawnIO -e` command to install it from the terminal and the portable Core Temp download.
- **Graphics card: temperature by zone** (Live monitor, Dashboard and widget), with GPU-Z as a reference: a map of the card paints each zone by its temperature (chip, hot spot, memory, voltage regulators and more, depending on brand and model: NVIDIA, AMD Radeon or Intel Arc), with the maximum reached, usage of each GPU engine (3D, video, copy…), fan, clocks, power and VRAM. It tells you what each model doesn't report (for example, the locked hot spot on RTX 50). Integrated graphics only show the general temperature, and are hidden by default when there is a dedicated card (their temperature repeats the processor's); you can show them again from Settings or Live monitor. In the widget, turn on "GPU zones".

## Download

Installers are in the [repository releases](https://github.com/DjSonic01/SPECS-OPTIMUS/releases).

- **Recommended version: 3.3.**
- **3.2**, **3.1**, **3.0** and **2.9** remain available as previous versions. 3.2 updates from within the program; **the earlier ones have no automatic updates** and the new one has to be installed by hand.
- 3.1 and 3.0 had an optional notice of new versions that required typing the repository by hand; they don't download or install anything.

## Updates

In **Settings → Updates**, the **"Search for updates"** button checks right away whether there is a new version. You can also choose between "Don't check", "Only notify" (default), "Download and ask" or "Update automatically". The automatic check is one request a day to GitHub, with no data about your computer. When updating, the installer keeps the language, shortcuts and preferences; if something fails, the version you had stays.

- Versions and downloads: [SPECS OPTIMUS repository](https://github.com/DjSonic01/SPECS-OPTIMUS) · [releases](https://github.com/DjSonic01/SPECS-OPTIMUS/releases)
- What changed in each version: [CHANGELOG.md](CHANGELOG.md)

## Scheduled shutdown

- **Actions:** shut down (with fast startup, if enabled), full shutdown, restart, sleep, hibernate, sign out, lock, turn off the screen, restart into safe mode (with or without networking), into the recovery menu or into BIOS/UEFI. Sleep and hibernate only appear if the computer supports them.
- **When:** after a while, at a given time, on fixed days or when something happens: no keyboard or mouse use, processor or network idle, a program closes, low battery or high temperature. Conditions can be combined (all or any) and must hold for the chosen time.
- **Warning:** before acting, a countdown lets you **cancel**, **postpone** 5, 15 or 30 minutes or do it now.
- **Unsaved work:** a program with unsaved changes can hold the shutdown. "Force programs to close" (off by default) avoids that, but **unsaved work is lost**.
- Actions scheduled for a given time work with SPECS closed (Windows Task Scheduler); if the time has passed, they don't run later. **Conditions need SPECS running**, at least in the tray.
- There are also shortcuts in the tray, a "Shutdown" item in the widget, **Keep awake** and history.

## Safe mode

"Restart in safe mode" applies **to a single boot**: a temporary boot entry is created (after a backup) and the normal one isn't touched. It asks for administrator permission.

**Before confirming:**
- Have your account **password** ready: in safe mode the PIN usually doesn't work.
- If the drive uses **BitLocker**, have the **recovery key** at hand.

**If something goes wrong:**
- Can't sign in? **Restart**: the next boot is the normal one.
- Does Windows keep going back to safe mode (a permanent flag, for example set with msconfig)? Use "Return to normal mode" in SPECS; or Windows + R → `msconfig` → Boot → uncheck "Safe boot"; or, in an administrator console, `bcdedit /deletevalue {current} safeboot`.
- Is the "SPECS OPTIMUS - Modo seguro" boot entry still there? Open SPECS as administrator in normal mode: it removes it.

Inside safe mode these work: computer information, storage and SMART (whatever responds), autostart, uninstalling programs (not MSI ones), cleanup, large files, report, shut down, restart and return to normal mode. Widgets, FPS counter, sensor driver, alerts, scheduled tasks and animations don't start; speed test and drivers only with networking.

## Scene skins

**Buenos Aires by Night**, **Perito Moreno Glacier**, **Champions' Night**, **16-Bit Speed**, **8-Bit Adventure** and, since 3.3, nine that react to how hard the PC is working:

- **16-Bit Chronicles:** turn-based combat; the blue window shows the usage and temperature of each component.
- **Last Night:** a ruined street; the harder the PC works, the more people walk down the sidewalk.
- **Midnight Mansion:** a cutaway house with its residents, a storm and candles that go out.
- **Pop Comic:** a sixties comic page that comments on how your computer is doing.
- **Engine Room:** steampunk, with brass dials showing the real data and the time.
- **Underground Complex**, **Impossible Lab**, **Kingdom of Ink** and **Open Desktop**.

They are original scenes drawn by code, except for the **Pop Comic** page, an AI-generated illustration (Canva) on which the program animates panels, sound effects and speech bubbles. Choose them in Appearance, and they stop when the window is minimized. With **Animate backgrounds** (also in Appearance) you can keep them still; if you don't touch it, the Windows animation setting is respected.

## Command line

The arguments and action names are in Spanish.

```powershell
SPECS.exe --energia-ahora apagar --aviso 60                 # shut down after a 60 s warning
SPECS.exe --energia-ahora reiniciar --aviso 120 --forzar    # force programs to close
SPECS.exe --energia-ahora suspender --abrir-specs
SPECS.exe --energia-ahora modo-seguro-red                   # asks for administrator permission
SPECS.exe --energia-cancelar                                # cancels warnings and timed actions
```

Actions: `apagar` (shut down), `apagar-completo` (full shutdown), `reiniciar` (restart), `suspender` (sleep), `hibernar` (hibernate), `cerrar-sesion` (sign out), `bloquear` (lock), `apagar-pantalla` (screen off), `modo-seguro` (safe mode), `modo-seguro-red` (safe mode with networking), `recuperacion` (recovery), `bios`. `--aviso` (warning) goes from 10 to 3600 seconds.

## Building

Requires the .NET 10 SDK and NSIS. More detail in [BUILD.md](BUILD.md).

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-OPTIMUS-3.3-Instalador.exe
```

## Testing

```powershell
dotnet run --project tests/energia        # scheduling, boot and argument rules
dotnet run --project tests/actualizacion  # new versions: published data, notes and when to update
dotnet run --project tests/borrado        # Recycle Bin, cleanup, drive health, game mode and logs
dotnet run --project tests/diagnostico    # Windows problems and network diagnosis
dotnet run --project tests/historial      # history and usage by program
dotnet run --project tests/privacidad     # report without personal data and preferences backup
dotnet run --project tests/traducciones   # language table
python3 tests/contraste.py                # theme and skin contrast
bash tests/escenas/ver.sh bench           # skin scenes (Linux with Wine)
# installer in Wine (see the script header):
bash tests/instalador/probar.sh --pub <publish folder> --prefix <wine prefix>
# full cycle in Wine, with a publish made with -p:Pruebas=true and a disposable prefix:
python3 tests/extremo/probar.py --pub <publish folder> --prefix <wine prefix> --display 94
```

`-p:Pruebas=true` builds a **test-only** version: with the `SPECS_ENERGIA_PRUEBA` variable the power actions are only written to the log, and with `SPECS_MODO_SEGURO` (1 or 2) safe mode is simulated. Never ship that build. Without it, **shut down, restart and safe mode really happen**.

## Known risk

A .NET program running as administrator can load a *profiler* named by the user's environment variables. Someone who already runs code in your session could use it to gain permissions through SPECS. This is accepted because it requires that prior access, it affects any .NET program, Microsoft does not consider UAC a security boundary, and preventing it would require a native launcher or a service. .NET startup hooks (`DOTNET_STARTUP_HOOKS`) are disabled.

## Code signing (optional)

So that Windows SmartScreen and Defender show fewer warnings, the program and the installer can be signed with a code signing certificate (bought from a certificate authority, for example Certum, Sectigo or DigiCert).

1. Install the Windows SDK (it includes `signtool.exe`) and set `SPECS_PFX` and `SPECS_PFX_PASS` to the certificate path and password.
2. Sign the program: `installer\firmar.cmd publish\SPECS.exe`
3. Build the signed installer: `makensis -DSIGNCMD="firmar.cmd" -DSRCDIR=..\publish SPECS.nsi`

## How it was made

SPECS OPTIMUS is a project by **Dj Sonic**, based on [SPECS — System Insight](https://github.com/unupunct/SPECS) by unupunct. The ideas and direction of this edition are by Dj Sonic, who defines the features and the design, and makes the decisions.

It is developed with **AI-assisted programming**: Claude, by Anthropic, works as the programming assistant and, under that direction, writes code, tests and documentation. The illustration of the Pop Comic skin was generated with AI (Canva).

Since 3.1, before release every version goes through automated tests (scheduled shutdown, installer, translations, contrast, updates and, since 3.3, deletion, history, diagnosis and privacy) and through code and security reviews, also AI-assisted. The tests are in `tests/`.

**Human code review:** [sawady](https://github.com/sawady), a programmer, reviewed the source code of several versions. This contribution was the review only, with no part in the programming.

The code is open: anyone can review it, and findings can be reported in [Issues](https://github.com/DjSonic01/SPECS-OPTIMUS/issues).

## License

MIT ([LICENSE](LICENSE)) — Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modifications)
