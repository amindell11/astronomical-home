# covers: scripts/package_playtest.ps1
# The sibling builder is a temp fake. Its player folder is wherever the scenario says.
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$sourceScripts = Split-Path -Parent $PSScriptRoot
$root = Join-Path ([System.IO.Path]::GetTempPath()) ("package-playtest-" + [guid]::NewGuid().ToString("N"))
$scripts = Join-Path $root "scripts"
$record = Join-Path $root "record"
New-Item -ItemType Directory -Force -Path (Join-Path $scripts "lib") | Out-Null
New-Item -ItemType Directory -Force -Path $record | Out-Null
Copy-Item -LiteralPath (Join-Path $sourceScripts "package_playtest.ps1") -Destination $scripts
Copy-Item -LiteralPath (Join-Path $sourceScripts "lib\repo_root.ps1") -Destination (Join-Path $scripts "lib")

@'
param(
    [string]$BuildLabel,
    [switch]$Playtest
)
$ErrorActionPreference = "Stop"
@{
    label = $BuildLabel
    playtest = [bool]$Playtest.IsPresent
} | ConvertTo-Json -Compress | Set-Content -LiteralPath $env:PACKAGE_PLAYTEST_ARGS -Encoding ASCII
$scenario = Get-Content -LiteralPath $env:PACKAGE_PLAYTEST_SCENARIO -Raw -Encoding UTF8 | ConvertFrom-Json
if ([int]$scenario.exit -ne 0) {
    [Console]::Error.WriteLine("fake builder failed")
    exit ([int]$scenario.exit)
}
if ($scenario.stdoutText) {
    [Console]::Out.WriteLine([string]$scenario.stdoutText)
    exit 0
}
$player = [string]$scenario.playerRoot
$stream = [string]$scenario.streamingAssetsDir
New-Item -ItemType Directory -Force -Path $player | Out-Null
New-Item -ItemType Directory -Force -Path $stream | Out-Null
[System.IO.File]::WriteAllText((Join-Path $player "marker.txt"), "player-marker")
[System.IO.File]::WriteAllText((Join-Path $player "Game.exe"), "exe")
$debug = Join-Path $player "Game_BurstDebugInformation_DoNotShip"
New-Item -ItemType Directory -Force -Path $debug | Out-Null
[System.IO.File]::WriteAllText((Join-Path $debug "debug.txt"), "debug")
if ($scenario.outsideLog) {
    $logParent = Split-Path -Parent ([string]$scenario.outsideLog)
    if ($logParent) { New-Item -ItemType Directory -Force -Path $logParent | Out-Null }
    [System.IO.File]::WriteAllText([string]$scenario.outsideLog, "build-log")
}
if ($scenario.writeIdentity) {
    $identity = [ordered]@{
        commit = [string]$scenario.commit
        dirty = $scenario.dirty
        label = [string]$scenario.stampLabel
        playtest = $scenario.playtestFlag
    }
    [System.IO.File]::WriteAllText((Join-Path $stream "build-identity.json"), ($identity | ConvertTo-Json -Compress))
}
foreach ($bank in @($scenario.banks)) {
    if ([string]::IsNullOrWhiteSpace([string]$bank)) { continue }
    $path = Join-Path $stream ([string]$bank)
    if ([string]$scenario.emptyBank -eq [string]$bank) {
        [System.IO.File]::WriteAllBytes($path, [byte[]]@())
    } else {
        [System.IO.File]::WriteAllText($path, "bank")
    }
}
$result = [ordered]@{
    status = [string]$scenario.status
    buildDir = $player
    exe = (Join-Path $player "Game.exe")
    log = [string]$scenario.outsideLog
    streamingAssetsDir = $stream
}
[Console]::Out.WriteLine(($result | ConvertTo-Json))
exit 0
'@ | Set-Content -LiteralPath (Join-Path $scripts "build_game_player.ps1") -Encoding ASCII

& git -C $root init -q
if ($LASTEXITCODE -ne 0) { throw "git init failed under $root" }

$scenarioPath = Join-Path $record "scenario.json"
$argsPath = Join-Path $record "args.json"
$env:PACKAGE_PLAYTEST_SCENARIO = $scenarioPath
$env:PACKAGE_PLAYTEST_ARGS = $argsPath
$allBanks = @("Master.bank", "Master.strings.bank", "HUD.bank", "Music.bank", "Ships.bank", "Weapons.bank", "World.bank")

