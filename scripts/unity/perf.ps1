# Builds the development player, runs measured sessions in it and checks the budgets.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/perf.ps1 [-Seconds 300] [-Tower full-15k] [-Speed 5] [-Hour 12]
#        [-Budgets people|full] [-Pass all|noon|night-rain|zoom|post-off] [-PlayerArgs <string>] [-NoBuild] [-NoSync] [-Editor <path>]
# The build log goes to apps/unity/Logs/build.log, the player log to apps/unity/Logs/perf-player.log and the
# reports to apps/unity/Perf/. The player window opens on the desktop while it runs.
#
# -Budgets people: one run of -Seconds at -Hour with -PlayerArgs, report <yyyy-MM-dd-HHmm>.json, and the frame,
# allocation, GC and publish budgets.
# -Budgets full: four passes, each its own player run, and every budget of the client spec:
#   noon        -Seconds (300) at 12:00, sunny by the tower's weather          <date>-noon.json
#   night-rain  -Seconds (300) at 22:00 with -tmConsole "weather rain"          <date>-night-rain.json
#   zoom        30 s at 12:00 with -tmConsole "zoom 1", for the draw calls      <date>-zoom1.json
#   post-off    60 s, the night pass with "post off" added                      <date>-night-rain-post-off.json
# The post-off pass writes postMs (night gpuMs.p50 minus its own gpuMs.p50) into the night JSON. -Pass runs one
# pass alone; post-off alone then pairs with the newest *-night-rain.json. -PlayerArgs is added to every pass.
# Prints each report, then one line per budget missed. Exit code 0 only when every report exists and every budget holds.
param(
    [double]$Seconds = 300,
    [string]$Tower = 'full-15k',
    [int]$Speed = 5,
    [double]$Hour = 12,
    [ValidateSet('people', 'full')][string]$Budgets = 'people',
    [ValidateSet('all', 'noon', 'night-rain', 'zoom', 'post-off')][string]$Pass = 'all',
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
$stamp = (Get-Date).ToString('yyyy-MM-dd-HHmm')
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$script:misses = @()

# Runs the player once and returns the parsed report, or $null (a miss is noted) when none was written.
function Invoke-PerfRun([string]$Name, [string]$Report, [double]$RunSeconds, [double]$RunHour, [string]$ExtraArgs) {
    if (Test-Path $Report) { Remove-Item $Report -Force }
    $playerLog = Join-Path $logs 'perf-player.log'
    if (Test-Path $playerLog) { Remove-Item $playerLog -Force }
    $runArgs = @('-tmTower', $Tower, '-tmSpeed', "$Speed", '-tmPerf', $RunSeconds.ToString($invariant), '-tmPerfOut', "`"$Report`"",
        '-tmHour', $RunHour.ToString($invariant), '-screen-width', '1920', '-screen-height', '1080', '-screen-fullscreen', '0',
        '-logFile', "`"$playerLog`"")
    $argumentLine = ($runArgs -join ' ')
    if ($ExtraArgs) { $argumentLine += ' ' + $ExtraArgs }
    Write-Host "[$Name] Running $player $argumentLine"
    $proc = Start-Process -FilePath $player -ArgumentList $argumentLine -PassThru
    # Loading, the run to the hour, the GPU and baseline windows and the skip come before the measured seconds.
    $limit = [int]($RunSeconds + 900)
    if (-not $proc.WaitForExit($limit * 1000)) {
        $proc.Kill()
        $script:misses += "$Name`: the player did not quit within $limit s; killed it"
        return $null
    }
    Write-Host "[$Name] Player exit code: $($proc.ExitCode)"
    if (-not (Test-Path $Report)) {
        $script:misses += "$Name`: no report at $Report"
        if (Test-Path $playerLog) {
            Select-String -Path $playerLog -Pattern 'Exception|error|PerfRecorder' | Select-Object -First 20 | ForEach-Object { $_.Line }
        }
        return $null
    }
    # Keep each pass's player log next to the others.
    Copy-Item $playerLog (Join-Path $logs "perf-player-$Name.log") -Force
    Write-Host "[$Name] Report: $Report"
    $json = Get-Content -Raw $Report
    Write-Host $json
    return ($json | ConvertFrom-Json)
}

function Test-Below([string]$Name, $Value, [double]$Limit) {
    if ($null -eq $Value) { $script:misses += "$Name`: not measured (budget under $Limit)"; return }
    if (-not ([double]$Value -lt $Limit)) { $script:misses += "$Name`: $Value, budget under $Limit" }
}
function Test-AtMost([string]$Name, $Value, [double]$Limit) {
    if ($null -eq $Value) { $script:misses += "$Name`: not measured (budget at most $Limit)"; return }
    if ([double]$Value -gt $Limit) { $script:misses += "$Name`: $Value, budget at most $Limit" }
}

# people: main-thread allocation in steady frames, GC frames over 25 ms and the publish median.
function Test-PeopleBudgets([string]$Prefix, $Data) {
    # GC Allocated In Frame counts every thread, the simulation thread too; the budget is the main thread's, read
    # as GC.Alloc samples on the main thread (mainGcAllocsPerFrame). Unity allocates on the main thread too, so the
    # samples are compared with a window run with every client component off (mainGcAllocsBaseline): no steady frame
    # may go over the baseline's maximum, and the mean may not rise by 0.05 or more (a client allocation in one frame
    # of 20). Null fields (no baseline) are misses. gcAllocBytesPerFrame is printed above for reference.
    Test-AtMost "$Prefix mainGcAllocsPerFrame.framesAboveBaseline" $Data.mainGcAllocsPerFrame.framesAboveBaseline 0
    Test-Below "$Prefix mainGcAllocsPerFrame.meanAboveBaseline" $Data.mainGcAllocsPerFrame.meanAboveBaseline 0.05
    Test-AtMost "$Prefix gcFramesOver25Ms" $Data.gcFramesOver25Ms 0
    Test-Below "$Prefix publishMs.p50" $Data.publishMs.p50 0.5
}

# The 300 s passes: every budget but the draw calls (zoom pass) and postMs (post-off pass).
function Test-LongPassBudgets([string]$Prefix, $Data) {
    # With VSync on, frameMs (the time between frames) cannot go under the 16.7 ms interval, so the frame budget is
    # read from frameWorkMs, the CPU work of the frame (the larger of the main and render threads' frame times).
    # A frame stalled by a collection still counts through gcFramesOver25Ms and gcFramesOver16_7MsPerMinute.
    # frameMs.p99 under 17.5 ms catches what the CPU work leaves out: a frame dropped because the GPU or the
    # present was late shows up as about 33 ms between frames.
    Test-Below "$Prefix frameWorkMs.p99" $Data.frameWorkMs.p99 12
    Test-Below "$Prefix frameMs.p99" $Data.frameMs.p99 17.5
    Test-PeopleBudgets $Prefix $Data
    Test-Below "$Prefix mainMs.p99" $Data.mainMs.p99 4
    Test-Below "$Prefix rebuildFrameMainMs.p99" $Data.rebuildFrameMainMs.p99 8
    if ($null -eq $Data.gpuMs) { $script:misses += "$Prefix gpuMs.p99: not measured (no GPU timing in the window)" }
    else { Test-Below "$Prefix gpuMs.p99" $Data.gpuMs.p99 6 }
    Test-AtMost "$Prefix stepMs.p50" $Data.stepMs.p50 5.8
    Test-AtMost "$Prefix gcFramesOver16_7MsPerMinute" $Data.gcFramesOver16_7MsPerMinute 1
    Test-Below "$Prefix loadSeconds" $Data.loadSeconds 5
    if ($null -eq $Data.save) {
        $script:misses += "$Prefix save: not measured (the probe needs a local-only tower and a run of at least 60 s)"
    }
    else {
        Test-Below "$Prefix save.cloneMs" $Data.save.cloneMs 10
        Test-Below "$Prefix save.gzipMs" $Data.save.gzipMs 3000
        Test-Below "$Prefix save.maxFrameMsDuringSave" $Data.save.maxFrameMsDuringSave 25
    }
}

if ($Budgets -eq 'people') {
    $report = Join-Path $perfDir ($stamp + '.json')
    $data = Invoke-PerfRun 'people' $report $Seconds $Hour $PlayerArgs
    if ($null -ne $data) {
        Test-Below 'frameWorkMs.p99' $data.frameWorkMs.p99 12
        Test-Below 'frameMs.p99' $data.frameMs.p99 17.5
        Test-PeopleBudgets '' $data
    }
}
else {
    $extra = if ($PlayerArgs) { ' ' + $PlayerArgs } else { '' }
    $nightPath = Join-Path $perfDir ($stamp + '-night-rain.json')
    $night = $null
    if ($Pass -eq 'all' -or $Pass -eq 'noon') {
        $noon = Invoke-PerfRun 'noon' (Join-Path $perfDir ($stamp + '-noon.json')) $Seconds 12 $PlayerArgs
        if ($null -ne $noon) { Test-LongPassBudgets 'noon' $noon }
    }
    if ($Pass -eq 'all' -or $Pass -eq 'night-rain') {
        $night = Invoke-PerfRun 'night-rain' $nightPath $Seconds 22 ('-tmConsole "weather rain"' + $extra)
        if ($null -ne $night) { Test-LongPassBudgets 'night-rain' $night }
    }
    if ($Pass -eq 'all' -or $Pass -eq 'zoom') {
        # A player has no Render profiler counters (drawCalls is null), so the budget is read from rendererDrawCalls:
        # every draw the client's renderers issue (chunks, people, cars, effects, sky, city, rain). It leaves out
        # URP's own fixed passes (the ground's two meshes and the post-processing blits), which do not grow with the tower.
        $zoom = Invoke-PerfRun 'zoom' (Join-Path $perfDir ($stamp + '-zoom1.json')) 30 12 ('-tmConsole "zoom 1"' + $extra)
        if ($null -ne $zoom) {
            Test-Below 'zoom rendererDrawCalls.max' $zoom.rendererDrawCalls.max 300
        }
    }
    if ($Pass -eq 'all' -or $Pass -eq 'post-off') {
        if ($Pass -eq 'post-off') {
            $newest = Get-ChildItem -Path $perfDir -Filter '*-night-rain.json' | Sort-Object Name -Descending | Select-Object -First 1
            if ($null -ne $newest) {
                $nightPath = $newest.FullName
                $night = Get-Content -Raw $nightPath | ConvertFrom-Json
            }
        }
        $off = Invoke-PerfRun 'post-off' (Join-Path $perfDir ($stamp + '-night-rain-post-off.json')) 60 22 ('-tmConsole "weather rain;post off"' + $extra)
        if ($null -eq $night -or $null -eq $night.gpuMs -or $null -eq $off -or $null -eq $off.gpuMs) {
            $script:misses += 'postMs: not measured (needs the night-rain and post-off reports with GPU timings)'
        }
        else {
            $postMs = [Math]::Round([double]$night.gpuMs.p50 - [double]$off.gpuMs.p50, 4)
            $postP99Ms = [Math]::Round([double]$night.gpuMs.p99 - [double]$off.gpuMs.p99, 4)
            $night.postMs = $postMs
            $night | Add-Member -NotePropertyName 'postP99Ms' -NotePropertyValue $postP99Ms -Force
            $night | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 $nightPath
            Write-Host "postMs (night gpuMs.p50 $($night.gpuMs.p50) - post off $($off.gpuMs.p50)): $postMs; p99 difference $postP99Ms; written to $nightPath"
            Test-Below 'night-rain postMs' $postMs 1.5
        }
    }
}

if ($script:misses.Count -gt 0) {
    foreach ($miss in $script:misses) { Write-Host "MISS $miss" }
    exit 1
}
Write-Host "Budgets ($Budgets, $Pass): all met"
exit 0
