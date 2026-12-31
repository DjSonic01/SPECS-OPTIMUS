**English** · [Español](HISTORIAL.md)

# SPECS OPTIMUS version history

SPECS OPTIMUS is based on [SPECS — System Insight](https://github.com/unupunct/SPECS) by unupunct (MIT license). Up to 2.9 the program was called SPECS, "Dj Sonic Edition".

## 3.4 — 2026-12-31

### New
- **New version notice in its own window:** it shows when the program opens, with what's new and the options to update, read more, leave it for later or skip that version.
- **Profiles** for Gaming, Work and Night, plus your own: they change skin, accent, widgets, FPS counter, alerts and power at once, by hand, on a schedule or when a game opens.
- **Monthly summary** in plain words, inside History.
- **Before and after** (Benchmarks): compares how your PC was and how it is after a change.
- **Customizable Dashboard:** choose what you see and in what order.
- **Folding menu:** a click on GENERAL, HARDWARE, SYSTEM or TOOLS hides its options. It can be turned off in Settings.
- **Optional password** for Scheduled shutdown.
- **Three-step welcome** on new installations.
- **Five animated skins** (42 in total): Green Rig, Red Rig, Game Library, Golden Age Comic and Modern Comic.
- **Skins by category**, with search, favorites and automatic change by time of day.
- **Measure usage** of the skins, to know how much each one uses on your computer.

### Improvements
- The program looks for new versions when it opens and every 6 hours; it used to be once a day.
- Safer: web pages open without administrator rights, cleanup checks where each file really is before deleting it, and the program folder is protected even when installed outside "Program Files".
- Internal errors that used to leave no trace are now written to the log.

### Fixed
- Last Night and Midnight Mansion: characters no longer appear or vanish in the middle of the scene.
- On slow computers, animated skins no longer hold back data reading or notices.
- In the comic skins, the knob of options that are off can now be seen.

## 3.3 — 2026-12-30

### New
- **Usage by program:** which program uses the processor, memory, disk, graphics card and network, with a notice in plain words.
- **History:** usage and temperatures for today, 7 days, 30 days or a year, with the programs that used the PC most at each moment, and drive and battery health over time. It is kept only on your PC.
- **Problems** (System → Windows): what Windows logged about blue screens, unexpected shutdowns, drives and crashing programs, explained and with things to try.
- **Network diagnosis** (System → Network): tests the connection for 1, 10 or 60 minutes, marks outages, tells where the fault seems to be and saves a report.
- **Notification bell:** the latest notices are kept and also shown without the tray icon.
- **Report for sharing:** an option to hide your personal data.
- **Preferences backup:** take your settings to another PC.
- **Report a problem**, in About: shows the exact text before opening GitHub.
- **Nine animated skins that react to how hard the PC is working** (37 in total): 16-Bit Chronicles, Last Night, Midnight Mansion, Pop Comic, Engine Room, Underground Complex, Impossible Lab, Kingdom of Ink and Open Desktop.

### Improvements
- Safer deletion: items that don't fit in the Recycle Bin are no longer deleted without asking, cleanup skips a misconfigured temp folder and doesn't pre-check program duplicates.
- Lower usage when the window is closed or minimized.
- The program's logs rotate on their own and no longer grow without limit.
- Now based on .NET 10.

### Fixed
- Drive health alerts: two identical drives are no longer mixed up, and a slow decline also triggers an alert.
- The power plan returns to the original even if the program closes abruptly during game mode.

## 3.2 — 2026-12-28

### New
- Notice of new versions, with what's new.
- "Search for updates" button in Settings.
- Updates from within the program, in three modes: only notify, download and ask, or update automatically.
- Link to the SPECS OPTIMUS repository and copyright in "About".
- Version history.

### Improvements
- The installer never leaves a version half installed: if something fails, the one you had stays.

## 3.1 — 2026-12-26

### New
- Scheduled shutdown: shut down, restart, sleep and more, after a while, at a given time, on fixed days or when conditions are met, with a warning to cancel or postpone.
- Keep the computer awake, and shutdown history.
- Shutdown shortcuts in the tray and the widget, and command line.
- Restart into safe mode for a single boot, with or without networking.
- SPECS OPTIMUS runs inside safe mode, with limited features.
- Five animated skins: Buenos Aires by Night, Perito Moreno Glacier, Champions' Night, 16-Bit Speed and 8-Bit Adventure (28 in total).

### Improvements
- Visible keyboard focus in every skin, and screen reader announcements in the new features.
- "Animate backgrounds" option to keep animated skins still.

### Fixes
- The program can no longer start twice with Windows.
- The log no longer fills up with slow sensor warnings.

## 3.0 — 2026-12-19

### New
- The program is now called SPECS OPTIMUS, with a new icon.
- Languages: Spanish, English and Portuguese (Brazil), chosen at install time or in Settings.
- Windows autostart manager.
- Program uninstaller with leftover search and backup.
- Speed test over Cloudflare's network, with a rating by use and history.
- Automatic driver updates from Windows Update, with a restore point.
- Usage and temperature per processor core.
- Graphics card temperature by zone, on a map of the card.
- Processor temperature read from Core Temp when PawnIO can't be installed.
- Several desktop widgets at once, and an analog clock.
- Theme editor with background image.
- Animated skins: Classic Desktop XP, three Frutiger Aero, three DJ Neon variants and two underwater ones (23 skins in total).
- Alerts, game mode, scheduled cleanup and large and duplicate file finder.
- History of FPS counter game sessions and of benchmarks.
- Optional notice of new versions, typing the repository by hand.

### Improvements
- Updating from 2.x versions keeps your preferences.

## 2.9 — 2026-12-15

### New
- Manual ordering of widget items, by dragging or with arrows.
- Options to turn off sensors, network speed and disk activity separately.

### Improvements
- Live monitoring is lighter on the computer.
- Animated skins stop when the window is minimized or hidden.
- The FPS counter only listens to the events it needs.

### Fixes
- On startup, any FPS measuring session left open is closed.
- Graphics card usage read from Windows counters no longer stays at zero.

## 2.8 — 2026-12-15

### New
- FPS counter overlaid on games, configurable, with the Ctrl + Shift + F shortcut and a tray entry.
- Start with Windows through Task Scheduler, also with administrator permissions.
- Tray notice when the program starts with Windows.

### Improvements
- The widget always comes back the way it was in the previous session.
- City skin backgrounds are drawn sharper.
- If part of the computer can't be read, the rest is still shown.

### Fixes
- Preferences are now saved when the widget position isn't set.
- "Run as administrator" no longer closes the program without reopening it.
- The same error no longer shows several warning boxes.

## 2.7 — 2026-12-14

### New
- System optimization: file and browser cleanup, disk space and RAM.
- Its own Widget section, with five new ways to show the data.
- Disk usage per drive, in the program and in the widget, sorted by letter, size or health.
- 15 more fonts, and a separate font for menus, widget parts and the computer and user names.
- City Pop Sunset, Tokyo Neon Night and Pixel City Night skins.

## 2.6 — no date recorded

### New
- Widget customization: limits, lock, drag handle, persistence and restore.
- Three new skins.

## 2.5 — no date recorded

### New
- Processor temperature.
- Charts and size in the widget.
- Settings section.
- Own icon.
- 16-BIT skin.
- Overall transparency.

## 2.0 to 2.4 — no date recorded

### New
- Spanish interface.
- Redesign with charts and themes.
- Installer.
- Five skins: DJ Neon, 16-bit Arcade, Hacker terminal, Gamer RGB and Miami Sunset.
- Floating desktop widget.
