# Helpers shared by the scripts/unity scripts. Dot-source it: . (Join-Path $PSScriptRoot 'UnityCommon.ps1')

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$UnityProject = Join-Path $RepoRoot 'apps\unity'
$EngineSources = Join-Path $RepoRoot 'packages\engine-cs\src'
$EnginePluginDir = Join-Path $UnityProject 'Assets\Plugins\TowerMagnate.Engine'

# The editor is -Editor, then $env:UNITY_EDITOR, then Z:\Apps\6000.6.3f1\Editor\Unity.exe.
# The result is also kept for Invoke-Unity.
function Get-UnityEditor([string]$Editor) {
    if (-not $Editor) { $Editor = $env:UNITY_EDITOR }
    if (-not $Editor) { $Editor = 'Z:\Apps\6000.6.3f1\Editor\Unity.exe' }
    if (-not (Test-Path $Editor)) { throw "Unity editor not found at $Editor. Pass -Editor or set UNITY_EDITOR." }
    $script:UnityEditorPath = $Editor
    return $Editor
}

# Throws when Temp/UnityLockfile exists and a Unity.exe process holds it open.
function Assert-ProjectFree([string]$Project) {
    $lock = Join-Path $Project 'Temp\UnityLockfile'
    if (-not (Test-Path $lock)) { return }
    if (-not (Get-Process -Name 'Unity' -ErrorAction SilentlyContinue)) { return }
    try {
        $stream = [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None')
        $stream.Close()
    }
    catch {
        throw "$Project is open in another Unity instance (Temp\UnityLockfile is held). Close it and run again."
    }
}

# Runs the editor found by Get-UnityEditor with the arguments and -logFile $Log, waits, and returns the exit code.
function Invoke-Unity([string[]]$Arguments, [string]$Log) {
    if (-not $script:UnityEditorPath) { Get-UnityEditor '' | Out-Null }
    $logDir = Split-Path $Log -Parent
    if ($logDir) { New-Item -ItemType Directory -Force $logDir | Out-Null }
    if (Test-Path $Log) { Remove-Item $Log -Force }
    $quoted = @($Arguments + @('-logFile', $Log)) | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }
    $proc = Start-Process -FilePath $script:UnityEditorPath -Wait -PassThru -NoNewWindow -ArgumentList $quoted
    return $proc.ExitCode
}

# SHA-256 (lowercase hex) of packages/engine-cs/src/**/*.cs without bin/ and obj/. Files are taken in ordinal
# order of their path relative to src, with '/' separators; each adds its UTF-8 path, a 0 byte, its bytes and
# a 0 byte. EngineStampCheck.cs computes the same hash.
function Get-EngineSourcesHash {
    $prefix = $EngineSources.TrimEnd('\') + '\'
    $paths = Get-ChildItem -Path $EngineSources -Recurse -File -Filter '*.cs' |
        ForEach-Object { $_.FullName.Substring($prefix.Length).Replace('\', '/') } |
        Where-Object { ($_ -split '/') -notcontains 'bin' -and ($_ -split '/') -notcontains 'obj' }
    $sorted = [string[]]@($paths)
    [Array]::Sort($sorted, [StringComparer]::Ordinal)
    $buffer = New-Object System.IO.MemoryStream
    $zero = [byte[]]@(0)
    foreach ($relative in $sorted) {
        $name = [System.Text.Encoding]::UTF8.GetBytes($relative)
        $buffer.Write($name, 0, $name.Length)
        $buffer.Write($zero, 0, 1)
        $content = [System.IO.File]::ReadAllBytes((Join-Path $EngineSources $relative))
        $buffer.Write($content, 0, $content.Length)
        $buffer.Write($zero, 0, 1)
    }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $digest = $sha.ComputeHash($buffer.ToArray())
    return (($digest | ForEach-Object { $_.ToString('x2') }) -join '')
}
