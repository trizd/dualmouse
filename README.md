# DualMouse

[![CI](https://github.com/trizd/dualmouse/actions/workflows/ci.yml/badge.svg)](https://github.com/trizd/dualmouse/actions/workflows/ci.yml)

[简体中文](README.zh-CN.md) · [Website](https://dualmouse.com) · [Releases](https://github.com/trizd/dualmouse/releases/latest) · [MIT License](LICENSE)

DualMouse remembers which hand you use for each mouse on Windows 10/11. Put one mouse on either side of your keyboard and move the one you want to use. Both devices share the Windows pointer.

[Try the interactive demo](https://dualmouse.com/#preview) · [Release checklist](RELEASING.md)

<p align="center">
  <img src="assets/screenshots/settings-en.png" alt="DualMouse settings window on Windows showing two mice configured for left-handed and right-handed modes" width="340">
</p>

## Set up your mice

1. Download **DualMouse.exe** from [GitHub Releases](https://github.com/trizd/dualmouse/releases/latest) (or build from source using the commands below) and run it.
2. Move the mouse you use with your left hand. On the active card, choose **Left (L)**. This makes the physical right button the primary button.
3. Move the other mouse and choose **Right (R)**. This is the default for new devices.
4. Select **Done**. Settings are saved automatically, and DualMouse stays in the notification area.

> **SmartScreen & verification:** Prebuilt `DualMouse.exe` binaries are compiled from source by GitHub Actions and are currently unsigned, so Windows SmartScreen may show an "Unknown publisher" warning. Check the accompanying `DualMouse.exe.sha256` file before running, or build locally from source.

With the settings window focused, press **L** or **R** to change the active device. Click the tray icon to reopen settings. Right-click it to switch language or exit. The orange left arrow indicates left-handed mode and the blue right arrow indicates right-handed mode.

## How switching works

DualMouse uses Windows Raw Input to identify devices and changes the system-wide primary button. The two cards show the most recently used devices. A third device replaces the least recently used card without erasing its saved setting.

- Move or scroll with the new mouse before clicking. If you click without moving, the first click can use the previous mapping. A single-device click can switch modes after release.
- Check **Pause auto-switch** in the tray menu to pause manually. While paused, the arrow turns gray and Windows controls the primary button. DualMouse disables hand selection and L/R shortcuts. Resume to reapply the active device preference. Manual pause resets on restart.
- Automatic switching pauses while dragging. If two devices press buttons at once, releasing them does not select a new device.
- Touchpad detection depends on the driver. Mouse input without a device handle is treated as touchpad input.
- The tray menu offers 18 language and regional options plus automatic selection. Unmatched system languages fall back to English.

Release all mouse buttons before changing hands, pausing or resuming. DualMouse ignores these commands while a button is held.

## Build and test

Use a Windows desktop with PowerShell and .NET Framework 4.8. Run these commands from the repository root.

```powershell
.\run-tests.ps1
.\build.ps1
```

The scripts use the .NET Framework C# compiler. The build embeds the icon, manifest and language resources in **DualMouse.exe**. Close a running copy through the tray menu before rebuilding. The tests create temporary windows and menus. They simulate device switching and do not replace physical mouse testing.

## Windows settings and startup

DualMouse uses Windows Raw Input to identify the active mouse. When a device takes over, it calls the Windows API `SwapMouseButton` to change the primary button for all applications in the current session. Left-handed mode makes the physical right button primary. Right-handed mode makes the physical left button primary. DualMouse does not overwrite the saved Windows mouse preference. Pausing or exiting normally restores that preference after a switch. If the program is forcibly stopped, you can reset the primary button in Windows Settings under Mouse.

**Run at startup is off by default on a fresh installation.** Existing startup entries are preserved. Selecting the checkbox or tray menu option adds a `DualMouse` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` for the current user. Clearing it removes the entry. Before moving the executable, turn this option off and exit. Enable it again from the new location if desired.

## Privacy

DualMouse works offline. It sends no telemetry, performs no background network requests and does not check for updates. Clicking the website link opens dualmouse.com in your default browser.

Mouse movement, button and wheel events are processed locally without saving an input history. Device paths, names and hand preferences are stored in `%LOCALAPPDATA%\DualMouse\config.json`. The language preference is stored in `language.txt` in the same folder. Device paths can contain unique identifiers. Redact them before sharing configuration files in public issues.

If the main file is missing or invalid, DualMouse tries the previous valid version in `config.json.bak`. An explicit empty device list stays empty. Up to five damaged copies are kept locally as `config.json.corrupt-*.bak`. Backups may also contain hardware identifiers. Redact them before sharing.

## Uninstall

1. Clear **Run at startup** if enabled.
2. Right-click the tray icon and choose **Exit**, then delete **DualMouse.exe**.
3. To remove saved preferences and all local backups, delete `%LOCALAPPDATA%\DualMouse`. Older versions may leave an unused `StartupInitialized` value under `HKCU\Software\DualMouse`.

## Source layout

| Path | Purpose |
| --- | --- |
| `src/Core/` | Motion thresholds, button state, switching and device slots |
| `src/Devices/` and `src/Interop/` | Raw Input, device identification and Windows APIs |
| `src/UI/` | Settings, controls and tray icons |
| `src/Services/` | Device preferences and language selection |
| `src/DualMouseContext.cs` | Input handling, tray menu and startup integration |
| `languages/` and `assets/` | Translations and application icon |
| `tests/` | Regression tests |
| `site/` | Static bilingual website for `dualmouse.com` (Cloudflare Workers Static Assets) |

## Contributing, security, and license

- Contributions and translations: see [CONTRIBUTING.md](CONTRIBUTING.md).
- Security reports: see [SECURITY.md](SECURITY.md).
- Release history: see [CHANGELOG.md](CHANGELOG.md).
- Licensed under the [MIT License](LICENSE).
