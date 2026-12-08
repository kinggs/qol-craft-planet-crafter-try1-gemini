param(
    [string]$GamePath = $env:PLANET_CRAFTER_PATH
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($GamePath)) {
    $GamePath = "C:\Program Files (x86)\Steam\steamapps\common\The Planet Crafter"
}

$RepoRoot = Split-Path -Parent $PSScriptRoot
$ZipFile = Get-ChildItem -Path (Join-Path $RepoRoot "dist") -Filter "QolCraftPlanetCrafter-*.zip" |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $ZipFile) {
    throw "No packaged zip found in dist\. Build and package first."
}

$PluginsRoot = Join-Path $GamePath "BepInEx\plugins"
$TargetDir = Join-Path $PluginsRoot "QolCraftPlanetCrafter"

if (-not (Test-Path (Join-Path $GamePath "BepInEx\core"))) {
    throw "BepInEx 5 not found in '$GamePath'. Install BepInEx 5 (win_x64) first."
}

New-Item -ItemType Directory -Force -Path $PluginsRoot | Out-Null
if (Test-Path $TargetDir) {
    Remove-Item -Recurse -Force $TargetDir
}

Expand-Archive -Path $ZipFile.FullName -DestinationPath $PluginsRoot -Force

$BepInExCfg = Join-Path $GamePath "BepInEx\config\BepInEx.cfg"
if (Test-Path $BepInExCfg) {
    $cfgContent = Get-Content -Raw $BepInExCfg
    if ($cfgContent -match "(?m)^HideManagerGameObject = false") {
        $cfgContent = $cfgContent -replace "(?m)^HideManagerGameObject = false", "HideManagerGameObject = true"
        Set-Content -Path $BepInExCfg -Value $cfgContent -NoNewline
        Write-Host "Updated BepInEx.cfg: HideManagerGameObject = true (required for Planet Crafter / Unity 6)."
    }
}

Write-Host "Installed $($ZipFile.Name) to $TargetDir"
Get-Content (Join-Path $TargetDir "version.txt")
