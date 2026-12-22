# Two tests of Bastion

[Verdict](../round5.md) · [Working crew](../brains/bastion.mjs) · [Round-four physics](../r4/README.md)

## The isolated approach

The pilot starts 87 units from a single hatch with four guards nearby. The guns on both sides are silent. The target is an exact point. I count a touch if the pilot's 1.2-unit radius overlaps it at a 20 ms simulation sample. A separate comparison uses three cumulative seconds inside the seven-unit circle. The actor receives no radius, no task clock and no signal for completing either job.

The two pilots get the same initial velocity and the same desired world-space acceleration. One uses forward thrust and the other reverse. Both are limited to the weaker engine along the nose. Movement and aim orders lag by 300 ms, with 5° of Gaussian mouse error sampled every 100 ms. Launch speed is 20 units/s. The recorded speed on passing 60 units was 20.00 for both. Once someone collides, their trajectories are free to diverge. The `power` control restores full forward acceleration, keeping that same approach speed.

The clock runs for an additional 15 s after an unopposed crossing would have reached the center. A bounce requires inward speed to change sign during a hull contact outside the seven-unit circle. A small deflection alone does not count. The velocity-only control replaces the observed muzzle direction by heading along the measured velocity. The all-directions control makes the threat independent of heading. Both preserve the sensitive targets, exposure calculation and movement.

### What changed in the candidate

Round four estimates gun-line uncertainty from the distance to the protected point. I instead evaluated a widening fan from the muzzle. A guard near the muzzle can cover more of that angular spread. This is a model of the directions a dangerous gun could cover, not an exact hit probability conditional on a shot landing on a point.

The candidate samples four projected sightings spanning 1.5 s. For lateral offset d, blocker radius r and spread g, its estimate of the blocked fraction is

```
F(z) = z / sqrt(z² + g²)
B = (F(r + d) + F(r − d)) / 2
g = 0.42 + 0.065 × distance along the ray from the shooter
```

This is the mass of a symmetric distribution with tails, integrated over the silhouette. It reduces the original flat region in which a shield covers everything and has no reason to move. The finite reach estimate projects a teammate toward its announced position over 1.5 s using its current velocity and maximum forward acceleration. For a new move the same geometry is scored two parts at that reachable position to one at the destination. The planner considers several places along the ray, including the nearest non-overlapping position to the shooter. It has no reward for impact, no exclusion radius, no orders for a particular ship and no extra thrust. The copied actor lives here so that the accepted round-four actor is unchanged.

### Checks and failure cases

[The first practice manifests](first.json) and [longer trial](persist.json) shared the pilot's requested speed with the crew. This was caught during development. The corrected controller takes `squadSpeed` separately. To reproduce either early file, also pass its pilot speed as `squadSpeed`. Neither is an estimate of the final effect. The original shared job never inherited this setting.

[The reach calculation](bound.mjs) gives every ship the entire combined thrust and strafe magnitude pointed in the best possible direction every step. It assumes a stationary start at the instant permission to react becomes available, ignores yaw costs and omits obstacles. It sums the fastest possible travel chords after drag and the ordinary cap. Add the two hull radii, test intersection with every sampled point of the unopposed incoming flight before it enters, and take the most favorable result across the crew. A positive remaining gap means even that optimistic radial bound fell short. Earlier patrol movement or an external collision can change that premise. It is a conditional limit, not a ban on interception.

For the [blind sheet](before.png) every blue ship is flying forward. I used the first six qualifying bounces and six non-bounces in a fresh 128-map block, shuffled. The image is frozen at 25 units, excludes earlier contacts and contains no trails. The question is whether the inward velocity reverses in the next 0.8 s. This is a balanced discrimination test, not a measure of how often bounces happen.

## Shared course and crossing

[The route runner](route.mjs) imports the lead's map and pilots but supplies the candidate to the Bastion seat. The same stops, approaches, loose hulls, ammunition settings, reinforcement clock and ending apply. This comparison uses the lead's own delay wrapper. It delays thrust and trigger but leaves yaw immediate. The two pilots on this course are not speed matched. The controlled one-hatch comparison is the speed match.

