# Shared sight and Bastion tests

[Report](../round6.md) · [Measurements with deaths by source](measurements.md) · [Blind comparison](blind.png) · [Pilot replay](pilot.html) · [Timing figure](front.png)

## Calling the shared sky

[The sky](../../petri/sky.mjs) has no imports beyond Petri. Give it the existing world and one entry per crew. A team can be a list of ships or a function returning the current roster. Register a ship in only one crew. Separate crews may have the same side. The host owns landings, input, flares, homes and the physical world.

```js
import { createSky } from './petri/sky.mjs';

const sky = createSky(w, [
  { team: guards, brain: defenders },
  { team: scouts, brain: watchers, player: true, sight: (w, s, q) => inCone(s, q) },
]);

function tick() {
  sky.act();
  sky.step();
}
```

If the host already calls `step(w)`, keep that one step and omit `sky.step()`. Call `sky.observe()` immediately afterward to make the reports available to the host. Otherwise the next `act()` does it. Observe before teleporting, replacing a ship or changing input. Do not run the old sight injection too.

For the three actual actors, use [wire](crews.mjs) with `{w, crews, hatches}`. The crew entries also have a lowercase name. This supplies Veil's forward cone, the live player's separate identity and the [Bastion score](cover.mjs) over all hostile bearings. The default has no survival price and no reachable-set extension. The original solo controller is delegated to directly when appropriate. `singleTest` in the ablations explicitly opts into the modified score against one pilot. `rockSight: true` permits sight through fixtures. The landing, Trawl and score clock belong to the caller.

### One sight history per observer and target

- A 70-unit, uncloaked, rock-clear check refreshes every five ticks at the observer's core offset. Capture follows physics and uses the core's timestamp. An optional `sight(w, s, target)` can further restrict a sighting. Each pair has its own sample queue. The ordinary `perceive` routine consumes samples after the observer's actual delay, 0.28 s for a rival and 0.42 s for a minion. It extrapolates for at most 1.5 s.
- During the brain call, `w.contacts(s)` gives that observer's mature reports. The same list is available as `sky.contacts(s)`. A report includes id, world side, age, projected pose, original delayed sample, weapon and the current visibility flag. Hidden tracks remember their last sample just as the core does. Only visible contacts appear in the crew's shared list of foreign bodies. Fixtures and salvage remain physical props.
- A conventional pilot gets its own nearest visible report in the single-target fields, with deterministic ties. An optional `select(s, contacts, w)` chooses another report. A shared controller is called once for the crew, so it can retain teammate plans. Its legacy `w.hero` is the nearest selected threat to any crew member. With `player: true`, that slot is reserved for the actual player. This prevents Veil from recording another crew's ship both as a tracked object and a succession of unrelated player sightings.
- Each brain sees allies as side 1 while choosing commands. A projected image in the legacy ship list has a local side and its real `worldSide`. The sky restores sides, ship list, player and original line endpoints before physics. It never renumbers ships in physics. Reserve physical side 2 for wrecks under the game bump and healing rules. That special meaning comes from the core.
- Multiple contacts do not automatically rewrite a single-target policy. Each Shoal pilot can aim at its own contact. The historical shared Shoal controller still evaluates pack hostility against one representative. Its shared harm memory can blame the wrong target. A separate per-attacker experiment by the lead is outside these comparisons. Bastion sees a ray bundle for every remembered gun with positive weight. A gun cannot shield its own ray.

[Exact parity](exact.csv) covers 440001–004, all three ordinary and all three shared brains, 500 steps per pair on native side 1 and relabelled side 9. [The test](parity.mjs) compares commands, body state, aim, guns, shots, damage, events, tethers and core sight queues. A preliminary comparison caught a side-1-only heal. The final relabelled test enables all-side healing, without changing physics sides. [The sensor test](tracks.mjs) compared 1,785 mature reports on 440021 with independent core queues, including a cloaked target, an arrival, death, neutral wreck, ally, cable, target changes and restoration after a thrown exception.

## Which sky started a war?

[The map](arena.mjs) preserves Wonder's three corners and the lead's original sight delivery. It uses four ships per crew, sides 1, 3 and 4, scale 0.55, an inactive player, the home wrecks and a protected body. The middle either has two drifting hulls on Shoal's list, neither hull, or the same two ignored by Shoal. The [runner](wars.mjs) counts a meeting on the first damage between distinct armed crews, with weapon-only and specific pair counts too. The 180-second clock keeps running. The loose objects have the same vulnerability as in the reference sky.

| Maps | Old delivery of sight | Per-observer histories |
|---|---|---|
| 445001–048, original collisions | [oldSky](oldSky.csv) | [allSky](allSky.csv) |
| Same maps, game bumps and soft wrecks | [legacyGameSky](legacyGameSky.csv) | [gameSky](gameSky.csv) |

