# One crew, one exposure calculation

[What happened](../round4.md) · [Recorded flights](replay.html) · [Brain](../brains/bastion.mjs) · [Shared-world adapter](shared.mjs)

## Flying it

Choose **Bastion · The crossing** in Petri. A white diamond marks your powerless ferry. The orange diamond appears if a captain loses propulsion. A mint ring means the whole radiator is receiving less than one tenth of open sunlight. The two blue edges mark the destination, the deep shadow under the right rock.

Point the cursor at the ferry and press E. Turn to the right and use the main engine for about one second, then coast. If the hull reaches the far half, see what happens when the cable expires. Pressing E a second time throws at full power. For the bank shot, aim at a guard on the right side of the deck as the ferry passes the middle. The same controls can miss or send it back. To try another hook, the three supply dots under the pilot refill one at a time.

The flight does not stop or grant invulnerability on arrival. The on-screen shelter cue can go out. Tab draws each ship’s proposal, including the contact point and destination if it wants to move a loose object. The ordinary ship count includes the stationary hub. The host's retrospective kill count can miss wrecks because those objects remain in the simulation. The CSV counters use loss events.

The live pilot has full gun strength and ordinary health. Human input is read directly. The 300 ms delay and reduced gun belong to the measurement pilots. The first ten seconds establish the scene as the player arrives. The browser settles the previous physics step on the following callback, so the picture can trail by one tick. Its E key uses the pointer position on the canvas. The five controls supplied by the host remain available.

## What the ships are optimizing

A pilot asks how much light and gunfire would still reach the occupied parts of the deck and every unpowered hull after one move. Each proposed move changes a physical position. The pilot can put its own ship in front, press a loose obstruction into a ray, or press a free distressed body toward a shadow. Ships in tow can still be shielded. The tug controls their position until the line parts.

The steering code in [shield.mjs](shield.mjs) contains no captain, ferry, patrol, regroup, destination, left-versus-right or checkpoint test. There is no rule to prefer the right rock. Powered status, hull radius, bearings and the geometry of the shadow determine what can move, the exposed area and the predicted benefit. A failed captain becomes the same type of physical demand as an untethered ferry. A cold minion wreck is still solid. It keeps its mass, pose and velocity and has a finite second shell. The permanent hub is a fixture.

The pilots use their own delayed Petri sightings of the player. They know the fixed geometry of their site and have radio positions of their own ships, failing hulls and loose equipment. They see the last announced movement targets of other guards. A one-second coast estimate accounts for the motion of loose solids. A stronger shared-intention forecast was explored but left disabled. The actual player is only used for physical occlusion, scoring and the player's own input. The current muzzle direction is inferred from a delayed sighting.

The ten hatches span twelve world units. They are samples on the station, not ten extra ships. Each vulnerable mobile hull contributes three samples across its diameter, weighted by projected area. A light ray attenuates by exp(−0.45 L), where L is the chord through a circular blocker. Transmissions multiply, so two overlapping shields can substitute for a heavier one. A three-direction, three-position calculation measures actual heating. The planner uses a slightly narrowed central ray for speed. [rays.mjs](rays.mjs) holds both. [sky.mjs](sky.mjs) draws the same three directions at screen resolution. The working depth of the light model is 26 units. Disabled radiators take eight damage per second times the excess fraction over 10% light. The deck's hatches are exposure probes and have no health pool.

The gun adds rays from the observed shooter to each sample. Weight falls with observation age, range and the angular error between the observed barrel and that sample. The angular scale is 0.22 radians. The response is a geometric estimate of risk, not a calibrated probability. A projected gun ray has three times the weight of a light ray at full alignment. The reduction in exposed flux is discounted by the estimated travel and contact time over eight seconds. Candidates are recomputed about seven times per second per ship, staggered over the 50 Hz simulation.

This is one *want*, not a claim that one equation drives every actuator. There are hand-written movement candidates, a physical contact controller and a conventional trigger. A ship turns toward the perceived shooter when the largest estimated gun risk exceeds 0.02. It can fire above 0.48 when the ordinary gunner has a clear aligned shot. While pushing it uses the nose for thrust. An enemy that never points at the protected bodies can abuse that. There is no additional self-defense objective.

An unforced moving body with drag d coasts to x + v/d under Petri's discrete update. The steering calculation converts the remaining displacement into a desired change of velocity. The contact controller approaches the side of the body from which a collision would supply that change. Its direction comes from the earlier rescue experiment. The crew never directly sets the velocity of a rescued body.

## Cable fidelity

The test uses the shipped Trawl formulas for the line and throw. The hook travels at 60 units/s plus the component of shooter velocity along the shot, sweeps a radius of 0.35 and has 35 units of reach. A hit measures center distance. A line longer than nine reels at 3.5 units/s down to nine. A closer hook stays short. While taut, force equals 5000 times stretch plus 1800 times signed separation speed, bounded between zero and 14000. Ten units of excess stretch snaps the line. The hooked ship gets half thrust. A powerless hull has no thrust to reduce. The pilot keeps full thrust.

