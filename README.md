# LidAwake

A lightweight (~15 KB), zero-dependency Windows system tray utility that lets you toggle keeping your laptop running when the lid is physically closed.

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

## License

[MIT](LICENSE)
