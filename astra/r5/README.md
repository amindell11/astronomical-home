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

