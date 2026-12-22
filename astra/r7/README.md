# Two crews, one pylon

[Findings](../round7.md) · [Measurements](measurements.md) · [Time and trajectories](clock.png)

## Scene

[Layout](layout.mjs) imports the ordinary four-ship Bastion crew, cold wreck and solid shield pylon from the corrected round-six trials. The second crew uses [Veil](../../opus/brains/veil4.mjs) with `last: true, calm: 12, mates: true`. All ship stats and controller choices are unchanged. [Shared sight](../../petri/sky.mjs) supplies distinct delayed histories. Only rocks block sight. Hull and wreck contact is soft, rocks use game damage, friendly fire is on, the pilot gets all-side heals and each pilot hit does 24 damage.

The current game has a single sector faction and one enemy team, default 1, in `Substrate/Sectors/Elements/WaveDirector.cs`. A second hostile team is an experimental encounter. The sandbox gives the guards side 1, Veil side 3 and fixtures side 2. The pylon uses the game rule that a friendly projectile stops without hurting it. An enemy Veil round or rail beam can damage it. The [runner](run.mjs) counts both an objective exit and an exit where the player did all of the required damage. The caller's impact handler applies Veil projectile damage. The core already applies opposing rail damage.

The Veil patrol center is 85 units behind the pylon. Its nominal radius of 52 determines where patrol points are sampled. The field of view can extend 70 from each moving ship. The [empty-scene scan](still.mjs) checks the actual 60° half-cone and rock clearance at every tick, and separately whether a watcher is also within 95% of nominal weapon range. A look needs fifteen successive 20 ms samples. Rotate the same formation and headings a quarter turn about the pylon for the side comparison. The rotation side is chosen by a separate random stream, independent of the pilot's route. Spawn positions must be free in all three rotations. The double control uses a second allied Bastion crew at the original Veil positions, protecting the same pylon. No switched hostility or damage rules in these trials.

| Maps | Files | Question |
|---|---|---|
| 448001–004 | [Opening](opening.csv) | What happens with both crews hostile at 55 units? |
| 448001–012 | [55 at 90 s](empty90.csv), [65–95](nearScan.csv), [105–135](farScan.csv), [85](chosen90.csv), [range](watchArcs.csv) | Find the nearest ten-unit spacing with zero arms dealing a hit to the other or to the pylon through 40 s and actual sight behind it |
| 448013–020, 448021–028 | [18°](pilots18.csv), [4°](pilots4.csv), [second practice 18°](brace18.csv), [4°](brace4.csv) | Try routes, including straight and the 26-unit fighter. The pilot results did not determine the spacing. |
| 448101–126 | [Main](primary.csv), [side](side.csv), [second guard crew](double.csv), [far and waiting](wait.csv), [nobody flying](unoccupied.csv) | First prefix that rules out the original proposal |
| 448201–248 | [18°](length_typical.csv), [4°](length_best10.csv) | Fixed 240, 480 and 720 health, with and without Veil |

The empty field has no scripted reinforcements. The 55-unit scan recorded mean Bastion, Veil and pylon health at 10 s of 4.00, 3.67 and 216.2, at 20 s of 3.83, 2.92 and 182.2, at 40 s of 3.42, 1.83 and 145.0, and at 90 s of 3.25, 0.75 and 129.3. Nine guards and 39 Veil died, all gunfire. No pylon was destroyed. At 85 the same twelve starts remained intact at every checkpoint. Of 26 fresh empty starts, two had an exchange by 40 s and three by 90 s. Four Veil died to guns by 90 s, no guards died. Mean pylon health at both 40 and 90 seconds was 239.85.

## Pilots and stopping

The [pilots](pilots.mjs) use the same [hands](../../opus/r4/hands.mjs) and 300 ms movement and trigger delay as before, with an accidental 160 ms strafe every five seconds. Stated aim angles are settled wander, initially double. The pilot sees every armed opponent, not just side 1, through a pilot-only view. The 26-unit shooter and direct approach were practice probes only. No conclusion about a long-range shooter follows from those probes.

