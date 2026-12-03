# Builds the C# engine, copies it and the fixtures into packages/engine-cs/unity-check, and runs
# TraceCheck.Run in Unity batch mode (Mono). Exit code 0 only when every check passes.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/engine-cs/unity-check.ps1 [-Editor <path to Unity.exe>] [-Timing | -Player | -Stripping]
#   -Timing  writes the 15,000-person tower with the bench, then runs MonoTiming.Run in the editor.
#   -Player  builds the Windows x64 Mono development player and runs the checks and the timing in it.
#   -Stripping  builds the Mono development player with High managed stripping twice, without and with Assets/link.xml,
#            runs each, and passes when the run with link.xml prints the checks and 'bigint ok'. The run without is only reported.
# The editor is -Editor, then $env:UNITY_EDITOR, then Z:\Apps\6000.6.3f1\Editor\Unity.exe, then the unity CLI list.
param([string]$Editor = $env:UNITY_EDITOR, [switch]$Timing, [switch]$Player, [switch]$Stripping)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$cs = Join-Path $root 'packages\engine-cs'
$project = Join-Path $cs 'unity-check'

$zEditor = 'Z:\Apps\6000.6.3f1\Editor\Unity.exe'
if (-not $Editor -and (Test-Path $zEditor)) { $Editor = $zEditor }
if (-not $Editor) {
    # Newest installed Unity 6 editor known to the unity CLI.
    $line = unity editors list | Select-String -Pattern '^(6\d{3}\.\S+)\s.*?\s([A-Za-z]:\\\S*Unity\.exe)' | Select-Object -Last 1
    if (-not $line) { throw 'No installed Unity 6 editor found. Pass -Editor or set UNITY_EDITOR.' }
    $Editor = $line.Matches[0].Groups[2].Value
}
Write-Host "Editor: $Editor"

dotnet build (Join-Path $cs 'src\TowerMagnate.Engine\TowerMagnate.Engine.csproj') -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }

$engineDir = Join-Path $project 'Assets\Engine'
New-Item -ItemType Directory -Force $engineDir | Out-Null
Copy-Item (Join-Path $cs 'src\TowerMagnate.Engine\bin\Release\netstandard2.1\TowerMagnate.Engine.dll') $engineDir -Force

$fix = Join-Path $project 'Fixtures'
New-Item -ItemType Directory -Force (Join-Path $fix 'traces') | Out-Null
Copy-Item (Join-Path $cs 'fixtures\det-math.json'), (Join-Path $cs 'fixtures\js-numbers.json') $fix -Force
Copy-Item (Join-Path $cs 'fixtures\traces\ten-floor-office.json'), (Join-Path $cs 'fixtures\traces\vertical-slice.json'), (Join-Path $cs 'fixtures\traces\command-tour.json') (Join-Path $fix 'traces') -Force

$timingKeys = @('timing: runtime', 'timing: fromGzip', 'timing: toGzip', 'timing: step median', 'timing: save gc collections')

function Test-LogKeys([string]$LogPath, [string[]]$Keys) {
    $ok = $true
    foreach ($needed in $Keys) {
        if (-not ((Test-Path $LogPath) -and (Select-String -Path $LogPath -SimpleMatch -Quiet $needed))) {
            Write-Host "Missing from the log: $needed"
            $ok = $false
        }
    }
    return $ok
}

function Invoke-Unity([string[]]$UnityArgs, [string]$LogPath) {
    if (Test-Path $LogPath) { Remove-Item $LogPath }
    $all = @('-batchmode', '-nographics', '-projectPath', "`"$project`"") + $UnityArgs + @('-logFile', "`"$LogPath`"")
    $proc = Start-Process -FilePath $Editor -Wait -PassThru -NoNewWindow -ArgumentList $all
    return $proc.ExitCode
}

function Write-FullTower {
    dotnet run -c Release --project (Join-Path $cs 'bench\TowerMagnate.Engine.Bench') -- --write-full-tower (Join-Path $fix 'full-15k.tmsave')
    if ($LASTEXITCODE -ne 0) { throw 'bench --write-full-tower failed' }
}

if ($Timing) {
    Write-FullTower
    $log = Join-Path $project 'unity-check.log'
    $code = Invoke-Unity @('-executeMethod', 'MonoTiming.Run') $log
    if (Test-Path $log) { Select-String -Path $log -Pattern '^timing:|MonoTiming|error CS' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line } }
    Write-Host "Unity exit code: $code"
    if (-not (Test-LogKeys $log $timingKeys)) { $code = 1 }
    exit $code
}

