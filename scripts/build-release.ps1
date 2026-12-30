param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [ValidateSet("win-x64", "win-arm64")]
    [string]$RuntimeIdentifier = "win-x64",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

function Resolve-DotNet {
    $localSdkDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
    if (Test-Path $localSdkDotnet) {
        $env:DOTNET_ROOT = Split-Path $localSdkDotnet -Parent
        return $localSdkDotnet
    }
    return "dotnet"
}

$dotnet = Resolve-DotNet
$repoRoot = Split-Path $PSScriptRoot -Parent
Push-Location $repoRoot

try {
    if (-not $SkipTests) {
        Write-Host "Running test suites (Core.Tests .. Phase7.Tests)..."
        $suites = @(
            "tests\Core.Tests\Core.Tests.csproj",
            "tests\Phase2.Tests\Phase2.Tests.csproj",
            "tests\Phase3.Tests\Phase3.Tests.csproj",
            "tests\Phase4.Tests\Phase4.Tests.csproj",
            "tests\Phase5.Tests\Phase5.Tests.csproj",
            "tests\Phase6.Tests\Phase6.Tests.csproj",
            "tests\Phase7.Tests\Phase7.Tests.csproj"
        )
        foreach ($suite in $suites) {
            & $dotnet test $suite -c $Configuration --no-restore
            if ($LASTEXITCODE -ne 0) { throw "Tests failed in $suite" }
        }
    }

    $releaseRoot = Join-Path $repoRoot "artifacts\release"
    $publishDir = Join-Path $releaseRoot $RuntimeIdentifier
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

    Write-Host "Building unpackaged self-contained App.UI ($Configuration | $RuntimeIdentifier)..."
    & $dotnet build "src\App.UI\App.UI.csproj" -c $Configuration -r $RuntimeIdentifier --no-restore
    if ($LASTEXITCODE -ne 0) { throw "App.UI build failed" }

    $binDir = Join-Path $repoRoot "src\App.UI\bin\$Configuration\net8.0-windows10.0.19041.0\$RuntimeIdentifier"
    if (-not (Test-Path (Join-Path $binDir "WinPersonalization.App.exe"))) {
        throw "Expected WinPersonalization.App.exe was not found in '$binDir'."
    }

    Write-Host "Staging self-contained runtime artifacts to '$publishDir'..."
    Copy-Item -Path (Join-Path $binDir "*") -Destination $publishDir -Recurse -Force

    $curatedWallpapersDir = Join-Path $repoRoot "wallpapers"
    if (Test-Path $curatedWallpapersDir) {
        $destWallpapersDir = Join-Path $publishDir "wallpapers"
        New-Item -ItemType Directory -Force -Path $destWallpapersDir | Out-Null
        Copy-Item -Path (Join-Path $curatedWallpapersDir "*-4k.jpg") -Destination $destWallpapersDir -Force -ErrorAction SilentlyContinue
    }

    $zipName = "WinPersonalization-$RuntimeIdentifier.zip"
    $zipPath = Join-Path $releaseRoot $zipName
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

    $sha256 = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifest = [ordered]@{
        schemaVersion = "1.0.0"
        version = "0.7.0"
        releaseDateUtc = (Get-Date).ToUniversalTime().ToString("o")
        assetFileName = $zipName
        sha256 = $sha256
        releaseNotes = "Phase 7 Release: Safe Windows Dark/Light/Cursor apply & rollback, PresentMon FPS adapter, encrypted LAN companion listener, Sparse MSIX manifest, global hotkeys, and UIA accessibility audit."
        minWindowsBuild = "19041"
    } | ConvertTo-Json -Depth 4

    $manifestPath = Join-Path $releaseRoot "release-manifest.json"
    Set-Content -Path $manifestPath -Value $manifest -Encoding UTF8

    Write-Host "Release package created:"
    Write-Host "  Directory : $publishDir"
    Write-Host "  Archive   : $zipPath"
    Write-Host "  SHA-256   : $sha256"
    Write-Host "  Manifest  : $manifestPath"
}
finally {
    Pop-Location
}
