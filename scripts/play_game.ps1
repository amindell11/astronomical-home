<#
.SYNOPSIS
    Build this worktree's Windows game player with build_game_player.ps1, then launch it.

.DESCRIPTION
    Run the copy inside the worktree you want to play:

        powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/play_game.ps1

    A Unity editor open on the same project holds the build until -WaitSeconds runs out,
    so close it first. The launched game runs detached; the script returns once it starts.

    EXIT CODES
      0  built and launched.
      1  the build failed (its stderr names the log) or the build folder held no game exe.

.PARAMETER WaitSeconds
    Forwarded to build_game_player.ps1. Default 300.

.PARAMETER BuildLabel
    Forwarded to build_game_player.ps1.

.PARAMETER Playtest
    Forwarded to build_game_player.ps1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/play_game.ps1 -Playtest
#>
param(
    [int]$WaitSeconds = 300,
    [string]$BuildLabel,
    [switch]$Playtest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$buildArgs = @("-WaitSeconds", "$WaitSeconds")
if ($PSBoundParameters.ContainsKey("BuildLabel")) { $buildArgs += @("-BuildLabel", $BuildLabel) }
if ($Playtest) { $buildArgs += "-Playtest" }

$stdout = @(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "build_game_player.ps1") @buildArgs)
if ($LASTEXITCODE -ne 0) { exit 1 }

$buildDir = ($stdout[-1] | ConvertFrom-Json).buildDir
$exe = @(Get-ChildItem -LiteralPath $buildDir -Filter *.exe | Where-Object { $_.Name -ne "UnityCrashHandler64.exe" })
if ($exe.Count -ne 1) {
    [Console]::Error.WriteLine("Expected one game exe in $buildDir, found $($exe.Count).")
    exit 1
}

Start-Process -FilePath $exe[0].FullName -WorkingDirectory $buildDir
