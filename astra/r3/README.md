# A carrier with a memory

[Results](../round3.md) · [Interactive comparison](replay.html) · [Petri brain](../brains/carrier.mjs)

## Try it

In Petri, pick **Protect the disabled ship**. The gold chevrons are the only working launch rails. The mint diamond is an unpowered ship with an ordinary hull. Face the center. As you come alongside two plates, boost with W and one strafe key. W + D gives a counterclockwise shove. W + A gives a clockwise one. If the shields settle back, try again. The dashed corridor shows which approach the crew wants to cover. It changes color when a ship would fit fully in the shadow. Tab shows the gunners' intended intercepts.

The two carrier variants put you south of the wheel with an early launch. The protected ship variant puts you north, so a north launch sends traffic away from the ship. In **Reverse the wheel**, a disabled ship drifts in from the east after 12 s. **Two crews on the wheel** starts two pink drivers and two green brakes. There is no capture timer or victory condition. The hub keeps the station present when the last member of a squad dies. Petri counts the hub in its enemy count.

The interactive comparison runs from saved coordinates without a server. Its clocks use real simulation seconds. Playback speeds through long intervals between interactions. The illustrations use selected, identified examples. The chart values come from all maps in their comparison.

## Reproduce

Run Node from this folder with the sibling Petri package in its original location. The Node simulations require no extra packages. Python summaries use NumPy. The figures also use Pillow.

```sh
node --import ../low.mjs verify.mjs locked firstpair read retries liveMatch sidestep stray opposed cargo sling berth
node --import ../low.mjs verify.mjs --all berth
python -B frozen.py
python -B lane.py firstpair mouth opposite
python -B lane.py firstpair lives revLives
python -B reading.py
python -B attempts.py retries details
python -B motion.py
python -B loose.py
python -B sling.py
python -B berth.py
node --import ../low.mjs story.mjs
python -B figures.py
```

The first command checks impulse and energy accounting, free coast, paired launches, five brain entry points and a sampled row from each named variant. Add `--all` to replay every specified row, including both steering directions. It compares every recorded numerical field to its six-place CSV value. The old `collisions` column in `port` and `firstpair` was always zero and never populated. The check only verifies this historical placeholder. The newer tables omit it. `story.mjs` also verifies each plotted trajectory against its original row before writing the replay.

Each experiment has a JSON manifest and a CSV of per-flight results. For a fresh block, use these positional arguments. Pick a new output stem because the runners refuse overwrites.

```sh
node --import ../low.mjs batch.mjs sample 429901 2 '{"cover":{},"reset":{"reset":"cohort"}}' '{"band":1.2,"m":215,"diag":true,"approach":19,"dash":"body","leave":0.3}'
node --import ../low.mjs tries.mjs sampleTry 429911 2 '{"hub":{"seek":false},"gap":{"seek":true}}'
```

`batch.mjs` and `tries.mjs` take stem, first seed, number of maps, variant dictionary and optional shared overrides. See the matching manifest for the actual overrides. `test.mjs` and `repeat.mjs` are the single-flight entry points. Raw values retain world coordinates, signs and angles in radians. In `read` arms the requested destination is `sign` and the actual input is `action`. The heading stored in `a` is unwrapped. A plate index or hangar rotation is required to interpret its absolute direction.

## Map blocks

Every comparison uses the same start in each arm. The two turn requests on one map are a pair. Reported 95% intervals resample whole maps with replacement 10,000 times, using seed 2571. No unpaired pilot is substituted when the ship dies.

