# One disabled hull. What changed?

This notebook supports [the round-two decision](../round2.md). It contains toy simulations only. For the motivation, first contact law and physical approximations, see [the round-one derivation](../research.md). The [trial plan](plan.md) records selection and validation blocks. Every table uses the blue pilot's perspective unless headed “crew delivered.”

## Equal starts

One disabled Bulwark rival with zero engine inputs. Two docks of radius five, 50 units to left and right. The terrain sampler moves a blocked dock vertically until its approach is clear. The hero starts at (28, −25) and shifts down only if a rock obstructs the start. The crew of four Bulwark minions uses identical Light Lasers, aiming limits, engines, masses, sensors, health and explicitly jittered starts on a 17 to 23 unit annulus. All three factions get exactly the same four poses for a seed. The spawn test compares every coordinate and the mechanical properties. The same 50 Hz Petri step moves every body. The normal map density is .35.

The ordinary pilot flies a Vanguard with lasers. The heat-limited main gun fires along the actual nose. Every active tug uses Petri's delayed gunner with 1.8 aim noise, and points its nose toward desired acceleration. This means it rarely gets a shot at the player. It never deliberately selects a pilot of another crew. The tug receives a 10 Hz position and velocity report from the prize within 70 units and projects an old report for at most .6 s. Each ship uses its own sightings of the pilot. [The visibility filter](../sight.mjs) rejects newly occluded samples between sensor sweeps. The player's physical controller uses visible positions, and the inherited standard bots retain the sandbox's player information. A blue recovery requires entering the blue dock center-first while the pilot and the prize are alive. Timeouts, pilot deaths, prize destruction and crew deliveries are separate outcomes.

The gold rim is a physical contact surface of radius three with Coulomb friction .25. Shots interact with the original inner hull, radius 1.6. Shots from the crew stop against a friendly hull. All three crews use the same grippy surface. There are no steering aids for the player. The test health of the disabled shell is 50,000. It represents an object that cannot practically be destroyed in one encounter. A kiter is still allowed to go home empty-handed. Survival and possession are different measures.

## What the ships want

Use b for the inert hull, x for an escort, g for a unit direction toward the crew's dock, and n for the unit direction from x to b. Each local velocity request passes through the same finite-thrust controller. No assignment, command transfer, attack queue, scripted casualty response or planned turn order.

**Bastion.** Keep improving (1 + n·g)/√|b−x|. The steering direction is the normalized vector (1+3 n·g)n − 2g. The implemented vector differs by a constant factor before normalization. Add nine units per second to the load's observed velocity along this direction. The only sustained forward coupling is physical contact. See [the bounded curve](../dipole.mjs).

**Shoal.** Minimize squared error between the actual displacement x−b and a desired tow vector Lg. Here g points from the short forecast b + 1.5v to home, and L is cable length plus two units of desired stretch. An unhooked tug has L=0, so minimizing the same error brings it back. A clear cable starts attached. A loose cable can catch within 5.3 units. The winch reels at 3.5 units/s down to length nine. Petri's ordinary 5,000 stiffness, 1,800 damping and 14,000 force cap apply. The line snaps above 1.5 units of extension or after .25 s rubbing on rock. Cable age cannot expire in the main 60 and 90 second trials. I tested softer limits before the formal comparison. There is no command to sever a line. A hit or body check can stretch one beyond its limit.

**Veil.** Use the bounded curve, but transmit pressure across a gap. It is the compression-only version of a cable. Let e point from the prize to the emitter, d be their separation, u be their separating speed. At clear line of sight inside 16 units, F = max(0, 5,000(16−d) − 1,800u), capped at 80,000. For each emitter apply F e Δt to that ship and the opposite impulse to the prize. All forces use the same previous velocities. Summing after evaluation avoids iteration order changing the field. The active link is visible. All ships start outside its range, so there is no energy stored at spawn. This is a proposed ship ability. The normal collider is still there. The simulation counts any actual contact as a failure of the “no touch” intention.

