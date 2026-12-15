<#
.SYNOPSIS
    Build this worktree's Windows game player through one coordinated Unity batch boot.

.DESCRIPTION
    Run the copy inside the worktree. That copy builds that worktree:

        powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1

    Runs Game.GamePlayerBuild.Build as one unity_access RunBatch, leased per call.
    The player comes from the project-wide settings (Build Settings scenes and PlayerSettings).
    An active custom build profile (such as Main) is switched to the platform profile first, and
    the worktree's Library keeps that switch: the profile's player-settings copy would replace those settings.

    OUTPUT
      <worktree>/build/game/           Player folder. Emptied first, so a renamed product leaves
                                       no stale exe. The exe is PlayerSettings.productName + ".exe".
      <worktree>/build/game-build.log  Unity log.
      <worktree>/build/game-build.json Config for the RunBatch child, UTF-8 without BOM, with
                                       projectPath, buildDir, logPath, buildLabel when
                                       -BuildLabel was passed, playtest: true when
                                       -Playtest was passed, and liveUpdate: true when
                                       -LiveUpdate was passed. The child is build_game_player_batch.ps1.

      With -EvidenceSector, the player, log and config go under
      <worktree>/build/evidence/test-<label>-<id>/, with a new 12-digit hexadecimal id
      for each build. The config adds an evidence object with string fields id,
      label, instruction, sector, ship, primary, secondary, mod and offer.
      Unity checks the setup against the game content before building and writes
      it to the finished player's StreamingAssets/evidence.json.

    MACHINE CHANNEL
      Success writes exactly one compressed JSON line on stdout:
        {"status":"built","buildDir":"<abs path>","exe":"<abs path>","log":"<abs path>","streamingAssetsDir":"<abs path>"}
      exe is the game executable: the folder's one .exe besides UnityCrashHandler64.exe.
      streamingAssetsDir is that player's StreamingAssets folder. Callers use this path
      and do not derive the player layout themselves. It contains build-identity.json
      (Game.Runs.BuildIdentity: commit, dirty, label, playtest) and FMOD Desktop banks
      (MasterBanks and Banks in FMODStudioSettings.asset, plus Master.strings).
      An evidence build also returns evidenceId, matching the id in evidence.json.
      Everything else goes to stderr.

    EXIT CODES
      0  built. The coordinator status is batch_complete and the Unity child exited 0.
      1  invalid options or a failed build. For a coordinator or Unity failure, stderr
         includes the coordinator exit and status, the Unity exit code, and the log path.

.PARAMETER WaitSeconds
    Seconds to wait for this project's Unity lease and the boot lane. Default 300.

.PARAMETER AllowLowMemory
    Passed through to the RunBatch boot. Pass it only after the user approved that specific boot.

.PARAMETER BuildLabel
    Optional name stamped into the build identity. Forwarded to Unity as
    -gameBuildLabel. Omitted leaves the label empty. Unity fails the build when
    the text is not 1 to 32 characters of A-Z, a-z, 0-9, dot, underscore or hyphen.

.PARAMETER Playtest
    Stamps playtest into the build identity, forwarded to Unity as -gamePlaytest. A playtest
    build asks for a feedback note after a victory or a death and saves it beside the run records.

.PARAMETER LiveUpdate
    Builds a Unity development player, forwarded to Unity as -gameLiveUpdate. FMOD Live Update
    is on in development players, so FMOD Studio can connect to the running game on port 9264.

.PARAMETER EvidenceSector
    Faction ID for the starting sector of a prepared test, such as Bastion.
    Requires -BuildLabel and -Instruction. Mutually exclusive with -Playtest.

.PARAMETER Instruction
    Text shown to the tester when the evidence build starts.

.PARAMETER Ship
    Optional evidence ship asset name.

.PARAMETER Primary
    Optional evidence primary weapon asset name.

.PARAMETER Secondary
    Optional evidence secondary weapon asset name.

.PARAMETER Mod
    Optional evidence mod asset name to equip. Mutually exclusive with -Offer.