function Write-Scenario {
    param(
        [int]$Exit = 0,
        [string]$Status = "built",
        [string]$PlayerRoot,
        [string]$StreamingAssetsDir,
        [string]$Commit = "abc123def",
        [object]$Dirty = $false,
        [string]$StampLabel = "friends-1",
        [object]$PlaytestFlag = $true,
        [bool]$WriteIdentity = $true,
        [string[]]$Banks = $allBanks,
        [string]$EmptyBank = "",
        [string]$OutsideLog = "",
        [string]$StdoutText = ""
    )
    $payload = [ordered]@{
        exit = $Exit
        status = $Status
        playerRoot = $PlayerRoot
        streamingAssetsDir = $StreamingAssetsDir
        commit = $Commit
        dirty = $Dirty
        stampLabel = $StampLabel
        playtestFlag = $PlaytestFlag
        writeIdentity = $WriteIdentity
        banks = @($Banks)
        emptyBank = $EmptyBank
        outsideLog = $OutsideLog
        stdoutText = $StdoutText
    }
    [System.IO.File]::WriteAllText($scenarioPath, ($payload | ConvertTo-Json -Compress -Depth 4))
}

function Clear-Args {
    if (Test-Path -LiteralPath $argsPath) { Remove-Item -LiteralPath $argsPath -Force }
}

function Get-ZipPath([string]$Label) {
    Join-Path (Join-Path $root "build") ("Andromeda-{0}.zip" -f $Label)
}

function Invoke-Packager {
    param([string]$Label, [switch]$OmitLabel)
    $packager = Join-Path $scripts "package_playtest.ps1"
    $arg = "-NoProfile -ExecutionPolicy Bypass -File `"$packager`""
    if (-not $OmitLabel) { $arg += " -BuildLabel `"$Label`"" }
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "powershell.exe"
    $psi.Arguments = $arg
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    [void]$proc.Start()
    $outTask = $proc.StandardOutput.ReadToEndAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()
    $proc.WaitForExit()
    return [pscustomobject]@{
        exit = $proc.ExitCode
        stdout = $outTask.Result
        stderr = $errTask.Result
    }
}

function Assert-Failed {
    param([string]$Name, [object]$Run, [string]$Label, [string]$Fragment)
    if ($Run.exit -eq 0) { throw "$Name : expected failure, got exit 0`n$($Run.stdout)`n$($Run.stderr)" }
    if ($Run.stdout -match '"status"\s*:\s*"packaged"') { throw "$Name : stdout claims packaged`n$($Run.stdout)" }
    if ($Label -and (Test-Path -LiteralPath (Get-ZipPath $Label))) { throw "$Name : zip was written" }
    if ($Fragment -and ($Run.stderr -notlike "*$Fragment*")) {
        throw "$Name : stderr lacks '$Fragment'`n$($Run.stderr)"
    }
}

function New-CasePaths([string]$Name) {
    $player = Join-Path $root (Join-Path "cases" (Join-Path $Name "player"))
    return [pscustomobject]@{
        player = $player
        stream = Join-Path $player "payload\AudioHere"
        log = Join-Path $root (Join-Path "cases" (Join-Path $Name "game-build.log"))
    }
}

