# Contributing to DualMouse

Thank you for contributing to DualMouse.

## Requirements

- Windows 10 or Windows 11 desktop with PowerShell
- .NET Framework 4.8 (included with modern Windows 10/11)

No third-party NuGet packages or build tools are required.

## Build and test

Run from the repository root:

```powershell
.\run-tests.ps1
.\build.ps1
```

Both scripts compile with `/warnaserror+` using the .NET Framework C# compiler. The tests briefly show temporary windows and tray menus and simulate mouse switching; physical mouse verification is still recommended for input or switching changes.

## Coding conventions

- Text files use UTF-8 (no BOM) and LF line endings as configured in `.gitattributes`.
- Keep changes focused and minimal. Do not commit generated binaries (`*.exe`, `*.pdb`) or local settings (`config.json`, `language.txt`).
- Never include unredacted Windows device paths from `%LOCALAPPDATA%\DualMouse\config.json` in issues, tests, or pull requests.

## Translations

Translations live in `languages/<locale>.json` and must match the exact key set of `languages/en-US.json`.

To update an existing translation:

1. Edit the matching file in `languages/`.
2. Keep `{0}` and `{1}` placeholders intact in `"set"`.
3. Run `.\run-tests.ps1` to verify layout and menu rendering across all locales.

To add a new language:

1. Add `languages/<locale>.json` with all keys from `languages/en-US.json`.
2. Register the locale code and display name in `src/Services/Lang.cs` (`Codes`, `Names`, and `Resolve` if needed).
3. Update the language menu separator grouping in `src/DualMouseContext.cs` if appropriate.
4. Run `.\run-tests.ps1` and `.\build.ps1`.
