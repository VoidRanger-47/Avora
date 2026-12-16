param(
    [string]$ExternalLocation = "",
    [switch]$Unregister
)

$ErrorActionPreference = "Stop"
$packageName = "WinPersonalization.Placeholder"

if ($Unregister) {
    $existing = Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue
    if ($existing) {
        Remove-AppxPackage -Package $existing.PackageFullName
        Write-Host "Unregistered Sparse MSIX identity: $($existing.PackageFullName)"
    }
    else {
        Write-Host "No registered Sparse MSIX identity found for $packageName."
    }
    exit 0
}

$repoRoot = Split-Path $PSScriptRoot -Parent
$manifestPath = Join-Path $repoRoot "packaging\Package.appxmanifest"
if (-not (Test-Path $manifestPath)) {
    throw "Missing sparse manifest at $manifestPath"
}

if ([string]::IsNullOrWhiteSpace($ExternalLocation)) {
    $candidates = @(
        (Join-Path $repoRoot "artifacts\release\win-x64"),
        (Join-Path $repoRoot "src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64"),
        (Join-Path $repoRoot "src\App.UI\bin\Debug\net8.0-windows10.0.19041.0\win-x64")
    )
    $ExternalLocation = $candidates | Where-Object { Test-Path (Join-Path $_ "WinPersonalization.App.exe") } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($ExternalLocation)) {
    throw "Could not resolve ExternalLocation containing WinPersonalization.App.exe. Pass -ExternalLocation explicitly."
}

Write-Host "Note: Windows Sparse Package registration requires Developer Mode or a signed sparse MSIX package."
Write-Host "Attempting Add-AppxPackage -Register '$manifestPath' -ExternalLocation '$ExternalLocation'..."
Add-AppxPackage -Register $manifestPath -ExternalLocation $ExternalLocation
Write-Host "Sparse Package registered. Relaunch WinPersonalization.App.exe to enable OS UserNotificationListener."
