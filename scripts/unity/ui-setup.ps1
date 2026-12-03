# Makes the UI font assets under apps/unity/Assets/TowerMagnate/Ui/Fonts with UiSetup.Run in batch mode.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/ui-setup.ps1 [-Editor <path>]
# The log goes to apps/unity/Logs/ui-setup.log. Exit code 0 only when Unity exits with 0.
param([string]$Editor)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'UnityCommon.ps1')

Get-UnityEditor $Editor | Out-Null
Assert-ProjectFree $UnityProject

$log = Join-Path $UnityProject 'Logs\ui-setup.log'
$arguments = @('-batchmode', '-nographics', '-projectPath', $UnityProject,
    '-executeMethod', 'TowerMagnate.Client.Editor.UiSetup.Run', '-quit')
$code = Invoke-Unity $arguments $log
Write-Host "Unity exit code: $code"
if ($code -ne 0) {
    if (Test-Path $log) {
        Select-String -Path $log -Pattern 'error CS|Exception|UiSetup' | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    exit 1
}
if (Test-Path $log) { Select-String -Path $log -Pattern 'UiSetup:' | ForEach-Object { $_.Line } }
exit 0
