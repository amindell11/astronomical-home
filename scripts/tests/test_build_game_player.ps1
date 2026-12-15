# covers: scripts/build_game_player.ps1 scripts/build_game_player_batch.ps1 scripts/unity_access_client.ps1
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$sourceScripts = Split-Path -Parent $PSScriptRoot
$root = Join-Path ([IO.Path]::GetTempPath()) ("game-player test-" + [guid]::NewGuid().ToString("N"))
$scripts = Join-Path $root "scripts"
$library = Join-Path $scripts "lib"

function Invoke-Builder([hashtable]$Options) {
    $previous = [Console]::Out
    $stdout = New-Object IO.StringWriter
    try {
        & {
            [Console]::SetOut($stdout)
            & (Join-Path $scripts "build_game_player.ps1") @Options
        }
        $line = $stdout.ToString().Trim()
        if ($line -match '\r|\n') { throw "Builder stdout contains more than one line." }
        $result = $line | ConvertFrom-Json
        if ($result.status -ne "built") { throw "Builder did not report status built." }
        return $result
    }
    finally {
        [Console]::SetOut($previous)
        $stdout.Dispose()
    }
}

function Assert-Refused([hashtable]$Options, [string]$Message) {
    try {
        $null = Invoke-Builder $Options
    }
    catch {
        if ($_.Exception.Message -notlike "*$Message*") { throw }
        return
    }
    throw "Expected build refusal containing '$Message'."
}

