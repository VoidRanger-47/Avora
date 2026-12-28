param(
    [string]$Version = "1.0.0",
    [string]$DotnetPath = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
)
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path $DotnetPath)) { $DotnetPath = "dotnet" }

Write-Host "1) Building native AvoraIsland.exe..."
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "src\AvoraIslandLite\build.ps1")

Write-Host "2) Publishing self-contained Avora.exe (win-x64)..."
$publishDir = Join-Path $repoRoot "src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
& $DotnetPath publish (Join-Path $repoRoot "src\App.UI\App.UI.csproj") `
    -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit $LASTEXITCODE" }

Copy-Item (Join-Path $repoRoot "src\AvoraIslandLite\bin\AvoraIsland.exe") (Join-Path $publishDir "AvoraIsland.exe") -Force

$isccCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Warning "Inno Setup 6 (ISCC.exe) is not installed."
    Write-Host "Install it with: winget install JRSoftware.InnoSetup"
    Write-Host "Then re-run: powershell -File scripts\build-installer.ps1 -Version $Version"
    exit 1
}

Write-Host "3) Compiling standalone offline installer with Inno Setup..."
$issPath = Join-Path $repoRoot "packaging\AvoraSetup.iss"
& $iscc "/DMyAppVersion=$Version" "/DSourceDir=$publishDir" $issPath
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit $LASTEXITCODE" }

$outExe = Join-Path $repoRoot "packaging\dist\AvoraSetup-$Version.exe"
Write-Host "BUILT INSTALLER: $outExe"
Write-Host "Next: sign $outExe with a Microsoft Trusted Root code-signing certificate using signtool.exe,"
Write-Host "      then upload to a permanent versioned HTTPS URL (e.g. GitHub Releases v$Version)."