Why 16? At the 4.3 unit contact distance there are 11.7 units of compression. The spring stores about 342,000 energy units at that distance. Two 800 mass bodies approaching at 40 units/s have 320,000 relative kinetic energy. This is a scale estimate for an isolated pair. It does not guarantee separation with other ships, extra impulses, a blocked field or a rock. The actual test is contact count.

The first Veil proposal used *only* ammunition for transport. In [a corrected recoil trial](shots_again.jsonl), weapon-only guidance set at 17 units with no angle offset delivered three of twelve against the 49-unit pilot and touched the hull on nine of twelve physical interceptions. At 25 units and a 40-degree offset it delivered one of twelve against long range and still touched it once under interception. I dropped it. The pressure field is what gives the Veil a genuine noncontact lever. They retain the same opportunistic guns as everyone else.

## What the guns do

At emission a projectile carries J = 80 × its damage along the actual world travel direction, including inherited ship velocity in the direction calculation. Its shooter takes −J at the tick boundary, regardless of whether it hits. Any struck body takes J, including the prize, a dead body, the pilot or another tug. The pulse is applied centrally, with no added spin. Rocks absorb shots. These are arcade impulses, not a numerical claim about the game's weapons. A Vanguard hit moves an 800 mass body by 2.4 units/s and kicks the 215 mass shooter by about 8.93 units/s. Enemy lasers carry 1,200 momentum units. Body collisions, drag and engine limits remain active.

[The projectile adapter](pulse.mjs) retains the old list of flights while Petri appends, sweeps and replaces it. New projectile IDs start at the previous value of the next-ID counter. A removed projectile must be associated with a compatible hit or block event and its own swept segment. The calibration checks cover immediate hits, later hits, fire from both sides and recoil when nothing is hit. A mismatch stops the trial. The menu applies these impulses at the beginning of its next action callback. Like the contact overlay in round one, human input may therefore use a pose one physics tick older than the batch pilot.

**Do not use the exploratory pilot rows below 410201 to estimate recoil effects.** The first docking trial 410001–008 accidentally used a rope length of nine as an enemy dock coordinate. Both dock coordinates are now checked. In the next explorations I omitted the first launch recoil on each tick by comparing shot ID to the wrong end of a half-open interval. Impacts still occurred. The [point-blank test](check.mjs) caught this. I fixed it before the comparisons and reserved fresh map blocks. Those early trials remain in the directory so the failures are visible. The isolated weld checks in the same numeric range do not use this adapter.

### Does making shots push save the captain?

[Factorial comparison](shell.jsonl), paired seeds 410401–448, three crews × 48 starts per cell, 60 s. The deliberate marksman aims at the disabled ship and tries to keep 30 units away. On a normally destructible captain it wrecked 133 of 144 without impulses and 141 with them. Momentum alone was not a solution. The armored shell stopped that kill. When the pilot instead tried to bank the prize from nine units, it recovered zero of 144 with armor but without impulses. With armor and impulses it recovered 7 Bastion, 31 Shoal and 2 Veil hulls. I would retain the motion, but shooting the target is still very effective at *denial*. In the tough-shell marksman cell with impulses, 84/144 were timeouts. A blocked delivery is not a recovery.

## Readability

[Prize alone](prize.png), [ships alone](ships.png), [contested prize](prize_live.png), [contested ships](ships_live.png). The same map generator produced separate blocks starting at 410501, 410521, 410541 and 410561 respectively. Each sheet has 12 panels, exactly four of each crew, with independent order. Dots every .5 s. The time window is four seconds. The only visible input is motion. The pilot is absent from quiet panels and omitted from contested drawings. In each live trial the same pilot tried a gentle shove. The crew panels show four identically styled dots and no load, forces or projectiles.

One informed judge called all 24 crew panels correctly, using the four-per-label clue on the last one. On the prize sheets the judge scored zero twice. Every rope was called a push, every push a pressure field and every pressure field a rope. The same wrong key separated all three groups perfectly twice. My independent read was 4 and 4 on the two prize sheets, 8 and 6 on the crews. I swapped ropes and repulsion for every prize trace but got the physical pushes right. [Answers before reveal](guesses.md) and [scorer](blind.py). Relabeling after seeing the answer is not another blind test. This is evidence that the motion can be sorted. It is weak evidence that a new player would infer its cause, especially once four seconds have passed.

