param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\WinPersonalizationPlaceholder"),
    [switch]$PurgeUserData
)

$ErrorActionPreference = "Stop"

$running = Get-Process -Name "WinPersonalization.App" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping running WinPersonalization.App.exe..."
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

# Remove per-user Run entry if registered
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Test-Path $runKey) {
    Remove-ItemProperty -Path $runKey -Name "WinPersonalizationPlaceholder" -ErrorAction SilentlyContinue
}

# Remove Start Menu shortcut
$programsDir = [Environment]::GetFolderPath("Programs")
$shortcutPath = Join-Path $programsDir "Avora.lnk"
if (Test-Path $shortcutPath) {
    Remove-Item $shortcutPath -Force
}

# Remove installed application binaries
if (Test-Path $InstallDir) {
    Remove-Item $InstallDir -Recurse -Force
    Write-Host "Removed application directory: $InstallDir"
}

if ($PurgeUserData) {
    $dataDir = Join-Path $env:LOCALAPPDATA "WinPersonalizationPlaceholder"
    if (Test-Path $dataDir) {
        Remove-Item $dataDir -Recurse -Force
        Write-Host "Purged local user configuration & SQLite workspace: $dataDir"
    }
}

Write-Host "Uninstall complete."
