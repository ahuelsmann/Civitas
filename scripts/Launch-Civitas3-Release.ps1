<#
.SYNOPSIS
    Launches Civitas 3 (Release-Optimized Godot 4.7 Forward+ 3-Zoom-Layer Client).
.PARAMETER Layer
    Initial zoom layer: surface (default), system, or galaxy.
.PARAMETER Planet
    Initial surface planet: earth (default) or kepler.
.PARAMETER Style
    Initial surface art style: tinyglade (default, Weg C) or leckerbissen.
.PARAMETER System
    Initial planetary system: sol (default), kepler, etc.
#>
[CmdletBinding()]
param(
    [ValidateSet("surface", "system", "galaxy")]
    [string]$Layer = "surface",

    [ValidateSet("earth", "kepler")]
    [string]$Planet = "earth",

    [ValidateSet("tinyglade", "leckerbissen")]
    [string]$Style = "tinyglade",

    [string]$System = "sol"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$godotProject = Join-Path $repoRoot "src\Civitas.Rendering.Godot"
$standaloneExe = Join-Path $repoRoot "release\Civitas3.exe"

if (Test-Path $standaloneExe) {
    Write-Host "[Civitas 3 Release] Launching standalone executable: $standaloneExe" -ForegroundColor Cyan
    & $standaloneExe "--" "--layer=$Layer" "--planet=$Planet" "--style=$Style" "--system=$System"
    exit $LASTEXITCODE
}

$godotExe = $env:GODOT4
if ([string]::IsNullOrWhiteSpace($godotExe) -or -not (Test-Path $godotExe)) {
    $wingetRoot = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
    if (Test-Path $wingetRoot) {
        $match = Get-ChildItem -Path $wingetRoot -Directory -Filter "GodotEngine.GodotEngine.Mono_*" |
            ForEach-Object { Get-ChildItem -Path $_.FullName -Recurse -File -Filter "Godot_v*_mono_win64.exe" } |
            Select-Object -First 1
        if ($match) {
            $godotExe = $match.FullName
        }
    }
}

if ([string]::IsNullOrWhiteSpace($godotExe)) {
    throw "Godot 4.7.2 Mono executable not found. Set GODOT4 environment variable or install via WinGet."
}

Write-Host "[Civitas 3 Release] Launching via Godot 4.7 Forward+: $godotExe" -ForegroundColor Cyan
& $godotExe "--path" $godotProject "--" "--layer=$Layer" "--planet=$Planet" "--style=$Style" "--system=$System"
exit $LASTEXITCODE