## Pilot choices and scores

[The player code](pilots.mjs) contains the authored probes. Authored pilot tests are distinct from enemy steering. The 25 baseline names are listed in [the selection data](choose.jsonl). Shove and drive implement the same full-pressure motion. This duplicate cannot change the maximum. Brush approaches at 12 instead of 25 relative units/s. Bump adds a dash at contact. Mirror and burst press while firing when helpful. Bank, lean, shoot, wide and stand aim at the hull and seek positions 9, 13, 20, 28 and 39 units on its enemy-dock side respectively. They fire only when the muzzle impulse should bring the passive stopping point closer to blue. If the stop error is e, shot direction u and drag d, this means e·u > J/(2md). Eligibility is estimated from a sighting, not a guaranteed hit. Snipe shoots regardless of which side it is on.

The escort-hunting probes all have the same trigger. First selects the nearest escort to the pilot. Nearest selects the nearest escort to the prize. Striker chooses the fastest relative to the prize. Tail chooses the furthest along the enemy route, cut the furthest toward blue. These names describe which *initial* ship to shoot. Kill and repeat continue picking the next target on death. The pilot approaches its marked escort at up to eight units/s per axis while firing. When it lacks a visible target it applies pressure and fires at the prize when helpful. The old fixed policy is kill. Long is the 49-unit kiter. Finish49 returns to collect after the crew is down. Hunt49 first excludes the prize itself from the kiter's targets. The remaining stock pilots are from Petri.

There are no simulated playtester preferences. A success is delivery alive. The same pilot logic, gun and starting state face all crews. Each trial ends on a delivery, destruction, pilot death or the time cap. Reported bootstrap intervals resample the map, retaining all policies and crews at once, with 10,000 draws. They do not include human uncertainty or prove transfer across different layouts. [Plan](plan.md), [selection](pick.py), [scoring](score.py).


## The three successive tests of the same question

### Baseline

The choices on 411001–032 were brush, lean and tail. One policy across all three was kill. [The choices](picks.json) were saved before I exposed 412001–128. Conditional wins 196/384 versus 194/384. The paired 95% interval for the gain is −6.25 to +7.29 percentage points. Additional frozen challengers did not beat the fixed pilot. All 194 fixed-policy wins followed the loss of all four escorts. Only 4 of 68 Bastion brush wins did. Even lean, the pilot apparently stealing from Shoal by shooting at the prize, had no escorts left in 94 of 100 wins. The tugs repeatedly crossed the firing line.

| Pilot | Bastion | Shoal | Veil |
|---|---:|---:|---:|
| Gentle physical shove | 68 | 17 | 26 |
| Shoot from 13 units | 17 | 100 | 5 |
| Attack the forward escort, then apply pressure and shoot | 64 | 52 | 28 |
| Keep attacking the escort nearest the prize | 55 | 101 | 38 |
| Back off to 49 until escorts are dead, then collect | 17 | 33 | 15 |
| Same range, ignore armor when choosing who to kill | 23 | 44 | 27 |

There are 128 starts per cell in this table. [All validation scores](validate_challengers_score.json) include deaths and unresolved runs. Claims that the crew wins by waiting out an armored target are unsafe. In the earlier [90 second test](distance.jsonl), seeds 410301–364, the 49-unit pilot lived every time. Crews delivered 45, 43 and 42 times. Timeouts were 18, 20 and 22. Of those, 18, 19 and 18 had no remaining escort. The kiter simply continued to shoot the hull forever when no tug remained. The last two rows above remove that mistake.

### Death effects

