<#
.SYNOPSIS
    RunBatch child for build_game_player.ps1. Not a front door.

.DESCRIPTION
    Takes the config path that build_game_player.ps1 writes. The JSON object has
    projectPath, buildDir, and logPath, plus buildLabel when the front door was
    given -BuildLabel, playtest when it was given -Playtest, and liveUpdate when it
    was given -LiveUpdate. buildLabel is forwarded to Unity as -gameBuildLabel,
    playtest as -gamePlaytest and liveUpdate as -gameLiveUpdate, beside -gameBuildDir.
    When the config includes an evidence object, -gameEvidenceConfig gives Unity
    the config path to read the evidence setup.

    Runs Game.GamePlayerBuild.Build in one Unity batch boot, then exits with Unity's exit code.

    A missing ConfigPath or a missing Unity executable throws, which exits 1.

.PARAMETER ConfigPath
    Path to the JSON config build_game_player.ps1 writes.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player_batch.ps1 -ConfigPath <worktree>/build/game-build.json
#>
param(
    [string]$ConfigPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($ConfigPath)) { throw "ConfigPath is required." }

. (Join-Path $PSScriptRoot "lib/unity_editor.ps1")

$config = Get-Content -LiteralPath $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
$unity = Resolve-UnityEditorPath -ProjectPath $config.projectPath
if (-not (Test-Path -LiteralPath $unity -PathType Leaf)) { throw "Unity executable not found: $unity" }

$arguments = @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-projectPath", ('"{0}"' -f $config.projectPath),
    "-executeMethod", "Game.GamePlayerBuild.Build",
    "-gameBuildDir", ('"{0}"' -f $config.buildDir),
    "-logFile", ('"{0}"' -f $config.logPath)
)
if ($null -ne $config.PSObject.Properties["buildLabel"]) {
    # Quoted so a space or an empty label arrives whole and the stamp refuses it.
    $arguments += @("-gameBuildLabel", ('"{0}"' -f $config.buildLabel))
}
if ($null -ne $config.PSObject.Properties["playtest"] -and $config.playtest) {
    $arguments += "-gamePlaytest"
}
if ($null -ne $config.PSObject.Properties["liveUpdate"] -and $config.liveUpdate) {
    $arguments += "-gameLiveUpdate"
}
if ($null -ne $config.PSObject.Properties["evidence"]) {
    $arguments += @("-gameEvidenceConfig", ('"{0}"' -f $ConfigPath))
}
$process = Start-Process -FilePath $unity -ArgumentList $arguments -NoNewWindow -PassThru
[void]$process.Handle
$process.WaitForExit()
exit $process.ExitCode
