# ============================================================================
# EnderLilies PCK export + deploy script
# ============================================================================
# `dotnet build` auto-copies DLL via csproj "Copy Mod" target, but .pck is
# produced by Godot's resource packaging and must be re-exported whenever
# .tscn / .png / .tres / localization resources change.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\export-pck.ps1
# ============================================================================

$ErrorActionPreference = 'Stop'

# --- Paths (edit to match your machine) ------------------------------------
$GodotExe   = 'D:\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
$ProjectDir = $PSScriptRoot
$PresetName = 'Windows Desktop'
$OutputPck  = 'D:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\EnderLilies\EnderLilies.pck'
# ---------------------------------------------------------------------------

if (-not (Test-Path $GodotExe)) {
    Write-Host "[ERROR] Godot exe not found: $GodotExe" -ForegroundColor Red
    exit 1
}

if (-not (Test-Path (Join-Path $ProjectDir 'project.godot'))) {
    Write-Host "[ERROR] project.godot not found under: $ProjectDir" -ForegroundColor Red
    exit 1
}

$OutputDir = Split-Path $OutputPck -Parent
if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
}

Write-Host "========================================================"
Write-Host "  Exporting PCK"
Write-Host "    Godot:   $GodotExe"
Write-Host "    Project: $ProjectDir"
Write-Host "    Preset:  $PresetName"
Write-Host "    Output:  $OutputPck"
Write-Host "========================================================"

$BeforeTime = if (Test-Path $OutputPck) { (Get-Item $OutputPck).LastWriteTime } else { $null }

& $GodotExe --headless --path $ProjectDir --export-pack $PresetName $OutputPck
$exitCode = $LASTEXITCODE

if ($exitCode -ne 0) {
    Write-Host ""
    Write-Host "[ERROR] Godot exit code $exitCode, export failed." -ForegroundColor Red
    exit $exitCode
}

if (-not (Test-Path $OutputPck)) {
    Write-Host "[ERROR] Export succeeded but pck file missing: $OutputPck" -ForegroundColor Red
    exit 1
}

$AfterTime = (Get-Item $OutputPck).LastWriteTime
$AfterSize = (Get-Item $OutputPck).Length

Write-Host ""
Write-Host "[OK] PCK exported successfully" -ForegroundColor Green
Write-Host "     Size:          $([math]::Round($AfterSize / 1MB, 2)) MB"
Write-Host "     LastWriteTime: $AfterTime"
if ($BeforeTime) {
    Write-Host "     (Before:       $BeforeTime)"
}