The first Trawl move repeats the passed round-four crossing. One hook is followed by one second of thrust and a wait for the cable to expire. The claim requires a full second in deep shade below three units/s. `stay` requires both bodies alive and shelter throughout nearly all of the last three seconds. The no-push control changes what the crew may move after release. The bar was at least 76 successful ferries out of 80 and at least ten correct blind calls out of twelve. The crew has to pass both.

| Maps | Data | Use |
|---|---|---|
| 431001–040, 431051–082 | [First pass](first.csv), [retries](persist.csv) | Early coupled speed settings |
| 431101–110, 431121–160 | [Three stops](common.csv), [matched approach](camera.csv) | Camera geometry |
| 431201–264 | [Reach bound](bound.csv) | Starting positions |
| 431271–302, 431311–328, 431351–358 | [Reach](commitment.csv), [ferry](cargoPractice.csv), [route](earlyRun.csv) | Select one partial candidate |
| 431401–436, 431451–458 | [Wide target](rim.csv), [route](deck.csv) | A 12-unit exposed surface. The exploratory route sweep ended after the three main arms to prioritize the blind and ferry checks. The incomplete extra arms are not used. |
| 435001–128 | [Physical touch](direct.csv) | Both directions on all 128 maps |
| 435201–232 | [Course](circuit.csv) | Same three-stop task as the lead |
| 435301–380 | [Trawl](ferry.csv) | Independent 80-map check |
| 435401–528 | [Eligible snapshots](opportunity.csv) | Still prediction, calls made before the key |

No tuning maps overlap the lead's table or the held-out blocks. The comparisons pair steering alternatives within a map. Intervals use 10,000 resamples of whole maps with replacement.

## One unpowered body and two crews