try {
    Clear-Args
    $missing = Invoke-Packager -OmitLabel
    Assert-Failed "missing label" $missing "" "BuildLabel is required."
    if (Test-Path -LiteralPath $argsPath) { throw "missing label invoked the builder" }

    Clear-Args
    $bad = Invoke-Packager -Label "bad label"
    Assert-Failed "label with a space" $bad "bad label" "1 to 32"
    if (Test-Path -LiteralPath $argsPath) { throw "invalid label invoked the builder" }

    $paths = New-CasePaths "exit"
    Write-Scenario -Exit 7 -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -StampLabel "exit-1"
    $failedBuild = Invoke-Packager -Label "exit-1"
    Assert-Failed "builder failure" $failedBuild "exit-1" "exit 7"

    $paths = New-CasePaths "status"
    Write-Scenario -Status "failed" -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -StampLabel "status-1"
    $badStatus = Invoke-Packager -Label "status-1"
    Assert-Failed "status other than built" $badStatus "status-1" "status is 'failed'"

    $paths = New-CasePaths "prose"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -StdoutText "not json" -StampLabel "prose-1"
    $prose = Invoke-Packager -Label "prose-1"
    Assert-Failed "stdout that is not JSON" $prose "prose-1" "not JSON"

    $paths = New-CasePaths "nostamp"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -WriteIdentity $false -StampLabel "nostamp-1"
    $noStamp = Invoke-Packager -Label "nostamp-1"
    Assert-Failed "missing stamp" $noStamp "nostamp-1" "Build identity is missing"

    $paths = New-CasePaths "dirty"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -Dirty $true -StampLabel "dirty-1"
    $dirty = Invoke-Packager -Label "dirty-1"
    Assert-Failed "dirty stamp" $dirty "dirty-1" "not clean"

    $paths = New-CasePaths "mismatch"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -StampLabel "MISMATCH-1"
    $mismatch = Invoke-Packager -Label "mismatch-1"
    Assert-Failed "stamp label case mismatch" $mismatch "mismatch-1" "label is 'MISMATCH-1'"

    $paths = New-CasePaths "stringdirty"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -Dirty "false" -StampLabel "stringdirty-1"
    $stringDirty = Invoke-Packager -Label "stringdirty-1"
    Assert-Failed "string dirty flag" $stringDirty "stringdirty-1" "not clean"

    $paths = New-CasePaths "noplay"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -PlaytestFlag $false -StampLabel "noplay-1"
    $noPlay = Invoke-Packager -Label "noplay-1"
    Assert-Failed "stamp playtest false" $noPlay "noplay-1" "not a playtest build"

    $paths = New-CasePaths "stringplay"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -PlaytestFlag "true" -StampLabel "stringplay-1"
    $stringPlay = Invoke-Packager -Label "stringplay-1"
    Assert-Failed "string playtest flag" $stringPlay "stringplay-1" "not a playtest build"

    $paths = New-CasePaths "nocommit"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -Commit "" -StampLabel "nocommit-1"
    $noCommit = Invoke-Packager -Label "nocommit-1"
    Assert-Failed "stamp without a commit" $noCommit "nocommit-1" "no commit"

    $paths = New-CasePaths "nobank"
    $present = @($allBanks | Where-Object { $_ -ne "World.bank" })
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -Banks $present -StampLabel "nobank-1"
    $noBank = Invoke-Packager -Label "nobank-1"
    Assert-Failed "missing bank" $noBank "nobank-1" "Missing FMOD bank: World.bank"

    $paths = New-CasePaths "emptybank"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -EmptyBank "Music.bank" -StampLabel "empty-1"
    $emptyBank = Invoke-Packager -Label "empty-1"
    Assert-Failed "empty bank" $emptyBank "empty-1" "Empty FMOD bank: Music.bank"

    $paths = New-CasePaths "ok"
    Write-Scenario -PlayerRoot $paths.player -StreamingAssetsDir $paths.stream -OutsideLog $paths.log -StampLabel "friends-1"
    Clear-Args
    $ok = Invoke-Packager -Label "friends-1"
    if ($ok.exit -ne 0) { throw "package failed ($($ok.exit)): $($ok.stderr)" }
    $trimmed = $ok.stdout.Trim()
    if ($trimmed.Contains("`n")) { throw "success stdout is not one JSON line:`n$trimmed" }
    $parsed = $trimmed | ConvertFrom-Json
    if ($parsed.status -ne "packaged") { throw "status $($parsed.status)" }
    if ($parsed.label -ne "friends-1" -or $parsed.commit -ne "abc123def") { throw "identity $($parsed.label) $($parsed.commit)" }
    if ($parsed.dirty -ne $false -or $parsed.playtest -ne $true) { throw "stamp flags were not reported clean and playtest" }
    $zip = Get-ZipPath "friends-1"
    if ($parsed.zip -ne [System.IO.Path]::GetFullPath($zip)) { throw "zip path $($parsed.zip)" }
    if ($parsed.buildDir -ne [System.IO.Path]::GetFullPath($paths.player)) { throw "buildDir $($parsed.buildDir)" }
    $length = [int64](Get-Item -LiteralPath $zip).Length
    if ([int64]$parsed.bytes -ne $length -or $length -le 0 -or $length -ge 2147483648) { throw "bytes $($parsed.bytes) file $length" }
    $called = Get-Content -LiteralPath $argsPath -Raw | ConvertFrom-Json
    if ($called.label -ne "friends-1" -or $called.playtest -ne $true) { throw "builder was not called as -Playtest -BuildLabel friends-1" }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $names = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    } finally {
        $archive.Dispose()
    }
    foreach ($entry in @("marker.txt", "Game.exe", "payload/AudioHere/build-identity.json")) {
        if ($names -notcontains $entry) { throw "zip lacks $entry : $($names -join ', ')" }
    }
    foreach ($bank in $allBanks) {
        if ($names -notcontains "payload/AudioHere/$bank") { throw "zip lacks $bank : $($names -join ', ')" }
    }
    $leaked = @($names | Where-Object { $_ -like "*game-build.log*" -or $_ -like "player/*" -or $_ -like "*_DoNotShip/*" -or $_ -like "cases/*" })
    if ($leaked.Count -ne 0) { throw "zip wrapped the player or included debug output: $($leaked -join ', ')" }
    if (-not (Test-Path -LiteralPath (Join-Path $paths.player "Game_BurstDebugInformation_DoNotShip/debug.txt"))) {
        throw "package removed the builder's debug output"
    }

    Write-Output "PASS: package_playtest trusts the builder paths and refuses a bad stamp"
}
finally {
    Remove-Item Env:PACKAGE_PLAYTEST_SCENARIO -ErrorAction SilentlyContinue
    Remove-Item Env:PACKAGE_PLAYTEST_ARGS -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $root) {
        $resolved = (Resolve-Path -LiteralPath $root).ProviderPath
        if ($resolved -ne [IO.Path]::GetFullPath($root)) { throw "Unexpected cleanup path: $resolved" }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
