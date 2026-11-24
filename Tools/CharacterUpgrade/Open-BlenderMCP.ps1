param([switch]$ShowWindow)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$manifestPath = Join-Path $projectRoot 'Library/Tooling/blender-install.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw 'Run Tools/CharacterUpgrade/download_blender.py first to restore portable Blender.'
}
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$env:BLENDER_USER_SCRIPTS = Join-Path $projectRoot 'Library/Tooling/BlenderScripts'
$env:BLENDER_USER_CONFIG = Join-Path $projectRoot 'Library/Tooling/BlenderConfig'
$env:DISABLE_TELEMETRY = 'true'
New-Item -ItemType Directory -Path $env:BLENDER_USER_CONFIG -Force | Out-Null
$sourcePath = Join-Path $projectRoot 'Tools/ArtSources/CharacterUpgrade/FlashlightHands.blend'
$startupPath = Join-Path $PSScriptRoot 'start_blender.py'
$launchStyle = if ($ShowWindow) { 'Normal' } else { 'Hidden' }
Start-Process -FilePath $manifest.executable -ArgumentList @('--factory-startup', $sourcePath, '--python', $startupPath) -WorkingDirectory $projectRoot -WindowStyle $launchStyle
