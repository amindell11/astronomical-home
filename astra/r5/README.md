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

For the no-interest control, neither planner receives a demand to cover or tow the hull. Since their other motivations can leave them passive, there is a second control with the ordinary enemy combat controllers and the same physical prop. In the quiet version the crews do not respond to one another as hostile shooters. The no-fire check retains perception and movement, suppressing only the trigger. The early free-cable sensitivity allows a Bastion pilot to plan a push while a Shoal rope is attached. The primary version uses the original attached-body interpretation. Physical impacts are always possible.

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