| Maps | Files | Purpose |
|---|---|---|
| 421001–128 | [locked](locked.csv) | One boost, conventional 55-unit reinforcements, steering and reset controls |
| 422001–128 | [firstpair](firstpair.csv) | South hold, first pair at 8 s, cross both opposite doors with both turns |
| 423001–128 | [read](read.csv) | Read an initially east or west hangar, random exits, late return, ordinary hull trip |
| 424001–128 | [retries](retries.csv), [liveMatch](liveMatch.csv) | Ordinary approaches, repeats, matched inertia and mortality |
| 425001–128 | [sidestep](sidestep.csv) | Pick another side, chase freely, dodge the visible lane |
| 426001–128 | [stray](stray.csv) | No deliberate boost, real launches, three preferred fighting radii |
| 427001–128 | [opposed](opposed.csv) | Two crews, opposing wants or the same want under both colors |
| 428001–064 | [cargo](cargo.csv) | Spin direction, survey brake, drifting hull after a minute |
| 429001–096 | [sling](sling.csv) | Moving wheel and variable freight arrival, speed and offset |
| 429201–328 | [berth](berth.csv) | Stationary disabled hull, ordinary launches, free pursuit |

Exploration used 420001–012 (first), 021–034 (reach), 051–066 (diagonal), 081–104 (keys), 121–144 (live), 161–184 (port), 201–232 (trydev), 241–276 (shapeDev), 301–348 (toothDev), 381–412 (leaveDev), 451–474 (driveDev), 501–524 (hush), 551–566 (mixDev), 601–616 (tickle) and 671–690 (berthDev), all with the 420 prefix. The exploratory `leaveDev/roam` used a null time and held south immediately. The untouched `sidestep/free` omits the return time and really does chase freely. The old exploratory `dash: keys` used rounded world axes. Every main block uses the ship-relative game key transform. Checks use 420801–803 and timing uses 420820–827.

## What was simulated

The 50 Hz flight, damage, heat, scans, asteroids and reinforcement rule come from Petri. The experimental pilot samples every 100 ms. Heading, rounded thrust, rounded strafe, trigger and boost are all delayed 300 ms. It aims with 5° Gaussian error. The ordinary test also scatters initial bearings and velocities. After the shove the pilot generally pursues the nearest visible enemy, with an outward preference inside a requested distance. It can still hit the plates by accident. A request to fight at 16 units is a steering preference, not a position constraint.

The slowed setup follows Opus's E12. The pilot laser does 35% damage, including proportionally smaller impulse. Main measurement runs give the pilot a large finite hull so the clock keeps running. The initial squad is one rival and two minions at 55 units. The four-ship mixed trial uses four identical minions. At two or fewer, two more normally join after 2 s. The 8 s check uses a threshold of three and an eight second gap. The visible launch test at 61.6 s inserts one test pair after ordinary ring arrivals. Three of 256 late launches waited for the exit to clear, for at most 0.36 s. All ten-second measurements fit. The ordinary port tests have no forced test pair.

The browser uses a human at full gun damage and ordinary health, the host's default initial enemy range and the selected weapon. The lab uses the Vanguard laser. The playable variant settles the preceding step on the next brain callback, as the host offers no after-step callback. Drawing can trail by one 20 ms step. Startup in the browser is centered on a gap to make the maneuver discoverable.

## Mechanics

Each of four equal circular shields has mass 215, radius 4.25 and orbital radius 11.4. The central bearing absorbs translation. Only the hub and plates are solid. The struts and markings are overhead. The arena leaves a clear 16-unit disk for the assembly. There is no motor on the bearing.

For angular drag d, inertia I, angle a and speed w, divide speed by (1 + d dt) and advance angle by the new speed times dt. The quantity a + w/d is exactly invariant between impulses under that update. It is the angle where the wheel will coast to rest. A shot with impulse J and signed lever b changes it by bJ/(Id). Every shot also pushes back on its shooter. As in the earlier prize test, J = 80 times actual damage.

The circular inertia is 4m(R² + r²/2). The notch is the union of three disjoint rectangles. Integrating squared radius over their areas gives 122.38207 per unit mass. Raising the plate mass to 244.17890 matches the round wheel's inertia. This isolates contact geometry more closely than removing material while keeping the same density. The new silhouette also changes occlusion and the protected angular interval.

