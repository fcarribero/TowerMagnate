# Renders the screenshot plan (apps/unity/Assets/TowerMagnate/Dev/shots.json) in a batch-mode editor with the GPU,
# through the explicit PlayMode test ShotsTests.RendersTheShotPlan, and checks that every expected PNG was written.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/shots.ps1 [-Only <name prefix>] [-NoSync] [-Editor <path>]
# PNGs go to apps/unity/Shots/<name>.png (a sequence writes <name>-01.png and on). Prints one line per PNG:
# "shot <name>: <width>x<height> <bytes>". Exit code 0 only when the test passed and every PNG is new.
param(
    [string]$Only,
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

# The PNG names the plan should produce, in plan order.
$plan = Get-Content -Raw (Join-Path $UnityProject 'Assets\TowerMagnate\Dev\shots.json') | ConvertFrom-Json
$expected = @()
foreach ($shot in $plan.shots) {
    if ($Only -and -not $shot.name.StartsWith($Only, [StringComparison]::Ordinal)) { continue }
    if ($null -ne $shot.sequence) {
        for ($index = 1; $index -le [int]$shot.sequence.count; $index++) { $expected += ('{0}-{1:00}' -f $shot.name, $index) }
    }
    else {
        $expected += $shot.name
    }
}
if ($expected.Count -eq 0) { throw "No shot in shots.json starts with '$Only'" }

$logs = Join-Path $UnityProject 'Logs'
$results = Join-Path $logs 'shots-results.xml'
$log = Join-Path $logs 'shots.log'
$shots = Join-Path $UnityProject 'Shots'
New-Item -ItemType Directory -Force $logs | Out-Null
if (Test-Path $results) { Remove-Item $results -Force }

$env:TM_SHOTS_ONLY = $Only
$started = Get-Date
$arguments = @('-batchmode', '-projectPath', $UnityProject, '-runTests', '-testPlatform', 'PlayMode', '-testFilter', 'Shots',
    '-testResults', $results, '-tmNoOverlay')
$code = Invoke-Unity $arguments $log
Write-Host "Unity exit code: $code"

$failed = $false
if (-not (Test-Path $results)) {
    Write-Host "Shots: no results file at $results"
    if (Test-Path $log) {
        Select-String -Path $log -Pattern 'error CS|Exception|Aborting' | Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    $failed = $true
}
else {
    [xml]$xml = Get-Content -Raw $results
    $run = $xml.'test-run'
    if ([int]$run.total -eq 0) {
        Write-Host 'Shots: the filter matched no test'
        $failed = $true
    }
    foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
        Write-Host "FAILED $($case.fullname)"
        $message = $case.SelectSingleNode('failure/message')
        if ($message) { Write-Host "  $($message.InnerText.Trim())" }
        $failed = $true
    }
}

foreach ($name in $expected) {
    $path = Join-Path $shots "$name.png"
    if (-not (Test-Path $path)) {
        Write-Host "shot $name`: missing"
        $failed = $true
        continue
    }
    $file = Get-Item $path
    if ($file.LastWriteTime -lt $started) {
        Write-Host "shot $name`: not written by this run"
        $failed = $true
        continue
    }
    # PNG width and height are big-endian at bytes 16 and 20 (the IHDR chunk).
    $stream = [System.IO.File]::OpenRead($path)
    try {
        $header = New-Object byte[] 24
        [void]$stream.Read($header, 0, 24)
    }
    finally {
        $stream.Close()
    }
    $width = ([int]$header[16] -shl 24) -bor ([int]$header[17] -shl 16) -bor ([int]$header[18] -shl 8) -bor [int]$header[19]
    $height = ([int]$header[20] -shl 24) -bor ([int]$header[21] -shl 16) -bor ([int]$header[22] -shl 8) -bor [int]$header[23]
    Write-Host "shot $name`: ${width}x$height $($file.Length)"
}

if ($failed) { exit 1 }
exit 0
