# Runs the apps/unity EditMode or PlayMode tests in batch mode and prints the summary and each failure.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/test.ps1 -Platform EditMode|PlayMode [-Filter <regex>] [-NoSync] [-Editor <path>]
# Results go to apps/unity/Logs/<platform>-results.xml and the log to apps/unity/Logs/<platform>.log.
# Exit code 0 only when the results file exists and no test failed.
param(
    [Parameter(Mandatory = $true)][ValidateSet('EditMode', 'PlayMode')][string]$Platform,
    [string]$Filter,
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

$logs = Join-Path $UnityProject 'Logs'
$results = Join-Path $logs "$Platform-results.xml"
$log = Join-Path $logs "$Platform.log"
New-Item -ItemType Directory -Force $logs | Out-Null
if (Test-Path $results) { Remove-Item $results -Force }

$arguments = @('-batchmode')
if ($Platform -eq 'EditMode') { $arguments += '-nographics' }
$arguments += @('-projectPath', $UnityProject, '-runTests', '-testPlatform', $Platform, '-testResults', $results)
if ($Filter) { $arguments += @('-testFilter', $Filter) }

$code = Invoke-Unity $arguments $log
Write-Host "Unity exit code: $code"

if (-not (Test-Path $results)) {
    Write-Host "$Platform`: no results file at $results"
    if (Test-Path $log) {
        Select-String -Path $log -Pattern 'error CS|Exception|Aborting' | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    exit 1
}

[xml]$xml = Get-Content -Raw $results
$run = $xml.'test-run'
Write-Host "$Platform`: $($run.passed) passed, $($run.failed) failed, $($run.skipped) skipped"
foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
    Write-Host "FAILED $($case.fullname)"
    $message = $case.SelectSingleNode('failure/message')
    if ($message) { Write-Host "  $($message.InnerText.Trim())" }
}
if ([int]$run.failed -gt 0) { exit 1 }
exit 0
