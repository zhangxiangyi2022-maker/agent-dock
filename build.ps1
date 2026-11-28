param(
    [switch]$RunTests = $true,
    [switch]$PackageZip = $true
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root "dist"
$objDir = Join-Path $root "obj"

if (Test-Path $objDir) { Remove-Item -Recurse -Force $objDir }
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# Remove legacy unsigned .exe if present so security scanners never flag it
$legacyExe = Join-Path $distDir "AgentDock.exe"
if (Test-Path $legacyExe) { Remove-Item -Force $legacyExe }

if ($RunTests) {
    Write-Host "Running AgentDock Self-Tests..."
    & powershell.exe -Sta -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "AgentDock.ps1") -SelfTest
    if ($LASTEXITCODE -ne 0) { throw "Self-tests failed with exit code $LASTEXITCODE" }
}

if ($PackageZip) {
    $stageDir = Join-Path $distDir "AgentDock-Portable"
    if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
    New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

    Copy-Item (Join-Path $root "AgentDock.vbs") (Join-Path $stageDir "AgentDock.vbs")
    Copy-Item (Join-Path $root "AgentDock.ps1") (Join-Path $stageDir "AgentDock.ps1")
    Copy-Item (Join-Path $root "Install-Desktop-Shortcut.cmd") (Join-Path $stageDir "Install-Desktop-Shortcut.cmd")
    Copy-Item (Join-Path $root "README.md") (Join-Path $stageDir "README.md")
    Copy-Item (Join-Path $root "LICENSE") (Join-Path $stageDir "LICENSE")
    Copy-Item -Recurse (Join-Path $root "src") (Join-Path $stageDir "src")
    Copy-Item -Recurse (Join-Path $root "public") (Join-Path $stageDir "public")
    if (Test-Path (Join-Path $root "plugins")) {
        Copy-Item -Recurse (Join-Path $root "plugins") (Join-Path $stageDir "plugins")
    }

    $zipPath = Join-Path $distDir "AgentDock-v1.0.0-win.zip"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -CompressionLevel Optimal
    Write-Host "Packaged portable ZIP: $zipPath ($((Get-Item $zipPath).Length) bytes)"
}
