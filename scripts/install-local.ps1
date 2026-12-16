param(
    [string]$SourceDir = "",
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\WinPersonalizationPlaceholder"),
    [switch]$ShowIslandOnLaunch
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path $PSScriptRoot -Parent

if ([string]::IsNullOrWhiteSpace($SourceDir)) {
    $candidates = @(
        (Join-Path $repoRoot "artifacts\release\win-x64"),
        (Join-Path $repoRoot "src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64"),
        (Join-Path $repoRoot "src\App.UI\bin\Debug\net8.0-windows10.0.19041.0\win-x64")
    )
    $SourceDir = $candidates | Where-Object { Test-Path (Join-Path $_ "WinPersonalization.App.exe") } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($SourceDir) -or -not (Test-Path (Join-Path $SourceDir "WinPersonalization.App.exe"))) {
    throw "Could not find WinPersonalization.App.exe. Build first or pass -SourceDir."
}

$running = Get-Process -Name "WinPersonalization.App" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping running WinPersonalization.App.exe before updating files..."
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Write-Host "Copying binaries from '$SourceDir' to '$InstallDir'..."
Copy-Item -Path (Join-Path $SourceDir "*") -Destination $InstallDir -Recurse -Force

$exePath = Join-Path $InstallDir "WinPersonalization.App.exe"
$programsDir = [Environment]::GetFolderPath("Programs")
$shortcutPath = Join-Path $programsDir "Avora.lnk"

$wsh = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exePath
$shortcut.WorkingDirectory = $InstallDir
if ($ShowIslandOnLaunch) {
    $shortcut.Arguments = "--show-island"
}
$shortcut.Description = "Next-generation Windows personalization & desktop activity companion"
$shortcut.Save()

Write-Host "Installed cleanly (standard user scope, zero admin required):"
Write-Host "  Executable : $exePath"
Write-Host "  Shortcut   : $shortcutPath"