.PARAMETER Offer
    Optional evidence mod asset name to offer. Mutually exclusive with -Mod.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1 -WaitSeconds 600

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1 -BuildLabel friends-1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1 -Playtest

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1 -LiveUpdate

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/build_game_player.ps1 -BuildLabel Bastion -EvidenceSector Bastion -Instruction "Approach the station."
#>
param(
    [int]$WaitSeconds = 300,
    [switch]$AllowLowMemory,
    [string]$BuildLabel,
    [switch]$Playtest,
    [switch]$LiveUpdate,
    [string]$EvidenceSector,
    [string]$Instruction,
    [string]$Ship,
    [string]$Primary,
    [string]$Secondary,
    [string]$Mod,
    [string]$Offer
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$evidenceMode = $PSBoundParameters.ContainsKey("EvidenceSector")
foreach ($name in @("Instruction", "Ship", "Primary", "Secondary", "Mod", "Offer")) {
    if ($PSBoundParameters.ContainsKey($name)) {
        if (-not $evidenceMode) { throw "-$name requires -EvidenceSector." }
        if ([string]::IsNullOrWhiteSpace($PSBoundParameters[$name])) { throw "-$name must contain text." }
    }
}
if ($evidenceMode) {
    if ([string]::IsNullOrWhiteSpace($EvidenceSector)) { throw "-EvidenceSector must contain a faction ID." }
    if ($BuildLabel -cnotmatch '\A[A-Za-z0-9._-]{1,32}\z') {
        throw "An evidence build requires -BuildLabel with 1 to 32 characters of A-Z, a-z, 0-9, dot, underscore or hyphen."
    }
    if ([string]::IsNullOrWhiteSpace($Instruction)) { throw "An evidence build requires -Instruction." }
    if ($Playtest) { throw "-EvidenceSector and -Playtest are mutually exclusive." }
    if ($Mod -and $Offer) { throw "-Mod and -Offer are mutually exclusive." }
}

. (Join-Path $PSScriptRoot "lib/repo_root.ps1")
. (Join-Path $PSScriptRoot "unity_access_client.ps1")

$repo = Get-RepoRoot -ProbePath $PSScriptRoot
$project = Join-Path $repo "src/Asteroids3D"
$buildRoot = Join-Path $repo "build"
if ($evidenceMode) {
    $evidenceId = [guid]::NewGuid().ToString("N").Substring(0, 12)
    $evidenceRoot = Join-Path $buildRoot "evidence"
    New-Item -ItemType Directory -Force -Path $evidenceRoot | Out-Null
    $buildRoot = Join-Path $evidenceRoot "test-$BuildLabel-$evidenceId"
    New-Item -ItemType Directory -Path $buildRoot | Out-Null
} else {
    New-Item -ItemType Directory -Force -Path $buildRoot | Out-Null
}
$buildDir = Join-Path $buildRoot "game"
$log = Join-Path $buildRoot "game-build.log"
$configPath = Join-Path $buildRoot "game-build.json"

if (-not $evidenceMode -and (Test-Path -LiteralPath $buildDir)) {
    if ([IO.Path]::GetFullPath($buildDir) -ne (Join-Path $repo "build\game")) {
        throw "Unexpected game build directory '$buildDir'."
    }
    Remove-Item -Recurse -Force -LiteralPath $buildDir
}

$config = [ordered]@{ projectPath = $project; buildDir = $buildDir; logPath = $log }
if ($PSBoundParameters.ContainsKey("BuildLabel")) {
    $config.Add("buildLabel", $BuildLabel)
}
if ($Playtest) {
    $config.Add("playtest", $true)
}
if ($LiveUpdate) {
    $config.Add("liveUpdate", $true)
}
if ($evidenceMode) {
    $config.Add("evidence", [ordered]@{
        id = $evidenceId
        label = $BuildLabel
        instruction = $Instruction
        sector = $EvidenceSector
        ship = $Ship
        primary = $Primary
        secondary = $Secondary
        mod = $Mod
        offer = $Offer
    })
}
[System.IO.File]::WriteAllText($configPath, ($config | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))

# Collect then index: a git pipe can kill the command mid-exit.
$branchLines = @(& git -C $repo branch --show-current)
$slot = if ($branchLines.Count -gt 0) { [string]$branchLines[0] } else { "" }
# A missing branch must not lease the primary tree.
if ([string]::IsNullOrWhiteSpace($slot)) {
    throw "Could not read the current branch under '$repo'; the Unity access slot is unknown (detached HEAD, or git failed)."
}
$lease = "game-build-$slot-$([guid]::NewGuid().ToString('N'))"

$arguments = @(
    "-Action", "RunBatch",
    "-Lease", $lease,
    "-Slot", $slot,
    "-Mode", "batch",
    "-ProjectPath", $project,
    "-WaitSeconds", "$WaitSeconds",
    "-BatchLogPath", $log,
    "-BatchScript", (Join-Path $PSScriptRoot "build_game_player_batch.ps1"),
    "-BatchArguments", $configPath
)
if ($AllowLowMemory.IsPresent) { $arguments += "-AllowLowMemory" }

$call = Invoke-UnityAccessCoordinator -CoordinatorArgs $arguments
$result = $call.result
$status = $null
$unityExit = $null
if ($null -ne $result) {
    $status = [string]$result.status
    $exitProp = $result.PSObject.Properties["exitCode"]
    if ($null -ne $exitProp) { $unityExit = $exitProp.Value }
}
# batch_complete exits 0 even when the child failed, so the Unity exit is checked too.
if ($call.exitCode -ne 0 -or $null -eq $result -or $status -ne "batch_complete" -or $null -eq $unityExit -or [int]$unityExit -ne 0) {
    throw "Game player build failed: coordinator exit=$($call.exitCode) status=$status unity exit=$unityExit log=$log $($call.stderr)"
}

$exes = @(Get-ChildItem -LiteralPath $buildDir -Filter *.exe | Where-Object { $_.Name -ne "UnityCrashHandler64.exe" })
if ($exes.Count -ne 1) { throw "Expected one game exe in $buildDir, found $($exes.Count). log=$log" }

$player = [System.IO.Path]::GetFileNameWithoutExtension($exes[0].Name)
$streamingAssetsDir = Join-Path (Join-Path $buildDir ($player + "_Data")) "StreamingAssets"
if (-not (Test-Path -LiteralPath $streamingAssetsDir -PathType Container)) {
    throw "Player StreamingAssets folder not found: $streamingAssetsDir log=$log"
}

$output = [ordered]@{ status = "built"; buildDir = $buildDir; exe = $exes[0].FullName; log = $log; streamingAssetsDir = $streamingAssetsDir }
if ($evidenceMode) { $output.Add("evidenceId", $evidenceId) }
[Console]::Out.WriteLine(($output | ConvertTo-Json -Compress))