The historical sky and pressure results preceded the new friendly-fire switch. The last four pylon arms and the reachable-set trial use it. The trial reports distinguish the two configurations. [Damage attribution](damage.mjs) uses the immediately preceding hit for each death. The core has no damage-kind field. Terrain has no source, a wreck has a fixture source, and ordinary weapon hits carry the shooter's exact damage. Other ship impacts under the historical law count as hull contact. The wall also matches each lethal gun hit to its projectile segment. Totals reconcile with each ship list.

## What a guard can give

[The deck runner](fort.mjs) measures ten spots on the exposed line every 0.1 s. Integrate the average fraction shaded, capped at 0.9 as in the controller, over 60 s. One whole-deck second means one second times unit average coverage. Subtract the same-frame contribution of the rock and the wreck to measure the additional shade attributable to living guards. The second measurement integrates physical occlusion of the active gun rays, with each ray's original weight. It also depends on where the attackers aim. These are different quantities. A repeated death is within 3.2 units of any earlier guard death on that map.

[Old bumps](wallOld.csv) and [game bumps](wallGame.csv) compare the same 445101–148 starts. Old uses one crew-wide contact. Single retains every observer's history but scores only its nearest bearing. All scores all the active bearings. Gun attribution uses the launch frame. A known attacker has a sample less than three seconds old. In the old delivery the nearest contact to the crew is retained until sight or life is lost. The original sky comparison above instead reselects the nearest each scan, as its reference did.

### Pricing survival

The [first estimate](life.mjs) keeps each currently visible barrel fixed. At the current and candidate positions, sum the nominal damage rates whose paths reach the guard before a blocker. For an effective hit pool B and incoming damage rate D, the guard can work for B/D seconds. With the existing eight-second discount H, its marginal contribution to shade has weight 1 − exp(−B/(HD)). The weight is one when D is zero.

The selected estimate uses the same 0.22-radian uncertainty as a protected hatch. The contribution of this living body alone is multiplied by

```
exp(−integral of D(t)/B on the trip) × B/(B + H D at the destination)
```

The first factor uses three midpoint samples of the path. The second is the integral of survival exp(−Dt/B) against the original exponential discount. The rate for a magazine includes reload. We left all candidate destinations, thrust, steering, ordinary firing and the value of a guard-independent obstruction unchanged.

Opus's [Veil](../../opus/brains/veil4.mjs) at 533401–448 estimates survival over two seconds as exp(−expected incoming damage / B). A barrel's nominal rate is weighted by a 0.5-radian Gaussian, a distance factor 1/(1 + (range/30)²), range cutoff and rock clearance. If a look has value L and a perfect look F, its contribution is pL − (1−p)F. Losing the ability to make the next look is a second cost. [The transfer](transfer.csv) tests the corresponding loss of one currently exposed hatch as well as the two-second estimate alone. A body's shadow can cover multiple rays, so the normalization is an analogy. This is not a claim of numerical equivalence.

| Seeds | Files | Purpose |
|---|---|---|
| 440151–153, 440201–212, 440251–266 | [Smoke](wallSmoke.csv), [first](firstLife.csv), [selection](methods.csv) | Select one travel and survival model |
| 445301–348 | [Held maps](lifetime.csv), [shot and departure events](lifetime.jsonl) | Ordinary coverage, selected estimate, constant barrel and ordinary combat |
| 445401–412 | [Blind sheet](blind.png), [guesses](../../lead/r6_guesses.json), [key](blind-key.json) | Each pair shares a start. Ten seconds. The judge knew the question. |
| 445601–648 | [Crossed estimates](transfer.csv) | Two-second and eight-second survival, with and without the lost opportunity |

[Return events](episodes.mjs) require the same live guard to cover a sample for 0.5 s, leave it unguarded for at least 0.5 s with a gun aimed there at departure, then cover it for another 0.5 s within eight seconds. The gun must remain alive and turn off that bearing. The stricter count checks planner marks. [The counterfactual](retakes.mjs) changes only the reported direction of the implicated gun after departure. The actual gun can turn and fire. The [example](return.png) is selected and unusually clear. It does not establish a general response.

## Aiming, shooting, transporting

[The pointing experiment](point.mjs) keeps one pilot near a fixed starting position about 24 units out. Orders lag 300 ms, with a 5° error drawn every 100 ms, rounded thrust keys and an accidental 160 ms strafe every five seconds. Live guns, no player shots. The same physical angle determines which end counts even if the brain reads the bearing backward. A full opening requires both outer samples to receive at most half shade together for half a second. The [ballistic check](barrel.mjs) replays each possible single shot from the actual moving muzzle against the moving bodies and the aimed 1.2-unit target disc. It is a check of physical access, not proof that a pilot times a volley correctly.