The [scene](sector.mjs) uses the accepted [Bastion controller](../r4/shared.mjs), [Neon's shared Shoal adapter](../../neon/brains/shoal_shared.mjs), and a single Petri integrator. The station's rock at (−15, 9) has radius 5. The pile at (21.5, 0) has radius 10.5. Their near edges are at roughly equal travel distances from the initial hull. Three ships of each kind start in opposite arcs. Both solo controls keep exactly the corresponding positions, ship IDs and aim streams from the joint scene. The one unpowered hull has mass 800 and radius 1.6. It retains momentum and blocks physical shots. There is no phase change or removal on arrival.

A side can see an opposing ship when one of its ships has range and a clear sightline. Petri originally has only one target per crew. I give each crew the closest visible opponent when it needs a new one. It retains that contact until death or loss of sight. Each ship aims from its own delayed samples. Re-selecting the nearest every scan is a control. The same health, thrust, armor and imperfect aim apply in all arms. The inactive player is outside the field and cannot interact with the crews. When present the pilot is another possible target. The controllers and target adapter have no instruction to fight over the wreck.

For the no-interest control, neither planner receives a demand to cover or tow the hull. Since their other motivations can leave them passive, there is a second control with the ordinary enemy combat controllers and the same physical prop. In the quiet version the crews ignore one another as hostile shooters. The no-fire check retains perception and movement, suppressing only the trigger. The early free-cable sensitivity allows a Bastion pilot to plan a push while a Shoal rope is attached. The primary version uses the original attached-body interpretation. Physical impacts are always possible.

A shade visit requires less than 10% light through the rock alone. A pile visit requires the center within the salvage radius less 0.8, following Shoal's test. A continuous second of either counts as a claim. A handover requires successive claims by different sides. Re-entering the same home counts as another visit. The loss counter excludes the prize and player. An unclaimed or destroyed hull has no claimant. The mean and median time-to-claim calculations always exclude runs that never earned a claim. A moving hull counts as still only if its entire path over the preceding ten seconds is shorter than its 3.2-unit diameter.

| Maps | Data | Question |
|---|---|---|
| 432001, 432011–016 | [First runs](firstPull.csv) | Development and scene check |
| 436001–032 | [Fragile hull](rivals.csv), [durability repeat](heavy.csv) | What happens before and after destruction would have occurred? |
| 436101–112 | [Blind tracks](tracks.png) | Two wants or the same ships just fighting? A dot each second, a hollow endpoint for a dead ship. Stop at first claim, destruction or the clock. |
| 432041–050, 436201–248 | [Practice](firstPlayer.csv), [player test](turn.csv) | Can a player keep a fragile hull alive in the pile? Neither of the two selected maneuvers did it at 60 s. |
| 436401–432 | [Durable wreck](wreck.csv) | Fresh starts. Use the common table's million-hit-point prop at 60 and 90 s. |
| 432101–112, 432131–146 | [First passage](snatch.csv), [aligned start](approach.csv) | Practice settings and hook timing |
| 436501–548 | [Player passage](escape.csv), [guaranteed hook](attached.csv) | Does throwing it at the other side save health or help take the wreck? |

The fresh player enters after seven seconds in the lane of the wreck's observed position. The pilot is 25 units to the south and must pass 32 units beyond it, with a 15-unit tolerance to either side and 14 seconds on the clock. The lane stays fixed on arrival. Trigger when the hull comes within 15 units. The player has 300 ms of lag, 5° aim noise and rounded thrust keys. The Trawl uses the same code as the crossing. The second press is requested six tenths of a second after the hook input and aims at the opposite home. If the hook hits another hull that body is what gets thrown. All launches count. The sham requests the same aim without firing. The retrieval pilot must actually have hooked the prize and get both bodies through. In the additional hook-granted control both pilots start eleven units from the prize. No active player uses the laser in these trials.


## The exposed stern

[The sit runner](sit.mjs) uses the lead's single-stop job, with overlapping arrivals, 8 seconds inside radius 7 and up to 150 seconds to exit. Each pair shares a seed. The original table halves the laser to 12 damage. The 4° and 18° pilots have the full 24, 300 ms of aim history and an accidental 160 ms strafe every five seconds. The two angular settings describe the simulation. They are not measurements of player skill. Rates equal total hits or kills divided by total flight time, including unsuccessful flights.

The ordinary pilot stays near 26 units against ships without welded armor. The flank pilot sees an empty weld record. The mirror sees the same record and the opposite heading, leaving the target's true body, health and gun intact. An independent pair requests the rear and front at 26 units. The [stern comparison](backs.mjs) gives each guard the same extra target on each other guard's rear rim. Its matched control uses the forward rim. The planner still sees the original three fixed hatches.

A planned block is a mark inside a live ship radius of the segment between the gun and the target. Actual coverage uses the real guard's position. The [event replay](late.mjs) starts on an open rear gun line with a planned block and tracks that victim until the gun leaves alignment, rear aspect is lost, a rock intervenes, range is lost or the victim dies. It checks the original flight summary before writing any event. A late arrival is measured against the moving geometric line for one more second. A planned destination alone never counts as an arrival.

Let q = 1/(1 + drag × dt) and u = (1 − qⁿ)/drag. With the same impulses as the ordinary 20 ms integrator, the coast prediction after n steps is x₀ + u v₀. Give the helper every possible acceleration direction and magnitude A = hypot(max(forward, reverse), maxStrafe)/mass. The sum of weighted acceleration impulses bounds displacement about that coast by A dt/(1 − q) × (n dt − u). Projection onto the speed cap cannot increase this bound. Test the resulting disc plus the helper's radius against the actual moving line. External collisions can violate that free-flight premise. This is an optimistic reach test, not an alternative controller.

| Maps | Rows | Purpose |
|---|---|---|
| 437001–032 | [Close pair and hunter](follow.csv), [26-unit pair](equalRange.csv), [rim positions](shoulder.csv) | Accurate table aim, half gun |
| 437001–032 | [4°](fullFour.csv), [18°](fullEighteen.csv) | Full gun and delayed hands |
| 437001–016 | [Extra rim, full gun](rearRepeat.csv), [opportunities](promises.csv) | Matched subset |
| 437001–032 | [Old half gun](calibrated.csv) | Superseded. Only the two complete 4° arms are described. Incomplete screening arms here and in [rearHands](rearHands.csv) are excluded. |

## A wall with an actual hole

The four defenders start at x near ±3.22 and ±6.45, y near 4. The deck spans x = −6 to +6 on y = 0, with ten equally spaced samples. The inert radius-1.6, mass-800 hull starts at (0, 4). It is a possible blocker. It is not itself a request for protection in this scene. A projected contact can earn credit only by reducing exposure at a hatch. The actor plans again every seven ticks. An occupied tow line prevents a deliberate push while the body remains collision solid. The trial rock at (−15, 9) leaves both ends open.

The [opening test](wall.mjs) counts clearance for the entire pilot radius on the central segment from y = 0 through 9. A live replacement must overlap the centerline from above within 12 units. The ten-second window starts after the initial half-unit displacement. The empty hole starts its clock immediately. The outside comparison moves both the worksite and wreck 25 units south. The [blind sheet](watch.png) shows only Bastion motion. The [calls](../../lead/wall_guesses.json) preceded the key.

The [causal replays](diagnose.mjs) first record the real wreck and Shoal ships, including which frames allow a push. Each ghost run shows the identical recorded samples to the guards. Ghosts exert neither contact forces nor shot damage on them. The guards retain their own flight limits and mutual collisions. Other than the live original, the runs isolate whether seeing these bodies suffices. Two guards farther than ten units from the nearest point of the deck for half a second count as leaving. A return requires three within eight units for a continuous second. Times among returners omit those never observed returning. The ten-second maximum number away and the continuous-departure criterion answer different questions.

The threat audit replays the original 32 live maps and connects every fatal gun hit to an actual emitted projectile. Both the projectile segment and shooter must match. It recomputes every decision's sampled gun threat. Only one hostile is passed in as the current target, retained while alive and visible to some crew member. Other hostile ships can screen shots but their guns generate no extra rays. Target visibility, deck threat and gun permission are separate. In the original experiment Bastion are side 1. Another host using different numbers must take account of the three side-1 tests in [the original planner](../r4/shield.mjs).

| Maps | Rows | Question |
|---|---|---|
| 434001–012, 434031–042 | [Plug](plug.csv), [run through](driveGap.csv) | Setup and steering practice |
| 438001–048 | [Actual moving hole](opening.csv) | The first player version tried to touch a point while boosting. It did worse after a throw, 12/48 versus 25/48 in the direct comparison with both crews present. This is a different job from banking time. |
| 438051–062 | [Quiet tracks](watch-key.json), [paired replay](rob.csv) | Alternate display and all twelve starts with the plug installed |
| 438201–232 | [Quiet](shadowOnly.csv), [weapons](weapons.csv), [losses](causes.csv), [launch and impact](atDeath.csv) | Fresh matched motion, causal replays, fatal trajectories |
| 438301–364 | [Stay and exit](heist.csv), [no push](planDenied.csv), [two bodies](twinPower.csv), [charge transit](costRaid.csv) | No pilot laser |
| 438401–448 | [Forty seconds](return40.csv), [full player engines](free40.csv), [charge transit](cost40.csv) | Same deck and same pilots |
| 434201–220, 434241–264, 434281–296 | [First routes](shotsPractice.csv), [second](routePractice.csv), [last](finalPractice.csv) | Select the three-hit pilots before scoring |
| 438501–564 | [Non-tow controls](laser.csv), [full-engine throws](engines.csv), [charge transit](costGun.csv) | Actual shots with no ship damage |

## Reproduce the player jobs

The [no-fire pilot](raid.mjs) starts at (0, 18) facing the hatch. It requests a hook at zero, throws toward a point 24 units to the right of the wreck at 0.7 seconds and starts flying in at 1.1. The sham keeps the cursor motion and wait. The direct pilot advances immediately. The loose comparison places the wreck at (25, 4) and keeps the pilot fixed. This makes the hook harder. The second test keeps both bodies present and switches which one the pilot aims at. The guard treats both as valid cover. The no-push test leaves the object physical but removes it from the push candidates. Every entry counts, including hooked guards or missed throws.

Orders update every 100 ms. Delayed orders take 300 ms to apply, with Gaussian 5° aim error and an alternating 160 ms strafe starting at zero then every five seconds. Both input profiles round thrust and strafe. The pilot needs eight cumulative seconds at a range below seven, then y ≤ −35 alive within 26 seconds. The raw accumulator can show 8.02 because it crosses the floating-point threshold on the next simulation tick. Banked time in the report stops at 8.00.

The [laser job](breach.mjs) replaces the stay with three hits anywhere on the central disc of radius 1.2. It retains the same clock and exit. The real projectiles use the Vanguard muzzle, inherited motion, speed, range, heat and cooldown. Each shot stops on first contact with the hatch, a hull or a rock. Shots have zero ship damage. [Six checks](checkshots.mjs) cover range, a miss and blockers before and behind the hatch. All the pilot's hits are hatch hits. Trials include the time spent reaching the wall and leaving. A direct pilot seeks a stop five units beyond the hatch. The central reverse pilot starts facing away and requests the turn at y = 3 or five seconds. The wide reverse route aims around x = 14 and turns at y = 4 or five seconds. The forward bypass aims for x = 12. The targets used for steering are not constraints on the integrated path.

The Trawl in the game slows the target's engines. The shooter keeps full thrust. The primary round-four [winch manifest](../r4/winch.json) already has this behavior. Its separate half arm is a sensitivity. During round five the practice routes and first laser and return batches inadvertently reduced shooter thrust. The original manifests now make that setting explicit. The selected pilots stayed frozen. For the final numbers, overlay [engines](engines.csv) on [laser](laser.csv) by variant and [free40](free40.csv) on [return40](return40.csv). All unaffected rows are retained. The original [heist](heist.csv) uses full player thrust. Discard [powerTow](powerTow.csv) and [twins](twins.csv) in favor of the full-engine comparisons above.

## What counts as a repair

The [40-second runner](fetch.mjs) keeps the same cold hull throughout. The central area is sampled at x = −1.04, 0, +1.04 with three light directions per point. Shade comes from that body alone. Less than 50% shade for 0.5 seconds establishes a loss. At least 50% for a second thereafter establishes a return. For a stable repair the hull must give that shade at less than one unit/s for the entire last three seconds. The extra physical check tests |x| < 1.6 and 0 < y < 9 at 40 seconds. A tighter check uses a 1.6-unit circle around (0, 4). The broader measure counts either the central patch or an individual deck sample covered throughout the final window. These tests differ because the patch and point samples use different rays. The measured full path over the final ten seconds identifies motion even when a hull ends near its starting point.

The throw pilot uses the no-fire job until death, exit or the time limit. The fly-away pilot uses the same initial throw, then goes north at 1.4 seconds. Drift means an initial velocity (6, 0) or (6, 6) with no additional impulse. Quiet suppresses hostile sensing. Silent retains it and mutes triggers. Empty pilot fields are inapplicable. A no-push control still permits collision impulses.

### Charging the trip

Let C denote weighted blocked light and gunfire, using the original saturation and blur of each ray. A destination reached at time T normally earns exp(−T / 8) × (C(T) − C(0)). The [alternate planner](charged.mjs) also includes the integral of (C(t) − C(0)) exp(−t / 8) / 8 through the trip. Each segment is sampled at three midpoints. Each sample takes the exact discount mass of its interval. A move uses one straight segment. A shove approaches the forecast contact point then moves the pusher and the body together. Other planned poses stay fixed. This is an approximation of anticipated occupancy, not a simulation of steering around contacts. It does not prevent two helpers relying on the same future coverage. With zero intermediate samples [the audit](costcheck.mjs) reproduces six original records exactly. No released controller changed.

## Checking the files

Run from this directory with Node and Python with NumPy. The analysis scripts read the saved CSVs. The frame exporters check their selected trajectories against source rows. Use a fresh output name for a batch. Manifests record the seed start, count, per-arm options and any common options.

```sh
python -B held.py
python -B scoreboard.py
python -B gap.py
python -B report.py
node --import ../low.mjs checkshots.mjs
node --import ../low.mjs costcheck.mjs
node --import ../low.mjs routes.mjs
python -B render.py
```

One paired laser replay from the scored block, with full shooter power and no changed world settings, can be made with the following command.

```sh
node --import ../low.mjs breach.mjs example 438501 1 '{"plug":{"move":"throw","stop":-5},"around":{"edge":12,"stop":-5,"k":1.45}}' '{"half":false}'
```

The [trial summary](report.py) checks pairings, both versions of the fatal-shot records and returns given correct hooks. All intervals resample entire matched seeds 10,000 times.
