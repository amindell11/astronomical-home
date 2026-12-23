# Enemy ships against homing missiles: findings

A research branch, not a merge candidate as it stands. It asks whether enemies can handle the player's homing missiles through how they fly the whole fight, in place of the scripted last-second dodge (the "lean").

## Result

Yes in open space, no better among rocks. With the lean switched off and one new planner cost, a still player's missiles land about a third less often in the open. Among rocks the hit count is level when shots are fired blind. When the player needs a lock it is higher (15 to 21 per 90-second set of fights), because the ship stays in view and draws 41% more launches; the hit rate per launch is the same, 23%.

**The behavior:** while you carry homing missiles, the enemy keeps swinging around you fast enough that a missile can't turn with it, and it puts a rock in the way when you lock it or a missile is chasing it.

## How it works

- `Pilot` tells the planner that its target carries homing missiles, and whether it has noticed a lock on itself or a missile tracking it. Noticing takes the same 0.4 s reaction time as the lean.
- `Cost.MissileExposure` charges the ship for each planned step where it crosses the player slower than `missileCrossRate` (0.75 rad/s). The charge is full when it hangs still and falls in a straight line to zero. Under a lock or a tracker, a rock in between also makes it zero. A cloak always does.
- The planner's suggested circling path asks for at least that crossing speed.
- New weights: `wMissileExposure` 4 and `missileCrossRate` 0.75 in the Bastion, Shoal and Veil planner settings. `evadeMissiles` is off on the base pilot prefab. The lean's code is still there so the two can be compared.
- 108 lines added and 5 removed across 17 files, without the study. No new bootstrap or service wiring.

## Method

`DodgeStudy` flies one enemy per faction and rank (six ships) against a pinned player ship.

- **Blind:** the original study. 24 missiles per ship, 144 per seed, launched with no lock.
- **Locked:** the player turns to face the ship and needs 0.85 s of unbroken sight to launch. 90 s per ship.
- **Weaving:** blind shots from a player flying a figure eight at 6 to 11 u/s. Added late, as a check outside the win rule.

The original study reproduced first: open 134 off and 130 on, rocks 77 off and 42 on, out of 144.

Tuning used seeds 7, 11 and 13. The weight and the comparison were committed before seeds 101 to 104 were run. The same seed does not repeat exactly between runs, so small gaps mean nothing.

Win rule: clearly fewer hits than the lean in the open or among rocks, beyond the seed spread, not worse in the other, with fighting about the same.

## Held-out seeds 101 to 104

Hits are the mean per seed, with each seed in brackets. "Aim" is the share of time the ship has a firing solution. "Sight" is the share of time the player can see it.

| Scenario | Variant | Hits | Launches | Aim | Shots/min | Sight | Range |
|---|---|---|---|---|---|---|---|
| Blind, open | off | 135.8 [128, 134, 139, 142] | 144 | .52 | 105 | 1.00 | 17.0 |
| | lean | 127.5 [127, 131, 126, 126] | 144 | .56 | 152 | 1.00 | 16.2 |
| | **new** | **88.0 [83, 91, 92, 86]** | 144 | .50 | 88 | 1.00 | 15.9 |
| Blind, rocks | off | 48.5 [61, 36, 52, 45] | 144 | .39 | 108 | .56 | 15.8 |
| | lean | 42.8 [46, 35, 46, 44] | 144 | .31 | 97 | .53 | 15.7 |
| | **new** | **37.5 [40, 32, 40, 38]** | 144 | .30 | 104 | .60 | 14.9 |
| Locked, open | off | 87.0 [87, 84, 94, 83] | 122 | .52 | 84 | 1.00 | 16.7 |
| | lean | 89.8 [83, 91, 89, 96] | 123 | .41 | 79 | 1.00 | 16.8 |
| | **new** | **60.0 [52, 65, 59, 64]** | 114 | .49 | 86 | 1.00 | 15.5 |
| Locked, rocks | off | 26.8 [41, 20, 26, 20] | 73 | .30 | 83 | .45 | 15.7 |
| | lean | 15.0 [21, 12, 18, 9] | 64 | .25 | 87 | .37 | 15.5 |
| | **new** | **20.8 [19, 25, 17, 22]** | 90 | .29 | 97 | .54 | 15.0 |
| Weaving, open | off | 126.0 [130, 116, 129, 129] | 144 | .49 | 160 | 1.00 | 15.1 |
| | lean | 122.5 [123, 120, 127, 120] | 144 | .42 | 150 | 1.00 | 15.4 |
| | **new** | **89.0 [97, 79, 86, 94]** | 144 | .45 | 157 | 1.00 | 15.5 |
| Weaving, rocks | off | 96.2 [111, 51, 116, 107] | 144 | .26 | 97 | .74 | 12.1 |
| | lean | 96.2 [108, 66, 117, 94] | 144 | .26 | 99 | .73 | 12.3 |
| | **new** | **101.0 [111, 102, 91, 100]** | 144 | .26 | 100 | .84 | 11.3 |

