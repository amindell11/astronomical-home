<#
.SYNOPSIS
    Package this worktree's clean labeled playtest player as build/Andromeda-<label>.zip.

.DESCRIPTION
    Run the copy inside the worktree:

        powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/package_playtest.ps1 -BuildLabel playtest-1

    Calls the sibling build_game_player.ps1 with -Playtest and -BuildLabel. Parses that
    script's entire stdout as one JSON object and trusts its exit code and status.
    Reads build-identity.json from the returned streamingAssetsDir. Requires a clean stamp (dirty false, non-empty commit) whose
    label matches -BuildLabel and whose playtest flag is true, and requires these nonempty
    FMOD Desktop banks in that folder: Master, Master.strings, HUD, Music, Ships, Weapons, World.

    The zip holds the contents of the returned player folder, not a folder wrapped around
    it, at <worktree>/build/Andromeda-<label>.zip. Build logs and Unity's *_DoNotShip
    debug folders are excluded. Nothing is uploaded.

    MACHINE CHANNEL
      Success writes exactly one compressed JSON line on stdout:
        {"status":"packaged","zip":"<abs>","bytes":N,"buildDir":"<abs>","exe":"<abs>","commit":"<sha>","label":"<label>","dirty":false,"playtest":true}
      bytes is the zip length. Failure writes no success line. Everything else goes to stderr.

    EXIT CODES
      0  packaged. The zip is strictly under the GitHub release asset cap of 2 GiB (2147483648 bytes).
      1  missing or refused label, builder failure, stamp or bank check failed, or the zip is at or over 2 GiB.

.PARAMETER BuildLabel
    Required. Forwarded to the builder and matched against the stamped identity.
    1 to 32 characters of A-Z, a-z, 0-9, dot, underscore or hyphen.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File <worktree>/scripts/package_playtest.ps1 -BuildLabel playtest-1
#>
param(
    [string]$BuildLabel
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $PSBoundParameters.ContainsKey("BuildLabel")) {
    throw "BuildLabel is required."
}
if ($BuildLabel -notmatch '^[A-Za-z0-9._-]{1,32}\z') {
    throw "A build label is 1 to 32 characters of A-Z, a-z, 0-9, '.', '_' or '-'."
}

. (Join-Path $PSScriptRoot "lib/repo_root.ps1")

$builder = Join-Path $PSScriptRoot "build_game_player.ps1"
$stdout = @(& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $builder -Playtest -BuildLabel $BuildLabel)
$builderExit = $LASTEXITCODE
if ($builderExit -ne 0) { throw "Playtest build failed with exit $builderExit." }
try {
    $built = ($stdout -join "`n") | ConvertFrom-Json
} catch {
    throw "Playtest build stdout was not JSON: $($_.Exception.Message)"
}
if ($built.status -cne "built") { throw "Playtest build status is '$($built.status)'." }

$identityPath = Join-Path $built.streamingAssetsDir "build-identity.json"
if (-not (Test-Path -LiteralPath $identityPath -PathType Leaf)) {
    throw "Build identity is missing: $identityPath"
}
try {
    $identity = [System.IO.File]::ReadAllText($identityPath) | ConvertFrom-Json
} catch {
    throw "Build identity could not be read: $($_.Exception.Message)"
}
if ($identity.dirty -isnot [bool] -or $identity.dirty) { throw "Build identity is not clean." }
if ($identity.playtest -isnot [bool] -or -not $identity.playtest) { throw "Build identity is not a playtest build." }
if ($identity.label -cne $BuildLabel) { throw "Build identity label is '$($identity.label)'." }
if ([string]::IsNullOrWhiteSpace($identity.commit)) { throw "Build identity has no commit." }

$banks = @(
    "Master.bank",
    "Master.strings.bank",
    "HUD.bank",
    "Music.bank",
    "Ships.bank",
    "Weapons.bank",
    "World.bank"
)
foreach ($bank in $banks) {
    $bankPath = Join-Path $built.streamingAssetsDir $bank
    if (-not (Test-Path -LiteralPath $bankPath -PathType Leaf)) {
        throw "Missing FMOD bank: $bank"
    }
    if ((Get-Item -LiteralPath $bankPath).Length -le 0) {
        throw "Empty FMOD bank: $bank"
    }
}

$repo = Get-RepoRoot -ProbePath $PSScriptRoot
$zipPath = Join-Path (Join-Path $repo "build") ("Andromeda-{0}.zip" -f $BuildLabel)
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $zipPath) | Out-Null
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $built.buildDir -Recurse -File -Force) {
        $relative = $file.FullName.Substring($built.buildDir.Length + 1).Replace('\', '/')
        if (($relative -split '/')[0] -like '*_DoNotShip') { continue }
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $file.FullName, $relative, [System.IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
$bytes = [int64](Get-Item -LiteralPath $zipPath).Length
# GitHub release assets must be under 2 GiB.
if ($bytes -ge [int64]2147483648) {
    Remove-Item -LiteralPath $zipPath -Force
    throw "Playtest zip is $bytes bytes, at or over the GitHub 2 GiB release asset cap."
}

[Console]::Out.WriteLine(([ordered]@{
    status = "packaged"
    zip = [System.IO.Path]::GetFullPath($zipPath)
    bytes = $bytes
    buildDir = $built.buildDir
    exe = $built.exe
    commit = $identity.commit
    label = $BuildLabel
    dirty = $false
    playtest = $true
} | ConvertTo-Json -Compress))
