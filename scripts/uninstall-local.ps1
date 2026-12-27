param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\WinPersonalizationPlaceholder"),
    [switch]$PurgeUserData
)

$ErrorActionPreference = "Stop"

# Restore the real Windows taskbar before stopping processes (Policy 10.2.7 clean uninstall)
$liteExe = Join-Path $InstallDir "AvoraIsland.exe"
if (Test-Path $liteExe) {
    try { & $liteExe --restore-taskbar } catch { }
}

foreach ($procName in @("Avora", "AvoraIsland", "WinPersonalization.App")) {
    $running = Get-Process -Name $procName -ErrorAction SilentlyContinue
    if ($running) {
        Write-Host "Stopping running $procName..."
        $running | Stop-Process -Force
        Start-Sleep -Milliseconds 300
    }
}

# Remove per-user Run entry if registered
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Test-Path $runKey) {
    Remove-ItemProperty -Path $runKey -Name "WinPersonalizationPlaceholder" -ErrorAction SilentlyContinue
    Remove-ItemProperty -Path $runKey -Name "Avora" -ErrorAction SilentlyContinue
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
    foreach ($name in @("WinPersonalizationPlaceholder", "AvoraIslandLite")) {
        $dataDir = Join-Path $env:LOCALAPPDATA $name
        if (Test-Path $dataDir) {
            Remove-Item $dataDir -Recurse -Force
            Write-Host "Purged local user data: $dataDir"
        }
    }
}

Write-Host "Uninstall complete. Native Windows taskbar restored."
