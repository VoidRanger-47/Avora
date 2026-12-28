param(
    [string]$Version = "1.0.0.0",
    [string]$DotnetPath = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
)
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path $DotnetPath)) { $DotnetPath = "dotnet" }

$manifestSrc = Join-Path $repoRoot "packaging\Package.appxmanifest"
$manifestText = Get-Content $manifestSrc -Raw
if ($manifestText -match 'REPLACE-WITH-PARTNER-CENTER-PUBLISHER-GUID') {
    Write-Warning "packaging\Package.appxmanifest still contains the placeholder Publisher GUID."
    Write-Warning "Replace Identity/@Name and Identity/@Publisher with your reserved values from Partner Center before uploading!"
}

Write-Host "1) Building native AvoraIsland.exe..."
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot "src\AvoraIslandLite\build.ps1")

Write-Host "2) Staging self-contained Avora.exe + AvoraIsland.exe + Store assets..."
$stagingDir = Join-Path $repoRoot "packaging\msix-staging"
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

& $DotnetPath publish (Join-Path $repoRoot "src\App.UI\App.UI.csproj") `
    -c Release -r win-x64 --self-contained true -o $stagingDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit $LASTEXITCODE" }

Copy-Item (Join-Path $repoRoot "src\AvoraIslandLite\bin\AvoraIsland.exe") (Join-Path $stagingDir "AvoraIsland.exe") -Force
Copy-Item $manifestSrc (Join-Path $stagingDir "AppxManifest.xml") -Force

$assetsDst = Join-Path $stagingDir "Assets"
New-Item -ItemType Directory -Force -Path $assetsDst | Out-Null
Copy-Item (Join-Path $repoRoot "packaging\Assets\*") $assetsDst -Force -Recurse

# Update version inside staged AppxManifest.xml if a custom version was passed
$stagedManifest = Join-Path $stagingDir "AppxManifest.xml"
(Get-Content $stagedManifest -Raw) -replace 'Version="[^"]+"', "Version=`"$Version`"" |
    Set-Content $stagedManifest -Encoding UTF8

$makeAppx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Filter makeappx.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $makeAppx) {
    Write-Warning "makeappx.exe (Windows SDK) is not installed on this PC."
    Write-Host "Install it with: winget install Microsoft.WindowsSDK.10.0.26100"
    Write-Host "Then re-run:     powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-msix.ps1 -Version $Version"
    Write-Host "Staging folder is ready at: $stagingDir"
    exit 1
}

$distDir = Join-Path $repoRoot "packaging\dist"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
$outMsix = Join-Path $distDir "Avora_${Version}_x64.msix"
if (Test-Path $outMsix) { Remove-Item $outMsix -Force }

Write-Host "3) Packing single .msix file..."
& $makeAppx pack /d $stagingDir /p $outMsix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed with exit $LASTEXITCODE" }

$item = Get-Item $outMsix
Write-Host ""
Write-Host "BUILT MSIX: $($item.FullName) ($([math]::Round($item.Length / 1MB, 1)) MB)"
Write-Host "Upload this single file to Microsoft Partner Center -> Packages."
Write-Host "Microsoft Store will sign it automatically for free."
