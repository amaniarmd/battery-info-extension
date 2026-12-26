# Battery Info for PowerToys Command Palette

A lightweight PowerToys **Command Palette** (`CmdPal`) extension that displays your laptop's battery health, cycle count, capacity wear, live charge status, and laptop model right inside the Command Palette.

## Features

- **Battery Health %** with wear level and color-coded status tag (*Good* ≥ 80%, *Fair* ≥ 60%, *Replace Soon* < 60%)
- **Cycle Count** reported by Windows (`powercfg /batteryreport /xml`)
- **Full Charge Capacity vs. Design Capacity** in `mWh`
- **Current Charge %** and AC power state (live via `GetSystemPowerStatus`)
- **Laptop Model & SKU** (from BIOS registry `HKLM\HARDWARE\DESCRIPTION\System\BIOS` and `powercfg`)
- **Multi-battery support** (labels entries by battery ID when more than one battery is installed)
- **Quick actions:**
  - Click any row to copy its value to the clipboard
  - **Refresh Battery Info** to re-query live data
  - **Copy Summary** to copy a full formatted report
  - **Open Full HTML Battery Report** to generate and open `powercfg` `battery-report.html`

## Requirements

- Windows 10 (19041+) or Windows 11
- [Microsoft PowerToys](https://github.com/microsoft/PowerToys) with **Command Palette** enabled

The Release build is self-contained (`.NET 10` runtime bundled), so end users do **not** need to install .NET separately.

## Build & Install Locally

Requires **.NET 10 SDK** (and Developer Mode enabled in Windows Settings if registering unpackaged):

```powershell
# Publish self-contained win-x64 build
dotnet publish BatteryInfo/BatteryInfo.csproj -c Release -r win-x64 -o publish/win-x64

# Register the extension locally with Windows
Add-AppxPackage -Register ".\publish\win-x64\AppxManifest.xml"
```

Then open **Command Palette** (`Win + Alt + Space`), run **Reload Command Palette extensions** (if it was already open), and search for **Battery Info**.

### CLI Quick Test

```powershell
.\publish\win-x64\BatteryInfo.exe --dump
```

## Publishing

1. Push this repository to GitHub (replace `OWNER/REPO` placeholders in `winget/` manifests and this README).
2. Create and push a version tag such as `v1.0.0` — `.github/workflows/release.yml` builds `win-x64` and `win-arm64` archives and uploads them to the GitHub Release along with SHA-256 hashes.
3. Update the `InstallerUrl` and `InstallerSha256` values in `winget/manifests/.../*.installer.yaml` (using the `release/` zip hash).
4. Submit the manifests to [`microsoft/winget-pkgs`](https://github.com/microsoft/winget-pkgs) via PR (keeping the `windows-commandpalette-extension` tag so Command Palette indexes it automatically).

## Uninstall

```powershell
Get-AppxPackage AliAmani.BatteryInfoForCommandPalette | Remove-AppxPackage
```

## License

[MIT](LICENSE)