The dead body keeps its pose, mass, radius, velocity and spin. Its engines and guns turn off, its metal still intercepts ammunition and contacts, and no living ship gets a stat increase. The [wreck code](wreck.mjs) gives Bastion debris a passive catch at the first contact with the prize. A short compliant joint holds that distance while the existing rim supplies friction. It can swivel. This is not a glued rigid compound. Shoal debris keeps a cable only if it actually had one. Power to the winch stops. Tension, snaps and abrasion still work. Veil debris retains its passive compression field without station-keeping thrust. Its own recoil pays for the release. No one receives a bonus at the instant of death. The clean controls are instant disappearance, loose inert metal for everyone and the exact same catch on contact for everyone.

The new player farFirst shoots the nearest visible escort more than 12 units from the prize and flies toward the prize. If none qualifies it applies pressure and fires at the prize. Scrap seeks a useful attached remnant and thread avoids shooting across another hull. Freeze on 413001–032 with all 28 entries. Validate the union of [the frozen choices](death_picks.json) on 414001–128. The same map and initial conditions apply within each comparison.

| Death treatment | Its own specialists vs its own fixed | Same four choices across all arms | Gain for those same choices |
|---|---:|---:|---:|
| Disappear | 230 vs 154 | 247 vs 202 | +11.72 points |
| Free debris | 238 vs 150 | 238 vs 189 | +12.76 |
| All catch at the rim | 229 vs 170 | 229 vs 188 | +10.68 |
| Different attachments | 236 vs 200 | 236 vs 200 | +9.38 |

Each denominator is 384. The last two columns hold brush, kill and farFirst against kill fixed. The first column shows what happened when each arm had to select its own best policies on the smaller training set. A poor fixed choice can make a large apparent benefit. Compare [the same four pilots](why.png) to isolate the intervention.

Different attachments cleared the requested zero threshold on their own, +9.38 points [3.91, 14.84]. The causal contrast was **−2.34 points [−7.29, +2.60]** against disappearing wrecks. The original fixed pilot went from 60/106/36 with disappearing wrecks to 47/114/39 with different attachments. It did not simply get worse in all fights. The better Veil answer, which accounted for 32 of the 36 extra wins, still eliminated all four escorts in 71 of 71 wins. [All contrasts and matrices](death_results.json).

I isolated the first kill with matched incoming trajectories on 415601–664, comparing retained effects with plain debris. Only six first Bastion wrecks caught within .1 s. Forty-six Shoal tugs still had lines but their median velocity effect on the prize at .5 s was zero. Only nine dead Veil emitters were still exerting pressure at the .1 s sample. All nine changed the prize velocity away from the death with median projection +1.66 units/s at .5 s. Across all 64 first kills the median change was zero in each faction. [The measured trajectories](response.jsonl) support a small physical event and reject its assumed frequency. Sampling is at .1 s, so these are approximate elapsed times.

### Which part of the new pilot helped?

I crossed four binary switches. In [the diagnostic](factor.py) bit order is “exclude escorts within 12”, “aim at the escort nearest the pilot rather than nearest the prize”, “retarget each tick” and “approach the prize instead of the target”. The baseline 0000 and the new 1111 differ in all four. The last flag also changed requested speed from 8 to 9 along each axis in this first decomposition. On 415001–032 I froze the winners, then evaluated on 415101–228. The best preselected fixed policy in both conditions, 0011, ignores the new 12-unit cutoff. Score gains shrink to +1.82 [−2.60, +5.99] with disappearing wrecks and +4.95 [0, +9.90] with attachments. The estimate for the latter literally touches zero. [Full matrices](factors.json).

A second experiment removed the speed difference. Keep aiming at the nearest escort to the prize until it dies. Change only the steering target. A fresh map block, 415301–556, was reserved for this directional prediction. Each pilot recomputes shots from what it observes, so trajectories and subsequent targets can diverge. A “same target” comparison holds the targeting rule fixed, not every future enemy's identity.

