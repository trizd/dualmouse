# Changelog

All notable changes to DualMouse will be documented in this file.

## [0.2.0] - 2026-12-26

### Added
- Per-device left/right primary button memory using Windows Raw Input and `SwapMouseButton`.
- Dual-card settings window for the two most recently used devices, with `L` / `R` keyboard shortcuts.
- Manual pause toggle in the tray menu with gray indicator arrow and automatic restoration of the saved Windows preference.
- Precision touchpad fallback handling (packets with zero device handle).
- 18 built-in interface languages and regions with automatic system matching and RTL layout support for Arabic and Urdu.
- Opt-in "Run at startup" (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\DualMouse`, off by default on fresh installs).
- GitHub Actions CI/release workflows, issue/PR templates, and community documentation.
- Static bilingual website scaffold under `site/` for `dualmouse.com` (Cloudflare Workers Static Assets).
- Rolling configuration backup (`config.json.bak`), automatic quarantine of corrupt configs (`config.json.corrupt-*.bak`), and recovery from the last valid backup.

### Fixed
- Recover missing or malformed device settings from the previous valid file, preserve explicit empty lists and retain up to five damaged copies.
- Validate local website releases before the deployment preview and publication.
- Ignore manual hand changes, pause and resume while a mouse button is held.
- Restore the Windows button preference even if tray cleanup fails during normal exit.
- Ignore `GIDC_ARRIVAL` notifications in `WM_INPUT_DEVICE_CHANGE` so only `GIDC_REMOVAL` clears cached device state.
- Prevent `Lang.Device` from mutating real hardware product names that contain Chinese substrings; preserve disambiguation tags.
- Align active indicator dots and controls properly for RTL locales in the settings window.
- Clamp restored settings window location inside the working area after switching languages.
- Avoid splitting UTF-16 surrogate pairs when truncating long tray tooltips.
- Atomic save and English key fallback in `Lang.cs`; multi-line parsing and unique temp file cleanup in `build-inputs.ps1`.
- Added assembly company, copyright, and informational version metadata.
- Normalized repository text files to LF and removed unused `"init"` translation key.