[The independent launcher](relay.mjs) has no attack policy. It is an unarmed mechanical fixture, outside the 26-unit shadow length, with a real Trawl that casts at 5.5 s and throws at 6.2. The pilot stands separately and never fires. Compare a mass-800 wreck thrown on the perpendicular with a ValisMinion body thrown from five units farther out to the side. A second copy of the launched state coasts on the same drag and cap. A clean delivery requires the real trajectory to match it within 10⁻⁶ through the whole crossing, center within 1.2 units of the specified hatch and pilot alive at clearance. The trial establishes a mechanical assist, not a motive for another faction to launch cargo.

[The hatch job](job.mjs) uses the Opus hands, including trigger and movement delay, sight error, target loss, weapon heat and brushed keys. In the stare policy the pilot waits for a clear centerline for 0.1 s after at least half a second of aiming and then closes to five units while firing. The bypass aims for x = ±15. The guard-first pilot uses the ordinary 26-unit combat controller until no guard remains or stray rounds have already finished the job. The exit is y ≤ −35. The player must remain alive. All attempts count.

| Maps | Files |
|---|---|
| 438301–364, 438501–564 | [Original brick arms and both collision treatments](contacts.csv), with [exact replay assertions](bricks.mjs) |
| 440301–312, 445501–548 | [Practice](pointTry.csv), [pointing](pointer.csv), [ballistic access](beam.csv) |
| 440501–512, 445801–848 | [Route practice](jobTry.csv), [outer hatch](hatch.csv) |
| 440601–616, 440631–646, 445901–948 | [Timing](throwTry.csv), [geometry](throwShape.csv), [soft](relaySoft.csv), [rock-like](relayRock.csv) |
| 446001–048 | [Two ends](wings.csv), [unavailable or missing wreck](unclaimed.csv) |
| 446101–148 | [Fast](returnLeg.csv), [braking](braking.csv), [stationary](atRest.csv) |

[The end comparison](spread.mjs) pairs both aim directions on each map and averages them before resampling. Quiet measurements mute guard triggers. The first five seconds agree with live weapons. [The exit test](returnleg.mjs) records where the pilot actually crosses. It tests a lane of one pilot radius from y = 0 to 9. Only an unblocked half second followed by an obstructed half second counts as closing. The fast pilot overshoots while braking. The slow entry and stationary controls distinguish getting inside from leaving. The cut-thrust and removed-guard comparisons intervene only after the crossing.

## The corrected pylon

The target and its damage rule come from the game's `StrongpointPylon` in `Substrate/Sectors/Elements/Phases`. The geometry and 240 health were frozen before running. Place its center at (0, −4.5) with the front rim tangent to the original deck. It is a single protected body with the existing three sample points. A very large mass approximates the static collider. Its own side cannot damage it. Each actual 24-damage hit counts once. The body disappears at zero without healing the player.

The [shot step](shot-step.mjs) reproduces the Petri step with one extra projectile-intersection test. It compares exact entry distances in the current 20 ms segment so a solid body in front prevents a target hit and a solid body behind cannot absorb it first. [The checks](check-job.mjs) reproduce 1,500 core steps, four blocker orders and 640 Opus aim and trigger decisions. They also check ten hits, friendly pylon immunity, no heal and full damage to an interposed ally. The core and copied step both preserve the original behavior until friendly fire is requested.

[Provisional results](pylon.csv) and [isolation controls](pillarControls.csv) treated the pylon as an obstacle to sight. They also stopped allied fire for free. The previous sight-loss interpretation is withdrawn. The [corrected four arms](finalPylon.csv) on 446201–248 use ordinary guards, rock-only line of sight, game bumps, soft wrecks, all-side heals and full friendly fire. The [tape writer](lateeye.mjs) records true projectile segments, commanded destinations, available perceptions and actual bodies before each decision.

### Timing and geometry

Rear means that the firing pilot crossed the plane through the pylon center, y < −4.5. The time origin for a guard is its first replanning tick with a gun ray and a projected pilot behind that plane. This may precede the crossing. Separate columns start at the geometric crossing and at the first mature sample physically taken behind the plane. For each shot the most optimistic guard wins. The result is a lower bound on time needed to touch any part of the eventual projectile segment. It grants advance knowledge of that segment and ignores obstacles other than the pylon.