For a ship closing at normal speed u relative to a plate, the collision impulse is 1.3u/(1/m + b²/I). The ship gets the outward impulse. The wheel gets the opposite angular impulse. There is no special boost multiplier or aim correction. The energy checks account separately for ordinary overlap projection. Swept shots test moving circles or rotating polygon edges. Petri resolves same-step ties against ships and rocks first. Polygon sweeps use linear interpolation in the rotating frame over one tick.

In the launch version the empty gap midway between two plates carries a gold rail. The two ships enter at 6.4 units from the hub and ±1.65 units across it. The rail waits for clearance. With two equal masses m at radius r, angular speed becomes Iw/(I + 2mr²) as they board. They take that local tangential velocity plus 16 units/s along the exit. Their two launch impulses have zero summed moment. The ordinary 55-unit arrival benchmark has a marked plate instead of a working exit. In that benchmark the relabel control changes only which plate is marked. The numerical flight, hit and kill fields are identical to keeping it.

## What each enemy knows

A ship samples its own sight of the carrier every five ticks, with rocks, hub and other plates blocking the line. Its shot estimate uses its delayed observation and passive coast. It compares the predicted mechanical effect of one shot at each visible plate, aims with the host's gun wander and leads a moving target. Only positive improvement earns a shot at the station. Otherwise the ordinary gunner can shoot the pilot. All ships try to hold a useful firing distance. They have no play calls or named roles.

Bastion minimizes the squared exposed angular gap after coast. A circular shield fully covers an approach of half-width 1.2 when the angular miss is at most asin((4.25 − 1.2)/11.4). The gap is zero anywhere inside that interval. The single-plate control must observe the particular mark. Exact cosine alignment had no protected interval and produced chatter.

Shoal minimizes squared error in absolute speed from 0.55 rad/s. Its signed control wants positive 0.55. Veil minimizes squared excess speed above 0.08 rad/s, accepting any angle. The mixed test alternates colors within each arriving group with a seeded starting color. The pilot prioritizes visible enemies of one color, falling back to the closest other enemy. Nobody targets the other crew. The comparison swaps the pilot preference while retaining the colors and setting both wants equal. Fast means above 0.3 rad/s in either direction. Nearly still means below 0.08.

## What the counters mean

- The original direction score is half the difference between final north-request and south-request y. One second after the last delayed key release the 60 s observation begins. A requested 60° arc uses ±30° about the requested bearing. Repeat attempts instead use the nearest quarter-turn. The raw fields `flip` and `aligned` always refer to the first shield against fixed compass axes. On a rotated rig use the mouth coordinates, or subtract the initial plate angle.
- Each incoming group retains its own membership until its last living ship dies. `post` counts such extinctions after the observation starts. `clears` counts transitions to no live enemies apart from the stationary hub. They answer different questions.
- `toHero` and `fromHero` count actual impacts between pilot and first launched pair over ten seconds. `exposed` includes all damage to the pilot in that window. A missing launch contributes zero damage. The 10 s ceiling on `contactTime` includes pairs that never make contact.
- `carried` is straight-line displacement from the disabled hull's actual initial position. There is no tether, waypoint or target designation. A blocked spawn moves outward to the first clear point at setup. `damageToIt` includes shield damage. `pairHit` records any hit from the first pair. No launch counts as no hit.
- For the spin test, `atV` is speed immediately before admission of the drifting hull. Its signed displacement is the turn request times (y3 − startY). The pass-through control removes only rim collisions for this hull. It still contacts rocks, hub, ships and projectiles. All pre-contact positions and speeds used for the comparison match.

## Runtime and limits

[Timing samples](cost.csv) cover 3,500 measured ticks per variant with nine active ships, after warm-up. In this Node run the median / 95th percentile microseconds for control plus added physics were 46 / 136 round, 34 / 103 notched and 61 / 158 mixed. The host step and player are separate. These are short-run timings on one machine, not Unity frame costs. The host retains dead records and events. A production endless fight needs bounded retention.

The body is a toy bearing. The protected approach has a geometric width but no simulated incoming fleet. The value of the exit was tested with real arriving ships. The timing and activation checks establish what the controller did. They do not establish that a person will read the dash, enjoy the turn or care about five units of displacement.