On another press the desired velocity is 30 units/s in the direction from the hooked body to the cursor. The change in velocity is capped at 24000 divided by the body's mass. Aim exactly at the body and the direction falls back to the line away from the shooter. Throwing disables thrust for 0.9 seconds. At 6.5 seconds without a press the line expires with no kick. The lab uses one hook. The playable module provides three shots with sequential six-second replenishment.

The mapping is a Petri approximation. It uses circular ship colliders, the pilot nose as the muzzle offset, a 20 ms step, ordinary speed limits, live blocking hulls and a new persistent disabled-body state. Hooking an asteroid is treated as a miss in this encounter. The asteroid slingshot, weapon mods and effects that would block a hook are absent. Hand-off results establish the move in this simulation. A destroyed ship does not currently leave this persistent target in the game.


## Designs and controls

Every reported paired interval resamples entire maps, never individual ships. Percentages and counts always include unsuccessful starts unless a conditional denominator is given. Exposure is the fraction still reaching a small radiator. Shade is one minus exposure. The non-combat tests preserve Petri damage, weapon heat, movement and collisions. Time zero follows ten seconds of settling when that warm-up is enabled. I describe the controls separately because switching off the crew's wish, switching off pushes and moving a weapon are different interventions.

| Block | Measurements |
|---|---|
| 426201–296 | [Short clock](crossing.csv), [full crossing](crossing30.csv), [today](current30.csv). First hook prototype, attached at the start. A boost released that line. Primary endpoint was always 30 s. The ten-second manifest inherited the development clock, caught before comparing the outcomes. No squad landed in the 960 main 30 s flights. |
| 426321–400 | [Stress tests](hard.csv). One scheduled pair, jitter in burn duration, starting positions, mass, aim, delay and heating. The extra-pair arms preserve their respective ordinary controls. |
| 426501–564 | [Gun direction and failure](sight.csv), [today](nowSight.csv). Silent pilot 22 units to one side and 13 below. The pilot turns in for 13 s then back out. The mirror test traces unobstructed lines from the other side of the deck at the same instant. Direct coverage uses actual circle intersections, independent of the smooth steering score. Captain failure, where prescribed, is a separate intervention at 4 s. |
| 426601–696 | [Ordinary fields](wilderness.csv). Four escorts, one disabled captain, no station or active pilot. Rock density 0.5. A translated patch of Petri's existing rock grid avoids the empty central spawn circle. A separate control uses the ordinary empty center. Nothing is cleared. |
| 427201–232 | [Long fights](relief.csv). After warm-up the pilot fights for 90 s and attempts to leave for 17. [Today's control](nowRelief.csv) uses the first 24 maps. The slow-gun instrumented pilot has enough health to finish. The live and full-gun arms restore normal mortality. |
| 427401–480 | [Trawl](winch.csv). Four intended releases and their matched controls. Full pilot health and 300 ms delay. Main and no-push policies agree until release. They differ only in what the guards may move afterward. Closer hooks use 4 units, the long hook 11, reeling to 9. |
| 427501–532 | [Three passes](passes.csv). The old openings span 25, 20 and 15 units. Start on the widest, observe for 10 s and then disable one minion at 0, 8 and 16 seconds. Fire muted. The line metric is the median of surviving original hulls, including the captain. The arrivals remain in the physics. |
| 427601–624 | [Combat after release](furnace.csv). Fight nearest visible opponents from seconds 8 through 98, then leave. Stop counting if either pilot or ferry dies. The 90 s rate uses only elapsed fighting time. [Damage ledger](casualty.csv) replays these starts and changes the pilot's actions. |
| 427651–698 | [Extra waves](held.csv). Two pairs were pending with a 14 s interval after the original ten-second warm-up. The pilot never fires. This checks a real overlap while the ferry is moving. Other arms test ordinary towing, a reverse-facing pilot, aim error and input delay. |
| 427751–798 | [Moving or placed cover](stone.csv). Mirrored approaches to a loose obstruction. Compare its true movement against removing shot momentum or ignoring the stone in the exposure estimate. The placed version uses a massive object in the same geometry. |

The original death probe used 425551–574, keeping the corpse as a passive solid, making it vanish, or giving it a lateral impulse. At each hatch, weight the response by the share of protection lost on removing the most consequential minion. The contribution of a particular body is the difference in light transmission with and without that body. A nearby hull is not automatically counted as the replacement.

In the ordinary fields a half-unit grid searches for the nearest point within 28 units where the whole disabled ship fits without overlap and one rock by itself gets exposure below 10%. This is an independent measurement, never an input to the squad. It does not guarantee a navigable route. The nearest *center* and nearest *usable shadow* need not coincide. Stable rock cover means more than 95% of the last three seconds below the threshold. The additional ship-cover count uses mean light in that window, comparing the same recorded positions with and without the intervening hulls.

The no-push version still intercepts. The objective-off version removes the steering objective and retains the same nose and trigger calculation. The cold variant also disables counterfire. Today's variant uses Petri's published Bastion approximation. The same bodies, weapons, map and collision rules remain. Results are comparative toy measurements, not runtime estimates for the shipping game.

## Other files

[blind.mjs](blind.mjs) generates the label-free brightness panels, 425701–712. The white marker is a whole hull. [flight.mjs](flight.mjs) records the separate moving-versus-covering visual test on maps 427431–442 at 10.6 s, before the usual delivery time. The white dot and the preceding 2.2 seconds of movement are shown. Read [the sheet](flight.png) before the key. [The sequence](flight-sequence.png) compares the same map with and without permission to move a loose body.

Development blocks are 425201–208 (trial), 211–230 (start), 241–264 (injured), 271–290 (safe), 301–324 (heat), 331–354 (volume), 361–380 (coast), 391–406 (ride), 421–436 (arc), 451–470 (letgo), 481–500 (pulse), 511–534 (dark), 551–574 (cover), 581–600 (release), 611–628 (pilotStone), 641–664 (settle), 721–736 (trawlDev) and 751–768 (throwDev), all with the 425 prefix. Their manifests and raw results preserve preliminary designs and failures. They are not independent confirmations of the chosen settings.

## Reproduction

Run from this directory. Node has no package dependencies. The Python summaries and plots use NumPy and Pillow. The low-priority import in the examples is optional outside the shared machine.

```sh
node --import ../low.mjs verify.mjs winch held sight wilderness passes relief
node --import ../low.mjs verify.mjs --all winch
python -B report.py
node --import ../low.mjs records.mjs
node --import ../low.mjs render.mjs
python -B figures.py
node --import ../low.mjs blind.mjs
python -B light.py
node --import ../low.mjs flight.mjs
python -B flight.py
```

[batch.mjs](batch.mjs) takes a new file stem, first seed, number of maps, variant JSON, then common JSON. Look up the last two inputs in the matching manifest. Existing output is never overwritten. [verify.mjs](verify.mjs) tests the cable force law, timeout and cursor throw, runs both live E-key paths through a mock canvas, exercises the adapter and checks one row of each variant. With `--all` it checks every row instead. [records.mjs](records.mjs) verifies the exact rows used in the animation and stills. The interactive comparison uses sampled flight positions with no placeholder motion.

Only the outcome fields described here should be used. Earlier development logs include unused zero-valued diagnostic slots. The old `shots` field is one of them. Read `incoming` in the final sight measurements. The value `NaN` in the unsummoned captain-loss diagnostic means the original captain never entered that state. It is never treated as a rescued ship.

## Shared scenes

Import the default from [shared.mjs](shared.mjs), call it with `{hatches:[{x,y},...]}`, and pass live crew to the resulting `act(world, crew)` before each ordinary physics step. A transponder-bearing neutral ship can serve as the only demand. Set `ward=true` and `loose=true` while free. Mark it non-loose while another ship is towing it. The shared scene owns the body, damage, arrivals and cable. Its steering does not require the two fixed piers. Without any hatches or vulnerable hull there is nothing to cover.


## Verification notes

[whyLoss](whyLoss.csv) uses 427601–624 again. In these two interventions the pilot chases without firing. At second eight, remove only the guards' counterfire, or remove both response and counterfire by zeroing the incoming gun term. The trajectories may diverge from that point. The logged death codes are 1 for pilot laser, 2 for guard laser, 3 for heat, 4 for a rock, 5 for pilot contact, 6 for another hull. Shooter and event amount distinguish a direct hit from a collision.

The 48 no-combat rows in the first damage export omitted three combat-only placeholders. The shorter rows were realigned with the header, leaving those three fields blank. The runner now rejects inconsistent row shapes. All 96 damage rows were replayed from the manifest and matched the recorded values at six-place precision. The damage totals add up to the hull's actual damage in every row.

[cost.mjs](cost.mjs) and [raw timings](cost.csv) use 425831–834, one warm-up map then 1,080 nine-ship ticks per mode. Controller and added physics together took 0.65 ms median and 1.71 ms at the 95th percentile on the ordinary line, 0.30 and 0.75 ms for the push setup. The host step was timed separately. The optional CPU light texture took about 2.3 ms median per refresh, updated every three physics ticks. Short Node timings on a shared machine are not a Unity benchmark. Visual tests used the same three-ray calculation at higher sampling density. The mock browser-input checks use 425812–813, and 425814 exercises the shared adapter.

