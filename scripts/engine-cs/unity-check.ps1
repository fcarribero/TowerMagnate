# Builds the C# engine, copies it and the fixtures into packages/engine-cs/unity-check, and runs
# TraceCheck.Run in Unity batch mode (Mono). Exit code 0 only when every check passes.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/engine-cs/unity-check.ps1 [-Editor <path to Unity.exe>]
param([string]$Editor = $env:UNITY_EDITOR)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$cs = Join-Path $root 'packages\engine-cs'
$project = Join-Path $cs 'unity-check'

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

$log = Join-Path $project 'unity-check.log'
if (Test-Path $log) { Remove-Item $log }
$proc = Start-Process -FilePath $Editor -Wait -PassThru -NoNewWindow -ArgumentList @(
    '-batchmode', '-nographics', '-projectPath', "`"$project`"", '-executeMethod', 'TraceCheck.Run', '-logFile', "`"$log`"")
if (Test-Path $log) {
    Select-String -Path $log -Pattern 'runtime:|detmath|jsnumbers|parsing|parse mismatch|save and load|trace ok|MISMATCH|expected |actual |TraceCheck|error CS' | ForEach-Object { $_.Line }
}
Write-Host "Unity exit code: $($proc.ExitCode)"
$code = $proc.ExitCode
foreach ($needed in @('detmath ok', 'jsnumbers ok', 'parsing ok', 'save and load ok: ten-floor-office', 'trace ok: ten-floor-office', 'save and load ok: vertical-slice', 'trace ok: vertical-slice', 'trace ok: command-tour')) {
    if (-not ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch -Quiet $needed))) {
        Write-Host "Missing from the Unity log: $needed"
        $code = 1
    }
}
exit $code
