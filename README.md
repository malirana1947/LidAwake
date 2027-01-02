# LidAwake

A lightweight (~15 KB), zero-dependency Windows system tray utility that lets you toggle keeping your laptop running when the lid is physically closed.

## Install

### Winget (recommended)

```powershell
winget install malirana1947.LidAwake
```

Then run `LidAwake` from a terminal to start it, and left-click its tray icon to toggle ON/OFF. Update later with `winget upgrade malirana1947.LidAwake`.

### One-line install (PowerShell)

Open PowerShell and run:

```powershell
irm https://raw.githubusercontent.com/malirana1947/LidAwake/main/install.ps1 | iex
```

This downloads the latest `LidAwake.exe` to `%LocalAppData%\LidAwake\` and starts it. You can [review the installer script](install.ps1) before running it.

### Manual download

1. Download [`LidAwake.exe`](https://github.com/malirana1947/LidAwake/releases/latest/download/LidAwake.exe) from the latest release. No installer, no dependencies — it is a single ~15 KB file.
2. Run it. If Windows SmartScreen appears (the exe is not code-signed), click **More info → Run anyway**.
3. Open the **"Show hidden icons"** tray on the taskbar and left-click the laptop icon to toggle **ON / OFF**.
4. Optional: right-click the tray icon and enable **Start with Windows** so LidAwake launches automatically at sign-in.

To uninstall, right-click the tray icon, choose **Exit (Restore Normal)**, turn off **Start with Windows** first if you enabled it, then delete `LidAwake.exe`.

## Features

- **System tray toggle:** Lives in the Windows "Show hidden icons" notification area — no console window, no taskbar clutter.
- **One-click ON/OFF:** Left-click the tray icon to toggle:
  - **Gray icon (OFF):** Normal Windows lid-close behavior.
  - **Green icon (ON):** Keeps system processes and the display pipeline active when the lid closes.
- **Safe restore:** Saves your original AC and DC lid-close actions (`powercfg`) before changing them to *Do nothing*, and restores them when toggled OFF, on Exit, on logoff/shutdown, or on the next launch after an unexpected crash.
- **Start with Windows:** Optional right-click menu toggle (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`).
- **Single instance:** Uses a named mutex so duplicate copies won't spawn.
- **No external runtime:** Pure C# compiled with the built-in Windows .NET Framework compiler (`csc.exe`).

## Usage

1. Run `LidAwake.exe`.
2. Open the **"Show hidden icons"** tray on the taskbar.
3. **Left-click** the laptop icon to toggle **ON / OFF**.
4. **Right-click** the icon for status, **Start with Windows**, and **Exit (Restore Normal)**.

> **Hardware note:** When enabled, LidAwake sets the lid-close action to *Do nothing* for both AC and DC power and holds `ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED`. All Windows processes, GPU rendering, downloads, screen recording, and remote desktop sessions keep running. However, on some laptops, a hardware Hall-effect lid sensor (BIOS/EC firmware) still turns off the built-in LCD backlight when the lid physically closes — software cannot override that.

## Build from Source

Requires Windows with the built-in .NET Framework 4.x compiler (`csc.exe`). No Visual Studio or SDK install needed.

Run `build.bat`, or compile manually:

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /nologo /target:winexe /optimize+ /out:LidAwake.exe ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  Program.cs
```

## How It Works

- Reads current `SUB_BUTTONS` / `LIDACTION` AC and DC indexes via `powercfg /qh`.
- Backs them up to `%LocalAppData%\LidAwake\original_lid_policy.txt`.
- Sets both AC and DC `LIDACTION` to `0` (*Do nothing*) and activates the scheme.
- Calls `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED)` while enabled.
- Restores the backed-up indexes and clears the execution state when disabled or exiting.

## Use Cases

Keep your Windows laptop running with the lid closed for:

- **Downloads and uploads** that should not pause when you close the lid
- **Remote desktop / remote access** sessions to a closed laptop
- **Screen recording, rendering, compiling, and other long-running tasks**
- **Music, servers, and background jobs** on a laptop used like a desktop (clamshell mode, with or without an external monitor)
- **Presentations and meetings** where closing the lid should not sleep the PC

## FAQ

### How do I keep my Windows laptop running when I close the lid?

Run LidAwake and left-click its tray icon to turn it ON. LidAwake sets the Windows lid-close action to *Do nothing* for both AC and DC power, so closing the lid no longer puts the laptop to sleep.

### How do I stop Windows from sleeping when the lid closes, without changing settings manually?

That is exactly what LidAwake automates: it backs up your current `powercfg` lid-close settings, switches them to *Do nothing* while ON, and restores your original settings when you toggle OFF or exit.

### Does it work in clamshell mode without an external monitor?

Yes. Processes, downloads, GPU rendering, recording, and remote sessions keep running with the lid closed, whether or not an external display is connected.

### Will the built-in screen stay on with the lid closed?

The display pipeline stays active, but on some laptops a hardware lid sensor (BIOS/EC firmware) still turns off the built-in LCD backlight when the lid physically closes. Software cannot override that firmware behavior.

### Is it safe to run a laptop with the lid closed?

Make sure the laptop has ventilation and is not overheating, especially during heavy CPU/GPU work or while charging. Toggle LidAwake OFF when you want normal sleep-on-lid-close behavior back.

## License

[MIT](LICENSE)