try {
    New-Item -ItemType Directory -Path $library -Force | Out-Null
    foreach ($file in @("build_game_player.ps1", "build_game_player_batch.ps1")) {
        Copy-Item -LiteralPath (Join-Path $sourceScripts $file) -Destination $scripts
    }
    Copy-Item -LiteralPath (Join-Path $sourceScripts "lib/repo_root.ps1") -Destination $library
    & git -c init.defaultBranch=evidence-test -C $root init --quiet
    if ($LASTEXITCODE -ne 0) { throw "Could not initialize fixture repository." }

    @'
function Invoke-UnityAccessCoordinator([string[]]$CoordinatorArgs) {
    if ($CoordinatorArgs[1] -ne "RunBatch") { throw "Expected a coordinated batch build." }
    $child = $CoordinatorArgs[[array]::IndexOf($CoordinatorArgs, "-BatchScript") + 1]
    $config = $CoordinatorArgs[[array]::IndexOf($CoordinatorArgs, "-BatchArguments") + 1]
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $child -ConfigPath $config | Out-Null
    return @{ exitCode = 0; result = [pscustomobject]@{ status = "batch_complete"; exitCode = $LASTEXITCODE }; stderr = "" }
}
'@ | Set-Content -LiteralPath (Join-Path $scripts "unity_access_client.ps1") -Encoding ASCII

    @'
function Resolve-UnityEditorPath([string]$ProjectPath) { return $PSCommandPath }

function Start-Process($FilePath, [string[]]$ArgumentList, [switch]$NoNewWindow, [switch]$PassThru) {
    $buildDir = $ArgumentList[[array]::IndexOf($ArgumentList, "-gameBuildDir") + 1].Trim('"')
    $log = $ArgumentList[[array]::IndexOf($ArgumentList, "-logFile") + 1].Trim('"')
    New-Item -ItemType Directory -Path (Join-Path $buildDir "Game_Data/StreamingAssets") -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $buildDir "Game.exe"), "fake exe")
    [IO.File]::WriteAllText($log, ($ArgumentList | ConvertTo-Json -Compress))
    return ([pscustomobject]@{ Handle = 0; ExitCode = 0 } | Add-Member ScriptMethod WaitForExit {} -PassThru)
}
'@ | Set-Content -LiteralPath (Join-Path $library "unity_editor.ps1") -Encoding ASCII

    Assert-Refused @{ Instruction = "Look around." } "-Instruction requires -EvidenceSector"
    Assert-Refused @{ EvidenceSector = "Bastion"; Instruction = "Look around." } "requires -BuildLabel"
    Assert-Refused @{ BuildLabel = "../outside"; EvidenceSector = "Bastion"; Instruction = "Look around." } "requires -BuildLabel"
    Assert-Refused @{ BuildLabel = "Bastion"; EvidenceSector = "Bastion" } "requires -Instruction"
    Assert-Refused @{ BuildLabel = "Bastion"; EvidenceSector = "Bastion"; Instruction = "Look around."; Playtest = $true } "-EvidenceSector and -Playtest"
    Assert-Refused @{ BuildLabel = "Bastion"; EvidenceSector = "Bastion"; Instruction = "Look around."; Mod = "ModA"; Offer = "ModB" } "-Mod and -Offer"
    if (Test-Path -LiteralPath (Join-Path $root "build")) { throw "Invalid options created build output." }

    $ordinary = Invoke-Builder @{ BuildLabel = "friends-1"; Playtest = $true }
    if ($ordinary.buildDir -ne (Join-Path $root "build/game") -or $ordinary.PSObject.Properties["evidenceId"]) {
        throw "Playtest changed its output contract."
    }
    $ordinaryArgs = Get-Content -LiteralPath $ordinary.log -Raw | ConvertFrom-Json
    if ($ordinaryArgs -notcontains "-gamePlaytest" -or $ordinaryArgs -contains "-gameEvidenceConfig") {
        throw "Playtest passed the wrong arguments to Unity."
    }

    $options = @{
        BuildLabel = "Bastion"
        EvidenceSector = "Bastion"
        Instruction = 'Approach "the station".'
        Ship = "Ship A"
        Primary = "Weapon A"
        Secondary = "Weapon B"
        Offer = "Mod Asset"
        LiveUpdate = $true
    }
    $first = Invoke-Builder $options
    if ($first.evidenceId -cnotmatch '\A[0-9a-f]{12}\z' -or -not (Test-Path -LiteralPath $first.exe)) {
        throw "Evidence build omitted its short id or executable."
    }
    $folder = Join-Path $root ("build/evidence/test-Bastion-" + $first.evidenceId)
    if ($first.buildDir -ne (Join-Path $folder "game") -or $first.log -ne (Join-Path $folder "game-build.log")) {
        throw "Evidence build did not use its own output folder."
    }
    $configPath = Join-Path $folder "game-build.json"
    $launch = Get-Content -LiteralPath $first.log -Raw | ConvertFrom-Json
    $index = [array]::IndexOf($launch, "-gameEvidenceConfig")
    if ($index -lt 0 -or $launch[$index + 1] -ne ('"{0}"' -f $configPath) -or $launch -notcontains "-gameLiveUpdate") {
        throw "Unity did not receive the quoted evidence config path and Live Update flag."
    }
    $config = Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($config.evidence.id -ne $first.evidenceId -or
        $config.evidence.label -ne $options.BuildLabel -or $config.evidence.sector -ne $options.EvidenceSector -or
        $config.evidence.instruction -ne $options.Instruction -or $config.evidence.ship -ne $options.Ship -or
        $config.evidence.primary -ne $options.Primary -or $config.evidence.secondary -ne $options.Secondary -or
        $config.evidence.offer -ne $options.Offer) {
        throw "Unity's config lost evidence setup fields."
    }

    $markerPath = Join-Path $first.buildDir "keep.txt"
    [IO.File]::WriteAllText($markerPath, "first build")
    $second = Invoke-Builder $options
    if ($second.evidenceId -eq $first.evidenceId -or $second.buildDir -eq $first.buildDir -or
        -not (Test-Path -LiteralPath $markerPath) -or -not (Test-Path -LiteralPath $ordinary.exe)) {
        throw "A repeated evidence build did not preserve previous outputs."
    }

    Write-Output "PASS: evidence builds isolate outputs and forward the prepared setup through the batch child"
}
finally {
    if (Test-Path -LiteralPath $root) {
        $resolved = (Resolve-Path -LiteralPath $root).ProviderPath
        if ($resolved -ne [IO.Path]::GetFullPath($root)) { throw "Unexpected cleanup path: $resolved" }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
