$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$manifest = Join-Path $dir "AppxManifest.xml"
if (-not (Test-Path $manifest)) {
    throw "AppxManifest.xml not found in $dir"
}
Add-AppxPackage -Register $manifest
Write-Host "Battery Info extension registered! Open Command Palette (Win+Alt+Space) and run 'Reload Command Palette extensions'."