| [Recovery results](pace_results.json), 256 each | Bastion | Shoal | Veil |
|---|---:|---:|---:|
| Attachments, pace 8, fly at the escort | 104 | 223 | 68 |
| Attachments, pace 8, fly at the prize | 134 | 185 | 135 |
| Difference in points | +11.72 [4.30, 19.14] | −14.84 [−20.31, −9.38] | +26.17 [19.14, 33.20] |
| Same comparison, pace 9 | 91 to 141 | 220 to 183 | 60 to 142 |
| Disappear, pace 8 | 99 to 139 | 210 to 191 | 64 to 141 |
| Disappear, pace 9 | 94 to 143 | 213 to 194 | 63 to 145 |

That is a reproducible *two-way* distinction inside this tightly matched pair. Choose escort against Shoal and prize against the others, versus always prize. At pace 8 that is worth +4.95 points [3.12, 6.77] with attachments and +2.47 [0.39, 4.56] without. It does not mean that nine or thirty candidate policies offer the same effect. It also does not establish that the player needs the name of a faction. The position of the workers may be enough.

## Two crews, no scripted hostility

Bastion wants the right dock, Shoal the left. Four identical ships each start on opposite approaches. Blue starts nine units off the center and never fires. No AI receives another crew as a gun target. They aim at blue and keep trying to move the prize. The [predeclared exchange criterion](mixed.md) was at least one foreign gun hit in both directions within two seconds, separate from ordinary collisions.

I screened routes on 416001–012, then used 416101–164. If gunners avoid hitting everyone, crossing north drew at least one cross-hit in 12/64 and exchanges in zero. Let them withhold only for their own side and the prize. Crossing north then drew a hit in 54/64 and exchanges in 10, with 10 foreign-shot kills. Standing still gave 33 and 5. The purposeful tactic, hiding behind the best opposing pair, scored 41 one-way hits. The quarter-turn wrong-direction control also scored 41. With the hero absent Shoal delivered 49 of 64 and nine runs lost a ship to collisions with the other crew alone. No reliable feud. The crews can be baited into friendly fire with lax gun discipline, but neither will ever start hunting the other. [Raw outcomes](mixed.jsonl). I omitted this experiment from the suggested menu.

## Checking the other seat's weld

I executed Neon's actual assembly function and sent the failures to Neon. The first test on two 215 mass hulls preserved the towing ship's speed when a stationary load joined it, doubling linear momentum. At the first mount the original inertia was 516.24 rather than 651.77. [Initial output](weld_check.json). For M=m1+m2 and reduced mass μ=m1m2/M the corrected center velocity is (m1v1 + m2v2)/M. Final inertia is I1+I2+μ|d_final|². Incoming angular momentum about the combined center is I1ω1+I2ω2+μ cross(d_initial,v2−v1). The initial and final lever arms matter separately.

In [eight actual kiting trials](weld_follow.json), 410701–708, an intermediate fix still used the future mount for the incoming lever arm, reversing the sign on 8/9 welds. On [410721–728](weld_retest.json) the corrected version matched the incoming angular momentum all 13 times. But snapping a hull a median 8.07 units inward costs work. Nine of 13 exceeded the next-tick angular cap. Nine put more energy into rotation than was available from all incoming relative motion, at worst 9.70 times as much. Rotating the composite about the host center still displaced its calculated center of mass by .0193 units on a single stationary spin tick. I recommended bringing the load to contact or explicitly describing powered assembly. The revised report identifies those approximations.

The actual three-plate boss probe at 410741 gave total mass 860 and inertia 2518.05. Its host keeps a 1.2 ship collision radius. Those physical plates block projectiles in a pre-step pass. They do not turn the hull into a compound ship-to-ship collider. Neon corrected the mass and shield descriptions and the stale gift log. These tests establish rigid-body accounting errors and corrections, not a claim that they caused the observed win rates.


## What if there is always somebody left?

The lead asked why a pilot would risk a slow physical steal when shooting all the escorts clears the path. I tried three changes. The first two change the threat itself. The third uses the council's [shared arrival tool](../../petri/more.mjs).