if ($Stripping) {
    Write-FullTower
    $linkXml = Join-Path $project 'Assets\link.xml'
    $linkMeta = "$linkXml.meta"
    $aside = Join-Path $project 'link.xml.aside'
    $asideMeta = Join-Path $project 'link.xml.meta.aside'
    $exe = Join-Path $project 'Build\MonoStripped\UnityCheck.exe'
    $stripKeys = @('TraceCheck: all checks passed', 'bigint ok')
    function Invoke-StrippedRun([string]$Label) {
        $buildLog = Join-Path $project "unity-check-stripped-build-$Label.log"
        $buildCode = Invoke-Unity @('-executeMethod', 'PlayerCheck.BuildStripped', '-quit') $buildLog
        Write-Host "[$Label] Unity build exit code: $buildCode"
        if (Test-Path $buildLog) { Select-String -Path $buildLog -Pattern 'PlayerCheck|error CS|Build Finished|Build failed|UnityLinker|Exception' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line } | Out-Host }
        if ($buildCode -ne 0) { return $false }
        $log = Join-Path $project "unity-check-stripped-player-$Label.log"
        if (Test-Path $log) { Remove-Item $log }
        $proc = Start-Process -FilePath $exe -Wait -PassThru -NoNewWindow -ArgumentList @('-batchmode', '-nographics', '-logFile', "`"$log`"", '-checkFixtures', "`"$fix`"")
        if (Test-Path $log) { Select-String -Path $log -Pattern 'runtime:|TraceCheck|bigint|MISMATCH|Exception|NotSupported|MissingMethod|TypeLoad' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line } | Out-Host }
        Write-Host "[$Label] Player exit code: $($proc.ExitCode)"
        $keysOk = Test-LogKeys $log $stripKeys
        return ($keysOk -and $proc.ExitCode -eq 0)
    }
    try {
        Write-Host '--- High stripping without link.xml ---'
        Move-Item $linkXml $aside -Force
        Move-Item $linkMeta $asideMeta -Force -ErrorAction SilentlyContinue
        $without = Invoke-StrippedRun 'without-link-xml'
    }
    finally {
        if (Test-Path $aside) { Move-Item $aside $linkXml -Force }
        if (Test-Path $asideMeta) { Move-Item $asideMeta $linkMeta -Force }
    }
    Write-Host '--- High stripping with link.xml ---'
    $with = Invoke-StrippedRun 'with-link-xml'
    Write-Host ("Without link.xml: " + $(if ($without) { 'passed' } else { 'failed' }))
    Write-Host ("With link.xml: " + $(if ($with) { 'passed' } else { 'failed' }))
    exit $(if ($with) { 0 } else { 1 })
}

if ($Player) {
    Write-FullTower
    $buildLog = Join-Path $project 'unity-check-build.log'
    $buildCode = Invoke-Unity @('-executeMethod', 'PlayerCheck.Build', '-quit') $buildLog
    Write-Host "Unity build exit code: $buildCode"
    if (Test-Path $buildLog) { Select-String -Path $buildLog -Pattern 'PlayerCheck|error CS|Build Finished|Build failed' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line } }
    if ($buildCode -ne 0) { exit 1 }
    $exe = Join-Path $project 'Build\Mono\UnityCheck.exe'
    $log = Join-Path $project 'unity-check-player.log'
    if (Test-Path $log) { Remove-Item $log }
    $proc = Start-Process -FilePath $exe -Wait -PassThru -NoNewWindow -ArgumentList @('-batchmode', '-nographics', '-logFile', "`"$log`"", '-checkFixtures', "`"$fix`"")
    if (Test-Path $log) { Select-String -Path $log -Pattern 'runtime:|TraceCheck|^timing:|MISMATCH|Exception' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line } }
    Write-Host "Player exit code: $($proc.ExitCode)"
    $code = $proc.ExitCode
    if (-not (Test-LogKeys $log (@('TraceCheck: all checks passed') + $timingKeys))) { $code = 1 }
    exit $code
}

$log = Join-Path $project 'unity-check.log'
$code = Invoke-Unity @('-executeMethod', 'TraceCheck.Run') $log
if (Test-Path $log) {
    Select-String -Path $log -Pattern 'runtime:|detmath|jsnumbers|parsing|bigint|parse mismatch|save and load|trace ok|MISMATCH|expected |actual |TraceCheck|error CS' | Where-Object { $_.Line -notmatch '^\S+:\S+ \(|^\(Filename:' } | ForEach-Object { $_.Line }
}
Write-Host "Unity exit code: $code"
foreach ($needed in @('detmath ok', 'jsnumbers ok', 'parsing ok', 'bigint ok', 'save and load ok: ten-floor-office', 'trace ok: ten-floor-office', 'save and load ok: vertical-slice', 'trace ok: vertical-slice', 'trace ok: command-tour')) {
    if (-not ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch -Quiet $needed))) {
        Write-Host "Missing from the Unity log: $needed"
        $code = 1
    }
}
exit $code