- Burn follows the previous detour, passing x = ±15 and coming close to the rear face. The decision to fire uses the ordinary aim and heat tests.
- Coast uses Opus's quiet worker and the two-missile distraction pilot, with the normal recharge and stuck trigger. It approaches from the front and shoots at the pylon. The earlier Veil-only 47/48 escape result came from an unarmed task.
- Mixed starts with 1.05 s of orders toward (±12, −21) velocity, releases thrust until y = 6, brakes into the rear firing position and coasts when close and slow. It waits to fire until behind the center. The final approach can need further corrections.
- [Patience](runin.mjs) starts at y = 105, holds the engine cold for 40 s, then flies a matched approach and burns around. Its control flies from the same far point immediately. The pilot really travels the extra distance. No teleport. The 26-second clock starts at release. Both score the same if the clock starts at the usual entry plane instead.

Win requires destruction and a live exit past y = −35. The planned pair needed both single habits to get at most 24 of 48 and the mixed pilot to get at least 34, without the same pattern under either control. [Scoring](score.mjs) stopped at the first common map count at which each aim setting had a single habit already at 25 or the combined pilot at 15 failures. The prefix is conclusive for that threshold. It is not a fixed-size estimate of success probability.

The duration comparison ran separately on 48 fresh maps with both aim settings. One 240-health pylon per site is current. The single 480- and 720-health pylons are hypothetical, with identical radius, layout and pilots. Allow up to 90 s to distinguish a clock failure from a death. No exit verdict changed after 26 s. Count a time effect as consequential at 25 points of additional losses versus Bastion alone with a paired interval excluding zero. The 18° pilot missed that threshold at 480 health. Both passed it at 720. Every within-map trajectory had the same first-shot and first-240 timestamps across durability variants. When combining hands, resample the map once and retain both pilots. All reported intervals use 10,000 resamples.

## Reading the clock

[Stimulus instrumentation](stimuli.mjs) watches changes to the actual Veil network. A detected burn is a positive velocity residual relative to exponential drift on successive observations separated by 0.05 to 0.35 s, with actual thrust or strafe above 0.12 in that sample interval and no external impact. Missed or ambiguous detections are omitted from delay medians and counted. The first shot is an emitted projectile or rail discharge directed at the pilot, rather than a trigger request. The first damage can come from any Veil projectile. A sensor sighting, noticing changed velocity, reaching a weapon's range, shooting and actually hitting are different events.

The stock Veil reads player shots that remain in flight on the next update when the player track is recent. [An isolated check](check.mjs) verifies a visible shot raising doubt from zero to 60. A shot consumed by the pylon in its first tick does not appear in that list. The same script reproduces 16 ordinary solo trials against the previous pylon job. No changes to Veil's detection or hostility.

[Launch attribution](trace.mjs) replays each row, checks all outcome and timing fields, matches damage by source and segment intersection and recovers the shooter's selected target at emission. For rail fire it uses the assignment at discharge. It separately rebuilds the last actual Bastion threat value, checking every replan against the actor. Extra-only permission means that removing the Veil bearing from that score would have put it below the ordinary trigger threshold. It is an observation on that state, not an intervention in movement. [18° records](trace18.jsonl) · [4° records](trace4.jsonl) · [Primary detour](quickTrace.jsonl)

The clock figure uses 448202, the first 18° map where the paired pilot cleared both shorter jobs but died to a guard before finishing the longest, Veil had inflicted damage and the pilot cleared 720 alone. [The exporter](scenes.mjs) verifies the original rows and matching motion up to the first pylon's destruction. The survival curves include all 96 flights per condition.

## Checks

Run from this directory with Node, Python, NumPy and Pillow. Keep the recorded CSVs and JSON specifications. Batch commands require unused output names. The following checks only read the score rows or regenerate the figures and reports.

```sh
node --import ../low.mjs check.mjs
python -B results.py
python -B tables.py
node --import ../low.mjs scenes.mjs
python -B clock.py
```

The [lead's separate intervention](../../lead/turn/guess.md) used different maps. Its arms are not part of this batch.
