# Builds the development player, runs a measured session in it and checks the budgets.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/perf.ps1 [-Seconds 300] [-Tower full-15k] [-Speed 5] [-Hour 12]
#        [-Budgets people|full] [-PlayerArgs <string>] [-NoBuild] [-NoSync] [-Editor <path>]
# The build log goes to apps/unity/Logs/build.log, the player log to apps/unity/Logs/perf-player.log and the
# report to apps/unity/Perf/<yyyy-MM-dd-HHmm>.json. The player window opens on the desktop while it runs.
# Prints the report, then one line per budget missed. Exit code 0 only when the report exists and every budget holds.
param(
    [double]$Seconds = 300,
    [string]$Tower = 'full-15k',
    [int]$Speed = 5,
    [double]$Hour = 12,
    [ValidateSet('people', 'full')][string]$Budgets = 'people',
    [string]$PlayerArgs = '',
    [switch]$NoBuild,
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
$player = Join-Path $UnityProject 'Build\Dev\TowerMagnate.exe'
New-Item -ItemType Directory -Force $logs | Out-Null

if (-not $NoBuild) {
    $buildLog = Join-Path $logs 'build.log'
    $arguments = @('-batchmode', '-nographics', '-projectPath', $UnityProject,
        '-executeMethod', 'TowerMagnate.Client.Editor.PlayerBuild.BuildDevelopment', '-quit')
    $code = Invoke-Unity $arguments $buildLog
    Write-Host "Build exit code: $code"
    if ($code -ne 0) {
        if (Test-Path $buildLog) {
            Select-String -Path $buildLog -Pattern 'error CS|PlayerBuild|Exception|Build Finished' | Select-Object -First 20 | ForEach-Object { $_.Line }
        }
        exit 1
    }
}
if (-not (Test-Path $player)) { throw "No player at $player. Run without -NoBuild." }

$perfDir = Join-Path $UnityProject 'Perf'
New-Item -ItemType Directory -Force $perfDir | Out-Null
$report = Join-Path $perfDir ((Get-Date).ToString('yyyy-MM-dd-HHmm') + '.json')
if (Test-Path $report) { Remove-Item $report -Force }
$playerLog = Join-Path $logs 'perf-player.log'
if (Test-Path $playerLog) { Remove-Item $playerLog -Force }

$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$runArgs = @('-tmTower', $Tower, '-tmSpeed', "$Speed", '-tmPerf', $Seconds.ToString($invariant), '-tmPerfOut', "`"$report`"",
    '-tmHour', $Hour.ToString($invariant), '-screen-width', '1920', '-screen-height', '1080', '-screen-fullscreen', '0',
    '-logFile', "`"$playerLog`"")
$argumentLine = ($runArgs -join ' ')
if ($PlayerArgs) { $argumentLine += ' ' + $PlayerArgs }
Write-Host "Running $player $argumentLine"
$proc = Start-Process -FilePath $player -ArgumentList $argumentLine -PassThru
# Loading, the run to the hour and the skip come before the measured seconds.
$limit = [int]($Seconds + 900)
if (-not $proc.WaitForExit($limit * 1000)) {
    $proc.Kill()
    Write-Host "The player did not quit within $limit s; killed it"
    exit 1
}
Write-Host "Player exit code: $($proc.ExitCode)"

if (-not (Test-Path $report)) {
    Write-Host "No report at $report"
    if (Test-Path $playerLog) {
        Select-String -Path $playerLog -Pattern 'Exception|error|PerfRecorder' | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    exit 1
}

Write-Host "Report: $report"
$json = Get-Content -Raw $report
Write-Host $json
$data = $json | ConvertFrom-Json

$misses = @()
function Test-Below([string]$Name, $Value, [double]$Limit) {
    if ($null -eq $Value) { $script:misses += "$Name`: not measured (budget under $Limit)"; return }
    if (-not ([double]$Value -lt $Limit)) { $script:misses += "$Name`: $Value, budget under $Limit" }
}
function Test-AtMost([string]$Name, $Value, [double]$Limit) {
    if ($null -eq $Value) { $script:misses += "$Name`: not measured (budget at most $Limit)"; return }
    if ([double]$Value -gt $Limit) { $script:misses += "$Name`: $Value, budget at most $Limit" }
}

# people: frame p99, main-thread allocation in steady frames, GC frames over 25 ms and the publish median.
Test-Below 'frameMs.p99' $data.frameMs.p99 12
# GC Allocated In Frame counts every thread, the simulation thread too; the budget is the main thread's, read
# as GC.Alloc samples on the main thread (mainGcAllocsPerFrame). Unity allocates on the main thread too, so the
# samples are compared with a window run with every client component off (mainGcAllocsBaseline): no steady frame
# may go over the baseline's maximum, and the mean may not rise by 0.05 or more (a client allocation in one frame
# of 20). Null fields (no baseline) are misses. gcAllocBytesPerFrame is printed above for reference.
Test-AtMost 'mainGcAllocsPerFrame.framesAboveBaseline' $data.mainGcAllocsPerFrame.framesAboveBaseline 0
Test-Below 'mainGcAllocsPerFrame.meanAboveBaseline' $data.mainGcAllocsPerFrame.meanAboveBaseline 0.05
Test-AtMost 'gcFramesOver25Ms' $data.gcFramesOver25Ms 0
Test-Below 'publishMs.p50' $data.publishMs.p50 0.5

if ($Budgets -eq 'full') {
    Test-Below 'mainMs.p99' $data.mainMs.p99 4
    Test-Below 'rebuildFrameMainMs.p99' $data.rebuildFrameMainMs.p99 8
    if ($null -eq $data.gpuMs) { $misses += 'gpuMs.p99: not measured (no GPU timing in the window)' }
    else { Test-Below 'gpuMs.p99' $data.gpuMs.p99 6 }
    Test-Below 'postMs' $data.postMs 1.5
    # The draw-call budget is gated on rendererDrawCalls, the chunk and people draws only: it leaves out URP's
    # own draws (ground, sky, post), so it is a lower bound. drawCalls (the profiler counter, all draws) is null
    # when it read 0, as it does in a player without a connected profiler; that is a miss (not measured), never
    # a pass. The budget is for zoom 1, and the run uses the default zoom.
    Test-Below 'rendererDrawCalls.max' $data.rendererDrawCalls.max 300
    Test-Below 'drawCalls.max' $(if ($null -ne $data.drawCalls) { $data.drawCalls.max } else { $null }) 300
    Test-AtMost 'stepMs.p50' $data.stepMs.p50 5.8
    Test-AtMost 'gcFramesOver16_7MsPerMinute' $data.gcFramesOver16_7MsPerMinute 1
    Test-Below 'loadSeconds' $data.loadSeconds 5
    if ($null -eq $data.save) {
        $misses += 'save: not measured (the probe needs a local-only tower and a run of at least 60 s)'
    }
    else {
        Test-Below 'save.cloneMs' $data.save.cloneMs 10
        Test-Below 'save.gzipMs' $data.save.gzipMs 3000
    }
}

if ($misses.Count -gt 0) {
    foreach ($miss in $misses) { Write-Host "MISS $miss" }
    exit 1
}
Write-Host "Budgets ($Budgets): all met"
exit 0
