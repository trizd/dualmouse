# DualMouse release checklist

## Before making the repository public

- Verify ownership of trizd/dualmouse, dualmouse.com and both icon files. Record any required credits.
- Inspect the staged file list and diff. Exclude personal device paths, local settings, keys, builds and archives.
- Use main as the default branch. Enable private vulnerability reporting and check the SECURITY.md link.
- Review the [website deployment settings](site/README.md). Keep automatic deployment disabled until the first release.

## Build and test on Windows

- Match the version in Program.cs, DualMouse.manifest, CHANGELOG.md and the intended vX.Y.Z tag.
- Run the following in a clean checkout with Python 3.10+, Node.js 24 and .NET Framework 4.8.

```powershell
python tests/check_public.py
node --check site/public/app.js
.\run-tests.ps1
.\build.ps1
Get-FileHash .\DualMouse.exe -Algorithm SHA256
```

- Test two physical mice on Windows 10 and 11. Swap hands, scroll, click from rest, drag across windows,
  hold a button while pressing L/R, pause, resume, unplug and reconnect, and try a touchpad.
- Check persistence, startup toggle, single instance, display scaling, RTL text and normal exit.
  Repeat with Windows initially configured for each primary button. Restore the original preferences.
- Check both site languages at mobile and desktop widths. Verify that the preview does not change system settings.

## Publish and verify

- Wait for CI on the reviewed main commit. Push an unused vX.Y.Z tag pointing to that commit.
  The Release workflow publishes the executable and its SHA-256 file. Do not reuse tags.
- Download both release assets into an empty folder. Verify the downloaded file against its companion checksum.
  A separate local rebuild can differ because of compiler timestamps and module IDs.

```powershell
$expected = ((Get-Content .\DualMouse.exe.sha256 -Raw) -split "\s+")[0]
if ((Get-FileHash .\DualMouse.exe -Algorithm SHA256).Hash -ne $expected) { throw "Checksum mismatch" }
```

- Verify the latest-release link and enable the website following the site guide.
  If the executable is defective, publish a corrected patch version and clearly flag the affected release.
