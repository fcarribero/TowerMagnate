# Builds the Windows Mono player: release by default, development with -Development.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/build.ps1 [-Development] [-NoSync] [-Editor <path>]
# Runs sync.ps1 (unless -NoSync), then PlayerBuild.BuildRelease (apps/unity/Build/Release) or
# PlayerBuild.BuildDevelopment (apps/unity/Build/Dev). The build log goes to apps/unity/Logs/build.log.
# Prints the player's path and the size of its folder. Exit code 0 only when the build succeeded.
param(
    [switch]$Development,
    [switch]$NoSync,
    [string]$Editor
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'UnityCommon.ps1')

if (-not (Test-Path (Join-Path $UnityProject 'ProjectSettings'))) { throw 'apps/unity has no ProjectSettings' }
Get-UnityEditor $Editor | Out-Null
Assert-ProjectFree $UnityProject

if ($NoSync) {
    # Unity deletes the DLL's committed .meta when it starts without the DLL.
    if (-not (Test-Path (Join-Path $EnginePluginDir 'TowerMagnate.Engine.dll'))) {
        throw 'apps/unity/Assets/Plugins/TowerMagnate.Engine/TowerMagnate.Engine.dll is missing: run scripts/unity/sync.ps1 first'
    }
}
else {
    & (Join-Path $PSScriptRoot 'sync.ps1')
}

$method = if ($Development) { 'BuildDevelopment' } else { 'BuildRelease' }
$folder = if ($Development) { 'Dev' } else { 'Release' }
$output = Join-Path $UnityProject "Build\$folder"
$player = Join-Path $output 'TowerMagnate.exe'
$buildLog = Join-Path $UnityProject 'Logs\build.log'
$arguments = @('-batchmode', '-nographics', '-projectPath', $UnityProject,
    '-executeMethod', "TowerMagnate.Client.Editor.PlayerBuild.$method", '-quit')
$code = Invoke-Unity $arguments $buildLog
Write-Host "Build exit code: $code"
if ($code -ne 0 -or -not (Test-Path $player)) {
    if (Test-Path $buildLog) {
        Select-String -Path $buildLog -Pattern 'error CS|PlayerBuild|Exception|Build Finished' | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    exit 1
}
$bytes = (Get-ChildItem -Path $output -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("Player: {0}" -f $player)
Write-Host ("Size: {0:N1} MB ({1:N0} bytes in {2})" -f ($bytes / 1MB), $bytes, $output)
exit 0
