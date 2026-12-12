# Brings apps/unity up to date with the repository: the engine DLL and PDB with engine.stamp, the art atlases,
# the music and sound effects, the dev towers and the trace engine variants of the EditMode tests. Every Unity test, screenshot and
# performance script runs it first.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/unity/sync.ps1 [-SkipArt] [-SkipTowers]
param([switch]$SkipArt, [switch]$SkipTowers)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'UnityCommon.ps1')

# Copies the file unless the target already has the same bytes, so Unity does not reimport it for nothing.
function Copy-IfChanged([string]$Source, [string]$TargetDir) {
    $target = Join-Path $TargetDir (Split-Path $Source -Leaf)
    if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq (Get-FileHash $Source).Hash) { return }
    Copy-Item $Source $target -Force
}

# 1. The engine DLL and PDB.
$engineProject = Join-Path $RepoRoot 'packages\engine-cs\src\TowerMagnate.Engine\TowerMagnate.Engine.csproj'
dotnet build $engineProject -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet build of the engine failed' }
$engineOut = Join-Path $RepoRoot 'packages\engine-cs\src\TowerMagnate.Engine\bin\Release\netstandard2.1'
$engineDll = Join-Path $engineOut 'TowerMagnate.Engine.dll'
New-Item -ItemType Directory -Force $EnginePluginDir | Out-Null
Copy-IfChanged $engineDll $EnginePluginDir
Copy-IfChanged (Join-Path $engineOut 'TowerMagnate.Engine.pdb') $EnginePluginDir
Write-Host 'sync: engine DLL'

# 2. engine.stamp: the commit and the hash of the engine sources the DLL was built from.
$commit = (git -C $RepoRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'git rev-parse HEAD failed' }
$stamp = "commit=$commit`nsources=$(Get-EngineSourcesHash)`n"
[System.IO.File]::WriteAllText((Join-Path $EnginePluginDir 'engine.stamp'), $stamp, (New-Object System.Text.UTF8Encoding($false)))
Write-Host 'sync: engine.stamp'

$streaming = Join-Path $UnityProject 'Assets\StreamingAssets'

# 3. The art atlases.
if (-not $SkipArt) {
    Push-Location $RepoRoot
    try { pnpm art:build } finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw 'pnpm art:build failed' }
    $art = Join-Path $streaming 'Art'
    New-Item -ItemType Directory -Force $art | Out-Null
    Get-ChildItem (Join-Path $RepoRoot 'assets\atlases') -File | Where-Object { $_.Extension -in '.png', '.json' } |
        ForEach-Object { Copy-IfChanged $_.FullName $art }
    Write-Host 'sync: art'
}

# 3b. The music (mp3), the sound effects (ogg) with their manifests, and the rain loop and the thunder claps (ogg), as Resources the Unity client loads by name.
$audio = Join-Path $UnityProject 'Assets\TowerMagnate\Audio\Resources'
foreach ($set in @(@('music', 'Music', '.mp3'), @('sfx', 'Sfx', '.ogg'), @('ambience', 'Ambience', '.ogg'), @('ambience\thunder', 'Ambience\Thunder', '.ogg'))) {
    $target = Join-Path $audio $set[1]
    New-Item -ItemType Directory -Force $target | Out-Null
    Get-ChildItem (Join-Path $RepoRoot "assets\$($set[0])") -File |
        Where-Object { $_.Extension -eq $set[2] -or $_.Name -eq 'manifest.json' } |
        ForEach-Object { Copy-IfChanged $_.FullName $target }
}
Write-Host 'sync: audio'

# 4. The dev towers: the seven state fixtures and the 15,000-person tower.
if (-not $SkipTowers) {
    $towers = Join-Path $streaming 'DevTowers'
    New-Item -ItemType Directory -Force $towers | Out-Null
    $states = Join-Path $RepoRoot 'packages\engine-cs\fixtures\states'
    foreach ($name in 'hundred-floor', 'vertical-slice', 'ten-floor-office', 'every-unit', 'event-showcase', 'vip-wedding', 'bomb-search') {
        Copy-IfChanged (Join-Path $states "state-$name.json") $towers
    }
    $full = Join-Path $towers 'full-15k.tmsave'
    if (-not (Test-Path $full) -or (Get-Item $full).LastWriteTimeUtc -lt (Get-Item $engineDll).LastWriteTimeUtc) {
        dotnet run -c Release --project (Join-Path $RepoRoot 'packages\engine-cs\bench\TowerMagnate.Engine.Bench') -- --write-full-tower $full
        if ($LASTEXITCODE -ne 0) { throw 'bench --write-full-tower failed' }
    }
    Write-Host 'sync: dev towers'
}

# 5. The trace engine variants for HostDeterminismTests. unity-check/Assets/Runtime/ stays their one home;
# the copy in Generated/ is ignored by git.
$generated = Join-Path $UnityProject 'Assets\TowerMagnate\Tests\EditMode\Generated'
New-Item -ItemType Directory -Force $generated | Out-Null
Copy-IfChanged (Join-Path $RepoRoot 'packages\engine-cs\unity-check\Assets\Runtime\TraceEngines.cs') $generated
Write-Host 'sync: trace engines'
