# Builds the plugin and packs a drop-in release zip into dist\.
# Usage: .\build-release.ps1            (game closed, so the build can also deploy into the game folder)
#        .\build-release.ps1 -SkipDeploy (game running)
param([switch]$SkipDeploy)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "QoL\QoL.csproj"

[xml]$csproj = Get-Content $proj
$version = $csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$gameDir = $csproj.Project.PropertyGroup.GameDir | Where-Object { $_ } | Select-Object -First 1

dotnet build $proj -c Release --nologo -v q -p:SkipDeploy=$($SkipDeploy.IsPresent.ToString().ToLower())
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dll = Join-Path $root "QoL\bin\Release\InterplanetaryQoL.dll"
$stage = Join-Path $root "dist\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $stage "BepInEx\plugins\InterplanetaryQoL") | Out-Null
New-Item -ItemType Directory -Force (Join-Path $stage "BepInEx\config") | Out-Null

Copy-Item $dll (Join-Path $stage "BepInEx\plugins\InterplanetaryQoL\")
Copy-Item (Join-Path $root "README.md") $stage
Copy-Item (Join-Path $root "LICENSE") $stage

# Default config: the one BepInEx generated in the game folder (defaults match the code), else none (BepInEx creates it on first run).
$cfg = Join-Path $gameDir "BepInEx\config\pavol.interplanetary.qol.cfg"
if (Test-Path $cfg) { Copy-Item $cfg (Join-Path $stage "BepInEx\config\") }

$zip = Join-Path $root "dist\InterplanetaryQoL-v$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "Release: $zip"
Get-ChildItem $zip | Select-Object Name, Length