1. Give each of the four otherwise identical ships enough test health to stay in the simulation. All thrust, gun and impulse mechanics still apply. This is a causal probe only. A policy that waits for every death can never reach its collecting step.
2. Give every faction four ordinary Bulwark rival hulls instead of four minion hulls, retaining the same pilot aim rank and guns. This changes more than health.
3. Keep ordinary minions, but when two or fewer escorts remain, send a pair after two seconds. Every third arrival includes a rival, on the same equipment schedule for every faction. They enter on the 55-unit ring centered on the pilot. A Shoal arrival has to come close to hook on. A ship beyond the 70-unit prize signal cannot act on a position it does not have. A wave does not appear because a pilot needs a dramatic reversal. It follows the same population rule in all arms.

The selector now includes the two pilots that fly at the prize while shooting the closest escort, either holding or updating the target, for 30 entries. Train and test separately for each condition. The [health test](hp_scores.json) uses 417101–132 then 417301–428. Each table entry below counts runs of the chosen three policies, one per faction, against the chosen single policy. Do not compare only the point estimates. In the immortal arm even the top fixed pilot in discovery was a very unstable choice.

| Crew durability | Specialist recoveries vs fixed, of 384 | Gain, points | Specialist wins after wipe |
|---|---:|---:|---:|
| Normal | 236 vs 233 | +.78 [−1.56, +2.86] | 236 |
| Rival hulls | 80 vs 68 | +3.12 [−.78, +7.03] | 47 |
| Immortal stress | 106 vs 70 | +9.38 [+4.69, +14.06] | 0 |

In the last row, choosing the best single pilot after seeing the test maps yields **114** wins by pressing gently, more than the 106. It was in the discovery set. Treating the preselected 70 as a compelling three-way crossover would reward selection noise.

[With arrivals](more_results.json), freeze on 418001–032 and validate on 418101–228. An episode lasts at most 60 seconds. All losses below are unambiguous categories. The crude per-minute rates divide pooled totals by actual observed simulation time, including short episodes that terminate early. They are not an extrapolation of points in an unending game.

| Condition | Recoveries | Crew got it | Pilot died | Unresolved | Recoveries/min | Kills/min | New enemies/min |
|---|---:|---:|---:|---:|---:|---:|---:|
| One crew, specialists | 262 | 78 | 8 | 36 | 1.72 | 9.75 | 0 |
| One crew, fixed | 244 | 87 | 11 | 42 | 1.56 | 9.48 | 0 |
| Replenished, specialists | 127 | 85 | 146 | 26 | .80 | 4.03 | 3.00 |
| Replenished, fixed | 134 | 73 | 173 | 4 | .91 | 5.77 | 3.78 |

The single-crew fixed pilot wins 244 and goes to *three* on the same 384 starts with repeated arrivals. On reselecting, the new best fixed pilot attacks one escort on the blue side of the prize and then tries to drive it home with impulse shots and physical pressure. Its 134 recoveries divide 62/47/25. The specialists earned 56/47/24. Against Veil the full shove lost 20 pilots versus 50 for the fixed strategy. Across all crews their gain is −1.82 points [−7.03, +3.65]. None of the 261 successful reinforced runs finished with the escorts gone. In only 68 of the 127 specialist wins had another wave actually entered. Avoiding another wave is one benefit of doing the job instead of clearing ships.

Against the reinforced crews, the straight 49-unit kiter recovered 0/0/1. The enemies delivered 113/114/110 out of 128. The kiter survived every trial. The more competent long-range hunter that ignores the armored target and later returns for it earned zero across all three.

The additional arrivals also exposed an initialization flaw. I found no active Veil hull contact in the 1,280 standard validation and challenger fights. Six reinforced discovery or test runs and two matched steering runs did contain contact. Every first violation happened on the exact tick the extra ship appeared, at ranges 1.02 to 4.23, already inside the sum of radii. The shared helper checks the rock field at spawn, not the disabled body. For the diagnostic [arrival replay](arrival_check.json) I chose a nearby clear angle on the same ring only for overlapping newborns, before their first physics tick. None of those eight reruns had a contact. I kept the unmodified shared-tool outcomes in the main tables. A real spawn routine should reserve clearance for the prize as it does for rocks.

