$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $dir "bin"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$outExe = Join-Path $outDir "AvoraIsland.exe"
$sources = @(
    (Join-Path $dir "NativeInterop.cs"),
    (Join-Path $dir "ThemesAndState.cs"),
    (Join-Path $dir "IslandRenderers.cs"),
    (Join-Path $dir "DrapeoRenderers.cs"),
    (Join-Path $dir "TaskbarAndGenie.cs"),
    (Join-Path $dir "Switchers.cs"),
    (Join-Path $dir "AvoraIslandApp.cs")
)

$refs = @(
    "/r:System.dll",
    "/r:System.Drawing.dll",
    "/r:System.Core.dll",
    "/r:System.Web.Extensions.dll"
)

& $csc /nologo /target:winexe /platform:x64 /unsafe+ /optimize+ /out:$outExe $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit $LASTEXITCODE" }

# Also place a copy beside Avora.exe if Release output exists
$avoraDir = Join-Path $dir "..\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64"
if (Test-Path $avoraDir) {
    Copy-Item -Path $outExe -Destination (Join-Path $avoraDir "AvoraIsland.exe") -Force
}

$item = Get-Item $outExe
Write-Host "BUILT: $($item.FullName) ($([math]::Round($item.Length / 1KB, 1)) KB)"
