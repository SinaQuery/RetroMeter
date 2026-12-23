# RetroMeter app (Windows)

Creator: Sina Jahanbakhsh

`RetroMeter.exe` replaces the Python script and the separate LibreHardwareMonitor program. It is one file:
LibreHardwareMonitor's sensor library is built in.

Double-click it and accept the Windows question. It finds the board by itself. Only one program can use the
board, so close the Python script first.

- **The 3D RetroMeter** shows what the box shows: needles, LCD page, switch, LED effect, DISK and PWR lights. Drag to turn it,
  use the wheel to zoom. Click the switch to look at another page, the LCD to edit it, or a meter to go to the lights.
  **Dark room** shows the lights better.
- **LCD:** pick up to four values for each of the three switch positions. The label is optional.
- **Lights:** nine effects, brightness and effect speed. All four LEDs share one wire, so they always change together.
- **Start with Windows:** makes a scheduled task named "RetroMeter" that starts the app at sign-in without a question.
  If you move the exe, switch this off and on again.
- **Closing the window** keeps the app running next to the clock. Right-click the icon there and choose Exit to stop it.

Settings are saved in `RetroMeter.settings.xml` next to the exe. Problems are written to `RetroMeter.log`.

## What it needs

- **WebView2** for the 3D window. It is part of Windows 11. Without it, or with `RetroMeter.exe --plain`, a plain window opens
  that has the same settings. The 3D page is inside the exe and loads nothing from the internet. While the window is open it uses
  part of the graphics chip (about 7 to 12% on Intel integrated graphics), so the GPU meter shows that too. In the tray it uses nothing.

- **Administrator rights and the PawnIO driver**, for CPU temperature and power. Windows only gives these values to a
  driver. PawnIO is installed once per PC, from https://pawnio.eu.
- **Firmware 1.6 on the board** for Breathing, Activity, Heartbeat, Candle and Slow blink. The other effects work with 1.5.
  See `firmware\retrometer`.
- .NET Framework 4.8, which is part of Windows 10 and 11.

`RetroMeter.exe` is not stored in the repository. Build it as below, or take it from the project's releases if there are any.

## Building

    powershell -ExecutionPolicy Bypass -File build.ps1

This uses the C# compiler inside Windows, so there is nothing to install. That compiler only knows C# 5.

| File | What it does |
|---|---|
| `src\Metrics.cs` | Reads Windows' own counters and the LibreHardwareMonitor library |
| `src\Lcd.cs` | Fits values into 16-character lines |
| `src\Engine.cs` | Sends everything to the board 5 times a second |
| `src\Device.cs` | USB serial link |
| `src\WebWindow.cs` | The 3D window: shows the page and passes values and settings |
| `src\ui\` | The page: `scene.js` (3D), `ui.js` (controls), `style.css`, `model.glb` (from `enclosure\retrometer-3d-model.html`), `three.js` |
| `src\MainWindow.xaml`, `MainWindow.cs` | The plain window |
| `src\Program.cs` | Start-up, icon by the clock, Start with Windows |
| `lib\` | LibreHardwareMonitor library 0.9.6 and the files it needs, and WebView2 1.0.3800.47, unmodified |

Licences: see `THIRD-PARTY-NOTICES.md`.