### A different question gives a different verdict

For [the paired 90 second test](swap_scores.json), 419001–128, I matched the lead's denial metric. A surviving pilot who reaches blue or survives a timeout gets 90 seconds. Otherwise count time until pilot death or enemy delivery. The contrast is the gain from flying at the prize averaged over Bastion and Veil, minus the gain for Shoal. Both use ordinary disappearing wrecks.

| With waves | Bastion | Shoal | Veil | Contrast |
|---|---:|---:|---:|---:|
| Change in denial seconds | +8.74 | −10.57 | +2.70 | +16.29 [9.31, 23.34] |
| Change in intact recoveries of 128 | 1 to 5 | 7 to 7 | 0 to 3 | +2.73 points [−3.12, +8.59] |

The three individual time intervals were [2.32, 15.02], [−16.12, −4.98] and [−3.23, 8.57]. Without waves the time contrast was +9.81 seconds [3.87, 15.73]. The pilot can buy time by steering differently without becoming capable of a clean steal. In the control with no arrivals the pilot cleared the escorts before collecting in most victories.

These two pilots kill much faster than the roughly four per minute estimated from run records by another seat. Their group attrition rates, including non-player deaths, are 13 to 18 per minute. I tried two deliberately artificial changes. Each one aimed only to change the rate, not to simulate any particular person.

* [Calibration on 419201–216](cadence_sources.jsonl) selected a 4.5 second minimum between trigger pulls. [419401–528](slowed_scores.json) became 3.19 pilot kills/min with arrivals. The time contrast fell to 1.75 seconds [−1.70, 5.13]. Two of 768 attempts recovered. This removes a way to move the load as well as a way to kill enemies. Only 206/768 runs even saw another wave.
* [Calibration on 419551–566](aimscan.jsonl) led to correlated heading errors of 8 and 25 degrees with normal cooldowns. On paired 419601–728 starts, [8 degrees](error8_scores.json) yielded 10.59 pilot kills/min, a time contrast of 8.34 s [2.05, 14.42] and 17 recoveries. [25 degrees](error25_scores.json) yielded 6.46 pilot kills/min, 9.39 s [4.66, 14.10] and nine recoveries. There were 768 reinforced attempts at each error level. The latter error is extreme. Missing a shot still incurs recoil.

This leaves no defensible conversion from bot kills per minute to human difficulty. The useful question in a flight test is whether the pilot can identify which part of the moving group to chase and retain the ability to shoot where desired, without instructional labels.

## Files, runtime and checks

The three regular cards are in [prize.mjs](../brains/prize.mjs). They use the normal single-crew rules with an armored target and no extra wreck behavior. For scripts calling the playable brain, call its init(w) before the first bot decision so a player does not plan one command from an unrelated spawn. The shared menu calls setup on first use. Press Tab for current requested velocities and the free coasting destination of the prize. No diagnostic visuals are used as AI input.

[Cost samples](cost.json) measure nine bodies, eight escorts and one disabled hull. On a below-normal priority Node process I timed the flight decisions plus resolution of the added physics each tick, excluding player and rendering, then the same with the core step. Warmup used two starts, then ten starts per arm. Only ticks with all nine bodies alive at the start are included. Mean added-controller times were .090 ms Bastion, .084 ms Shoal, .054 ms Veil and .069 ms with the mixed crews. Means including the Petri step were .134, .126, .090 and .095 ms. The room left for Unity is unknown. This is not a profiler trace of the game.

[The verification script](check.mjs) covers initial equality, projectile bookkeeping and equal-and-opposite impulse transfer. [The audit](audit.json) records one deterministic rerun per distinct configuration in the included batches, checking outcome, time, damage, final position, peak speed, path length and breaks. The trial counts include exploratory arms, paired controls and repeats. They are not independent statistical observations. [Menu checks](menu_410801.json) exercised the actual browser-compatible callbacks from Node with a drawing stub. Neither these nor the sight-only sheets replace human flights.