1. With q = 1/(1 + drag × dt) and u = (1 − qⁿ)/drag, coast ends at x₀ + u v₀. Grant simultaneous maximum thrust and strafe in any direction, with magnitude A = hypot(forward thrust, maximum strafe)/mass. The reachable center is within A dt/(1−q) × (n dt − u) of coast. Projection onto the speed cap cannot expand this distance. External pushes are excluded.
2. A guard of radius r must remain outside the circle of radius D = 4.5 + r. Expand the shot's angular interval by asin(r/D) on each side. This gives a necessary sector for an interception. At initial center distance L, let θ be the remaining angle to its nearest edge. If θ ≤ acos(D/L), the shortest path into that sector has length L sin θ. Otherwise it is a tangent and an arc of total length sqrt(L²−D²) + D(θ−acos(D/L)). For an initial numerical overlap use D no larger than L. Sum the fastest possible speed each tick under cap and drag. The first tick satisfying both necessary bounds defines the optimistic arrival.
3. [The independent check](proof.py) repeats that calculation using a velocity recurrence and a separately derived tangent construction. Both agree on all 770 rear shot paths. A positive lag rules out arriving by flight alone under those assumptions. A nonpositive lag is inconclusive.
4. At each actual projectile step, a guard center must fit in the capsule of the shot segment dilated by its radius and outside the pylon and player discs expanded by that same radius. The smallest guard has radius 1.3. Any fitting larger disc could contain such a smaller disc covering the same point. The first calculation conservatively keeps any ambiguous spatial box. The exact check maximizes the lesser of the squared clearances on each capsule edge and cap. An interior feasible point can move to the boundary along a direction away from both obstruction centers. On straight edges the maximum is at an endpoint or an equality of clearances. On circular caps test those endpoints, equality angles and extrema of each clearance. This tightened the final no-fit count from at least 90 to 91 of 96. Giving both contacts 0.05 units of slack still excludes 88. Only the actual pilot and pylon constrain this test.
5. A rear commitment is a contiguous run of commands to place the guard's own hull behind the diameter. Changing the target within that half still counts as one run. [Complete orders](orders.csv) include commands begun before the crossing. [The within-window records](posts.csv) clip the same groups to the rear phase. Time to a station is the earliest optimistic arrival within one guard radius of its initial mark. A changed order need not represent an error. The physical shortfall concerns a fixed mark, not an opinion about every replan.

[All 96 trials](lateTrials.csv) · [Shot windows](shotWindows.csv) · [Independent fit checks](fitCheck.csv) · [Timing analysis](lateness.py) · [Chart source](front.py)

### One reachable-set attempt

[The sampler](reach.mjs) propagates a pilot for 85 steps using the core's drag, yaw servo, inertia, speed cap and acceleration. It tests 64 world bearings under four legal steering patterns covering full-axis, proportional, fixed-facing and target-facing steering. Sample every 60 ms and at the end. A floor cell one pilot diameter across receives one vote however many paths cross it. The pylon and rocks deflect the trajectories. Mobile traffic, damage, boost and a final turn to align the muzzle are outside the approximation.

Every occupied cell is treated as a possible firing origin aimed at the pylon. For computational cost, collect the cells in 32 angular sectors and use the sampled position nearest each sector's mean weighted by the fraction of cells it contains. This is quadrature over a sampled reachable area. It does not enumerate every physically attainable state. The original rays, light, trigger, mark candidates and item handling are unchanged. The opposite control rotates the same weighted origins by π. The near-sector metric measures the angular interval between adjacent guard centers, with the pilot within 18 units. It does not subtract hull widths.

Practice 441001–002. For the [blind stills](shape.png), 441021 was the first eligible map with clear sight and no starting overlap. Time was four seconds in both arms. The player at y = 50 or 8 held aim without firing. The [key](shape-key.json) includes the raw footprints. [Score](ring.mjs) on 447001–048, [18°](ring18.csv) and [4°](ring4.csv). The acceptance rule was twelve fewer 18° bypass exits than ordinary, without a comparable change under the opposite control. The candidate failed. There was no second attempt.

## Reproduction

Run from this folder with Node and Python with NumPy and Pillow. The shared files can be used in the browser. The batch harnesses are headless. Supply an unused output name because raw rows and their JSON specifications are protected against overwrites. Here are the analysis commands for the saved runs.

```sh
node --import ../low.mjs tracks.mjs
node --import ../low.mjs check-job.mjs
python -B lateness.py
python -B proof.py
python -B close.py
python -B front.py
python -B pilot_render.py
python -B tables.py
python -B results.py oldSky allSky legacyGameSky gameSky wallOld wallGame lifetime transfer
```

To regenerate a data set in a clean copy, use its adjacent JSON for start, count and options. For example, `node --import ../low.mjs wars.mjs repeat 445001 48 all 1,0,2 180 game` replays the game-bump sky. Use the unmodified environment for the historical batches. The current core also accepts environment overrides. [The pressure records](lifetime.jsonl) and [selected counterfactual film data](retakes.json) contain only simulated observations.

The incomplete practice parity trace stopped at the side-specific healing discrepancy. The earlier `parity.csv` used temporary side normalization during solo physics. Only [exact.csv](exact.csv) is evidence for the released adapter. [legacy.csv](legacy.csv) is a single-start check stopped when death-source recording was added. The scored comparisons use [oldSky.csv](oldSky.csv) and the corresponding complete 48-map blocks.
