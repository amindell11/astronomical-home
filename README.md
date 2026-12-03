# Headless ship study for Astronomical Home

This experiment uses the ship handling in PR #1968, commit `794ff50f8510a82db5064766237c631e3d883463`. The headless arena ran on `c278c816978481171ec6981e0abed82236c4e339`, its direct child, which adds sampling of the live physics caps. The flight drills use a test fixture in this bundle. Neither experiment changes ship balance.

## What went into the arena

| Run | Reference | Ships under test | Starting layouts per ship | Fights per ship |
|---|---|---|---:|---:|
| Controlled | Vanguard, AggressorPilot, Lasers | All 14 combat hulls, same pilot and lasers, keystones off on both sides | 12 | 24 |
| Authored | Vanguard, AggressorPilot, Lasers | All 14 combat hulls, current enemy pilots and primaries, both sides' keystones enabled | 12 | 24 |
| Kiter | Crimson, KiterPilot, Lasers | Same roster and loadouts as authored | 6 | 12 |
| Trios | Vanguard, AggressorPilot, Lasers | Three identical minions with current pilot and primary | 12 | 24 per faction |
| Isolation | Vanguard, AggressorPilot, Lasers | Two minions with their faction pilots, three Bastion elite pilot/primary combinations, keystones off on both sides | 6 | 12 per combination |

Each seed sets the starting positions and headings. The second episode exchanges the pilots' starting positions and headings, with team identities fixed. The 12-layout runs use seeds 3201 through 3212. The six-layout runs use 3201 through 3206. The arena has no asteroids. Starting separation spans 25 to 60 units. A fight lasts until one side dies or 90 simulated seconds elapse. The matrix scores surviving teams at the cutoff as a draw. Draws and outright wins are separate throughout the report.

Player hulls use the AggressorPilot with Lasers unless the hull is the ranged Crimson reference. Enemy minions use their faction minion pilot and Lasers. Shoal rival uses ShoalValisPilot and Lasers. Bastion rival uses BastionBulwarkPilot and TurboLasers. Veil rival uses VeilNightshadePilot and VeilRippers. All three elites mount TurboLasers. The Shoal and Bastion elites use ElitePilot. Veil elite uses VeilElitePilot. Matrix fights equip one primary and clear the secondary slot. The arena has no encounter mods, escalation, or mixed-rank formations. The diagnostic trio puts three minions on one team with no assigned leader.

## Full elite encounters

An additional 18 fights use the sector's own EliteEncounter component and its Begin and Summon methods. Each elite flies against an AI Vanguard with Lasers. Shoal receives the ShoalElite profile, Bastion receives BastionBoss, and Veil receives VeilElite. On this branch profiles belong to sector position, so the test deliberately deals each faction to the position carrying its namesake profile. All current starting mods, secondary mounts, keystones and escalation steps apply. There are no asteroids or preceding waves. The sector puts the elite 55 units from Vanguard facing it. The six seeds vary the placement angle and Vanguard's heading. The end condition is the death of the elite or Vanguard, or 90 simulated seconds. A surviving escort can remain when the elite dies.

The sector fights use different arrival geometry from the matrix. The comparison checks whether a conclusion still holds in an actual elite encounter. It cannot attribute a change solely to ordnance. The log records both end pools, actual ordnance launches, and escorts spawned.

## Reading the files

`ship-results.html` is the interactive report. `ship-results.json` holds per-hull observations. Each arm folder contains the original episode and matrix-probe JSONL, the Unity summary and its matrix sidecar. Summary paths point to the bundled files. The included editor logs contain the probe lines used by the analysis. Run `python analyze.py` from an unpacked bundle to recompute the totals.

An outright win means the roster side killed the reference. Losses and draws use the roster's perspective too. Primary damage per second pools damage attributed to the roster and divides by total simulated fight time. It excludes collision damage, including damaging ram contacts. In trios the damage is pooled across all three minions. The spread of kills and the median number of incoming hits count only fights where the reference primary delivered the killing blow. The maneuver and combat data use in-game units and simulated seconds.

The movement probe samples the completed physics step against that step's live cap, within 2%. It skips the first step after enable. Its log entries are cumulative. The analysis takes each instance's final counts once within each Unity run and pools the numerators and denominators. Team 1 is the roster side, including in the mirrored starts. Crossing speed is the roster ship's velocity across the reference ship's sight line, averaged over sampled fighting ticks. In a trio this metric follows the first minion. Break-off is the fraction of living enemy ticks that the pilot reported the specific BreakOff tactic. Other evasive movement need not enter that tactic.

## Replay

Use `training/rl/eval_lane.py` in a pool worktree at the instrumented commit. The Unity summary block labels specify every Chassis:Pilot:Weapon combination. Use `--matrix-reference`, `--matrix-roster`, `--episodes-per-seed 2` and the seed list above. Add `--matrix-kits off` for controlled and isolation, or `--matrix-enemies 3` for trios. Give each run its own output directory with `--out-root`. The controlled sweep was split after seed 3204.

For the flight drills and sector encounters, place the two bundled fixtures in `src/Asteroids3D/Assets/Scripts/Editor/Tests/PlayMode` in an evidence worktree and run the headless PlayMode runner filtered to `RankHandlingManeuverPlayModeTests` or `RankEliteEncounterPlayModeTests`. The maneuver test drives unpiloted ships with full inputs and uses a real AI pilot on a separate navigation course for the unarmed Junker. The XML contains the extracted test verdicts. The accompanying logs retain the measurement lines.