The study switches were removed after this run. The cleaned-up code, flown again on the blind and locked scenarios, gave 88.0, 37.2, 56.0 and 21.2 hits.

Against the rule:

- **Open: a clear win.** No seed of the new behavior overlaps any seed of the lean, in any of the three scenarios.
- **Rocks: a draw, with one miss.** Blind is slightly lower and weaving slightly higher, both inside the spread. Locked is 5.8 hits higher and the seeds overlap.
- **Fighting: about the same, with one miss.** Against a still player in the open, shots per minute drop from 152 to 88. This comes from three ships (see Weak spots) and does not happen against a weaving player.

## Why rocks help today

- With no dodge at all, most enemies hover at 0 to 4 u/s, and every clear shot at a hovering ship hits.
- Much of the lean's advantage among rocks is not dodging. The lean nudges a hovering ship, which then settles behind a rock. On the tuning seeds the shots already blocked at launch rose from 188 to 225 of 432.
- The lean also helps on clear shots there (73% hit without it, 45% with it), partly because a rock breaks the missile's track in flight.
- The ship pays for this in fighting. On the held-out locked fights the player can see it 37% of the time, against 45% with no dodge, and its aim share falls from .30 to .25.
- A weaving player among rocks removes the lean's benefit: 96 hits with it and 96 without.

What decides a hit in the open is crossing speed divided by range. The missile turns at 1.05 rad/s and leaves with none of the shooter's sideways speed, so a ship crossing at roughly 0.7 rad/s or more slips out of its view.

## Tried and dropped

Hits per seed on the tuning seeds, against the lean flown in the same run.

| Version | Open, blind | Rocks, blind | Open, locked | Rocks, locked | Why it was dropped |
|---|---|---|---|---|---|
| Idea 1a: cross, and cover always counts (weight 8) | 109 vs 129 | 12 vs 39 | 64 vs 86 | 6 vs 25 | It hides. Sight among rocks fell to about .2 and it stopped fighting. |
| Idea 1b: cross, cover never counts (weight 8) | 110 vs 127 | 45 vs 47 | 63 vs 83 | 43 vs 23 | Much worse in locked rocks. |
| Idea 1c: cross, cover counts once a missile is in flight (weight 4) | 117 vs 128 | 39 vs 49 | 70 vs 92 | 31 vs 21 | Still worse in locked rocks. |
| Idea 2 at weight 8 | 51 vs 123 | 28 vs 46 | 38 vs 87 | 23 vs 24 | Best numbers, but three of six ships were almost never hit by a still player in the open. |
| **Idea 2 at weight 4 (kept)** | 85 vs 123 | 42 vs 46 | 50 vs 87 | 21 vs 24 | |

Idea 2 changed two things: cover also counts under a lock, and the charge falls in a straight line. The earlier squared curve told a slow Bastion it was nearly safe when it was hit every time. The straight line makes it close in from 17 to about 13 u, where its sideways speed is enough.

Shooting the missile down was ruled out without a prototype. Ordinary bolts pass through other ships' missiles by design, and only the Point defence mod stops them, so enemies would need new equipment.

## How a player beats it

- **Fire from farther out.** At 20 u or more in the open, 104 of 107 missiles hit.
- **Fire while it is coming at you,** leaving, or turning around.
- **Keep moving.** A weaving player hits the most evasive ship about a third of the time in the open.

## Weak spots

- **Shoal rival, open space, still player:** it is almost never hit (1 of 160) and almost never shoots. It settles into a circle at about 13 u, just outside its scattergun's 12 u range. That circle exists today, with and without the lean, but the new cost makes it far more likely. Against a weaving player it shoots nearly as much as before (38 a minute against 45) and is hit 34 of 96 times.
- **Shoal minion, open space, still player:** 13 of 160 missiles hit. Against a weaving player, 44 of 96.
- **Veil ships, open space, still player:** both circle wide and shoot far less than under the lean (minion 10 a minute against 193, rival 79 against 299). Against a weaving player they shoot as much as before.
- **Bastion rival:** still hit every time in the open. It is too slow and holds too far out.

## Tests

- 125 edit-mode tests for the pilots, planner and tactics pass.
- 16 of 19 play-mode tactics tests pass. The three failures assert the scripted lean that is now off: `AMissileThatLosesIt_EndsTheDodge` and both cases of `ATrackedShip_ReactsLate_ThenRunsAcrossTheMissilesPathAndFiresItsKeystone`.

## Not checked

- How it feels to fly against. These numbers only screen the idea.
- Squads, elites and bosses. Elite pilots inherit the new settings, but the study flies one minion or rival at a time.
- Missiles other than the standard player missile.

## Before this could ship

- Delete the lean's code and replace the three tests above.
- Take `DodgeStudy` out of the default test run. It takes over half an hour.
