**English** · [Español](LEEME.md)

# SPECS OPTIMUS 3.4 — System Diagnostics and Optimization

<img src="docs/img/logo.png" alt="SPECS OPTIMUS logo" width="180" align="right">

An open-source Windows program that shows what your PC has and how it is running, and helps you keep it in shape: live gauges, temperatures, drive health, cleanup, scheduled shutdown and 42 skins. Available in English, Spanish and Portuguese.

SPECS OPTIMUS is a free, non-profit project, made as a hobby and shared as open source.

It is an edition of [SPECS — System Insight](https://github.com/unupunct/SPECS) (MIT), by unupunct.

**[Download](https://github.com/DjSonic01/SPECS-OPTIMUS/releases/latest)** · [Screenshots](#screenshots) · [Features](#features) · [Skins](#themes-and-skins) · [What changed](CHANGELOG.md)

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

Screenshots of version 3.4 with a sample computer. Click an image to see it full size.

## Features

### Get to know your PC
- **Dashboard** with live gauges for processor, memory, graphics card, temperature and score. You can reorder it and hide what you don't use.
- **Hardware:** processor, motherboard, memory, graphics, storage with SMART health, sensors, network, USB, audio and drivers.
- **System score** with recommendations, and **benchmarks** for disk, processor and memory.
- **Before and after:** saves how your PC is doing before a change (a driver, a component, a cleanup) and then compares temperatures, performance and space.
- **Reports** in HTML, PDF, TXT, CSV and JSON, with an option to hide your personal data.

### See how it is doing
- **Live monitor:** processor core by core, memory, drives, network and graphics card with the temperature of each zone.
- **Usage by program:** what is using the processor, memory, disk, graphics card and network.
- **History** of up to a year of usage, temperatures, drive health and battery, with a **monthly summary** in plain words.
- **Alerts** for temperature, free space and drive health, and a **bell** with the latest notices.
- **Windows problems:** blue screens, unexpected shutdowns, drives and crashing programs, explained and with things to try.
- **Network:** speed test with Cloudflare and a diagnosis that marks outages and tells where the fault seems to be.

### Look after it
- **Cleanup** of temporary files, caches and browsers, by hand or on a schedule.
- **Large and duplicate files**, disk space and memory release.
- **Startup programs:** what starts with Windows, with a checkbox to turn it on or off.
- **Uninstaller** that then looks for leftovers and backs them up before deleting them.
- **Drivers:** age, official site and update through Windows Update, with a restore point.

### Games
- **FPS counter** over the game, with frame time, 1% low, usage and temperatures, and a session history.
- **Game mode:** when a game opens it switches to maximum performance, can close the programs you choose and then goes back to your power plan.
- **Profiles** for Gaming, Work and Night, plus your own: they change skin, accent, widgets, FPS counter, alerts and power at once. Turn them on by hand, on a schedule or when a game opens.

### Automate
- **[Scheduled shutdown](#scheduled-shutdown)** at a given time, after a while, on set days or when something happens, with a countdown and an optional password.
- One-time **[safe mode](#safe-mode)**, and **keep awake**.

### Your way
- **[42 skins](#themes-and-skins)** and 7 themes, plus an editor to build your own; favorites, search and automatic change by time of day.
- Desktop **widgets**: several at once, in 11 styles.
- A **menu** that can be narrowed, with sections that fold, and search with Ctrl+F.
- **System tray**, keyboard shortcuts and start with Windows.
- **English, Spanish and Brazilian Portuguese.** Chosen when installing or in Settings.

<details>
<summary><b>Good to know</b></summary>

- **Permissions:** it works without administrator rights, but the processor temperature, the FPS counter, network usage by program and part of the cleanup need them. There is a button to reopen it with those rights.
- **Processor temperature:** it uses the PawnIO driver, which is installed separately. If it can't be installed, SPECS OPTIMUS reads the temperature from **Core Temp** while it is open. The "Won't install? See alternative" button explains both options.
- **Graphics card zones:** each brand and model reports different data (chip, hot spot, memory, voltage regulators). If something is missing, the program says so. With a dedicated card, integrated graphics are hidden; this can be changed in Settings.
- **Usage by program:** it groups the processes of the same program. "Disk" counts everything it reads and writes. It doesn't close programs: it opens Task Manager.
- **History:** it saves one reading per minute while SPECS OPTIMUS is open, in `%LOCALAPPDATA%\SPECS\historial`. It can be turned off or erased in Settings.
- **Windows problems:** it only reads what Windows logged in the last 30 or 90 days. The causes are a guide.
- **Network diagnosis:** it tests 1, 10 or 60 minutes against your router, 1.1.1.1 (Cloudflare) and your DNS server, and saves a report for the provider.
- **Speed test:** it only connects when you start it. If Cloudflare rejects it, it offers to run it on their site.
- **Deletion:** files go to the Recycle Bin; what doesn't fit is not deleted without asking. The registry and tasks are backed up in `%APPDATA%\SPECS\respaldos`.
- **Preferences backup:** a `.specsoptimus` file with appearance, profiles, widgets, FPS, alerts and shortcuts. It carries no computer data and nothing that makes the program act.
- **Skins and usage:** in Appearance, "Measure usage" compares how much each one uses on your computer.
- **Translations:** they are in `src/SPECS/Assets/Lang/strings.tsv` (Spanish, English, Portuguese). To fix one, just edit that file.

</details>

## Privacy

- Everything stays on your PC: SPECS OPTIMUS has no accounts, ads or usage statistics.
- It connects to the internet in these cases: to check GitHub for a new version (this can be turned off), to download it, and when you start the speed test, the network diagnosis or the driver search.
- "Report a problem" prepares the text, shows you all of it and opens GitHub so you can send it yourself.

## Download

The installers are in the [repository releases](https://github.com/DjSonic01/SPECS-OPTIMUS/releases). 64-bit Windows 10 or 11.

- **Recommended version: 3.4.**
- From **3.2** on, it updates without leaving the program. Earlier versions (**3.1**, **3.0** and **2.9**) have no automatic updates: install the new one by hand, and your preferences are kept.

## Updates

SPECS OPTIMUS looks for a new version when it opens and every 6 hours. If there is one, a small window shows what's new and four options: **Update now**, **See what's new**, **Later** or **Skip this version**.

In **Settings → Updates** you choose between not checking, only notifying (default), downloading and asking, or updating automatically. The **"Search for updates"** button checks right away. The file is verified before installing; the installer keeps the language, shortcuts and preferences and, if something fails, the version you had stays.

What changed in each version: [CHANGELOG.md](CHANGELOG.md)

## Scheduled shutdown

- **Actions:** shut down (with fast startup, if enabled), full shutdown, restart, sleep, hibernate, sign out, lock, turn off the screen, restart into safe mode (with or without networking), into the recovery menu or into BIOS/UEFI. Sleep and hibernate only appear if the computer supports them.
- **When:** after a while, at a given time, on fixed days or when something happens: no keyboard or mouse use, processor or network idle, a program closes, low battery or high temperature. Conditions can be combined (all or any) and must hold for the chosen time.
- **Warning:** before acting, a countdown lets you **cancel**, **postpone** 5, 15 or 30 minutes or do it now.
- **Unsaved work:** a program with unsaved changes can hold the shutdown. "Force programs to close" (off by default) avoids that, but **unsaved work is lost**.
- Actions scheduled for a given time work with SPECS closed (Windows Task Scheduler); if the time has passed, they don't run later. **Conditions need SPECS running**, at least in the tray.
- **Optional password** (off by default): if you turn it on, SPECS OPTIMUS asks for it to schedule, change or remove a shutdown and, if you want, to cancel the countdown too. It prevents changes made from the program. It is no substitute for your Windows password: an administrator, or an experienced person using your same account, can remove it.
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

## Themes and skins

**7 themes:** Midnight, Graphite, Light, Ocean, Retro Neon, Forest and High contrast, plus an editor to build your own with a background image.

**42 skins**, 31 of them animated:

| Category | Skins |
| --- | --- |
| Games | Game Library\*, 16-Bit Chronicles\*, Last Night\*, Midnight Mansion\*, Underground Complex\*, Impossible Lab\*, Kingdom of Ink\*, 16-Bit Speed, 8-Bit Adventure, 16-bit Arcade, 16-BIT Black, 8-Bit Red and Cream, 8-Bit Gray, 32-Bit Gray |
| Comic | Pop Comic\*, Golden Age Comic\*, Modern Comic\* |
| PC and tech | Green Rig\*, Red Rig\*, Engine Room\*, Open Desktop\*, Hacker terminal, Gamer RGB |
| Argentina | Buenos Aires by Night, Perito Moreno Glacier, Champions' Night |
| DJ | DJ Neon, DJ Neon Black, DJ Neon Laser, DJ Neon Vinyl, DJ Neon Pulse |
| Cities and neon | City Pop Sunset, Tokyo Neon Night, Pixel City Night, Miami Sunset |
| Classics | Classic Desktop 98, Classic Desktop XP, Frutiger Aero Aquatic, Frutiger Aero Nature, Frutiger Aero Aurora |
| Sea | Abyssal City, Bioluminescent Trench |

\* **They react to your PC.** In Green Rig and Red Rig the fans spin with the real load; in Last Night, the harder the PC works, the more zombies walk down the street; in the comics, the characters comment on how busy the computer is.

Animations stop when the window is minimized. **Animate backgrounds**, in Appearance, freezes them; if you leave it alone, the Windows animation setting is followed. They are original scenes drawn by code, except for the pages of the three comics, which are AI-generated illustrations (Canva) on which the program animates panels, sound effects and speech balloons.

## For developers

Every change is built and tested on its own on GitHub, on Windows: [Compilar](https://github.com/DjSonic01/SPECS-OPTIMUS/actions).

<details>
<summary><b>Command line, building, testing, code signing and known risk</b></summary>

### Command line

The arguments and action names are in Spanish.

```powershell
SPECS.exe --energia-ahora apagar --aviso 60                 # shut down after a 60 s warning
SPECS.exe --energia-ahora reiniciar --aviso 120 --forzar    # force programs to close
SPECS.exe --energia-ahora suspender --abrir-specs
SPECS.exe --energia-ahora modo-seguro-red                   # asks for administrator permission
SPECS.exe --energia-cancelar                                # cancels warnings and timed actions
```

Actions: `apagar` (shut down), `apagar-completo` (full shutdown), `reiniciar` (restart), `suspender` (sleep), `hibernar` (hibernate), `cerrar-sesion` (sign out), `bloquear` (lock), `apagar-pantalla` (screen off), `modo-seguro` (safe mode), `modo-seguro-red` (safe mode with networking), `recuperacion` (recovery), `bios`. `--aviso` (warning) goes from 10 to 3600 seconds.

### Building

Requires the .NET 10 SDK and NSIS. More detail in [BUILD.md](BUILD.md).

```powershell
dotnet publish src/SPECS/SPECS.csproj -c Release -r win-x64 --self-contained true -o publish
copy src\SPECS\Assets\Fonts\OFL-fuentes.txt publish\
cd installer
makensis -DSRCDIR=..\publish SPECS.nsi   # → SPECS-OPTIMUS-3.4-Instalador.exe
```

### Testing

```powershell
dotnet run --project tests/energia        # scheduling, boot and argument rules
dotnet run --project tests/actualizacion  # new versions: published data, notes and when to update
dotnet run --project tests/borrado        # Recycle Bin, cleanup, drive health, game mode and logs
dotnet run --project tests/diagnostico    # Windows problems and network diagnosis
dotnet run --project tests/historial      # history and usage by program
dotnet run --project tests/datos          # Dashboard, monthly summary and before and after
dotnet run --project tests/perfiles       # profiles, favorites and skin change by time of day
dotnet run --project tests/skins          # scenes and usage of the skins
dotnet run --project tests/ventana        # folding menu and welcome
dotnet run --project tests/privacidad     # report without personal data and preferences backup
dotnet run --project tests/traducciones   # language table
python3 tests/contraste.py                # theme and skin contrast
python3 tests/silencio.py                 # no error is discarded without a reason
bash tests/escenas/ver.sh bench           # skin scenes (Linux with Wine)
# installer in Wine (see the script header):
bash tests/instalador/probar.sh --pub <publish folder> --prefix <wine prefix>
# full cycle in Wine, with a publish made with -p:Pruebas=true and a disposable prefix:
python3 tests/extremo/probar.py --pub <publish folder> --prefix <wine prefix> --display 94
```

`-p:Pruebas=true` builds a **test-only** version: with the `SPECS_ENERGIA_PRUEBA` variable the power actions are only written to the log, and with `SPECS_MODO_SEGURO` (1 or 2) safe mode is simulated. Never ship that build. Without it, **shut down, restart and safe mode really happen**.

### Code signing (optional)

So that Windows SmartScreen and Defender show fewer warnings, the program and the installer can be signed with a code signing certificate (bought from a certificate authority, for example Certum, Sectigo or DigiCert).

1. Install the Windows SDK (it includes `signtool.exe`) and set `SPECS_PFX` and `SPECS_PFX_PASS` to the certificate path and password.
2. Sign the program: `installer\firmar.cmd publish\SPECS.exe`
3. Build the signed installer: `makensis -DSIGNCMD="firmar.cmd" -DSRCDIR=..\publish SPECS.nsi`

### Known risk

A .NET program running as administrator can load a *profiler* named by the user's environment variables. Someone who already runs code in your session could use it to gain permissions through SPECS. This is accepted because it requires that prior access, it affects any .NET program, Microsoft does not consider UAC a security boundary, and preventing it would require a native launcher or a service. .NET startup hooks (`DOTNET_STARTUP_HOOKS`) are disabled.

</details>

## How it was made

SPECS OPTIMUS is a project by **Dj Sonic**, based on [SPECS — System Insight](https://github.com/unupunct/SPECS) by unupunct. The ideas and direction of this edition are by Dj Sonic, who defines the features and the design, and makes the decisions.

It is developed with **AI-assisted programming**: Claude, by Anthropic, works as the programming assistant and, under that direction, writes code, tests and documentation. The illustrations of the three comics were generated with AI (Canva).

Before release, every version goes through automated tests (scheduled shutdown, installer, translations, contrast, updates, deletion, history, diagnosis, privacy, profiles and skins) and through code and security reviews, also AI-assisted. The tests are in `tests/`.

**Human code review:** [sawady](https://github.com/sawady), a programmer, reviewed the source code of several versions. This contribution was the review only, with no part in the programming.

The code is open: anyone can review it, and findings can be reported in [Issues](https://github.com/DjSonic01/SPECS-OPTIMUS/issues).

## License

MIT ([LICENSE](LICENSE)) — Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modifications)
