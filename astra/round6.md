# Bastion has a dangerous front

**The fastest guard was 0.60 seconds late for the first rear hit on the median bypass.** That is an optimistic flight bound from the first decision that placed the projected gun behind the pylon. It grants instant steering and knowledge of the eventual shot path. By the killing shot there was usually nowhere to stand. In 91 of 96 flights even the smallest guard could no longer fit between pilot and pylon on that shot's path.

**Keep the ordinary crew. Drop the survival price and the proposed ring.** The price weakened the front. The ring stopped one more bypass against a requirement of twelve. Bastion can make you take a different route to a valuable target. They cannot reliably close it behind you.

[Timing figure](r6/front.png) · [All arm scores and death sources](r6/measurements.md) · [Methods, seed blocks and scripts](r6/README.md)

## The ring failed

One change to the want. Cover against the places the pilot could reach in the next 1.7 seconds. Each sampled patch of floor gets one vote. The opposite control rotates those same possible firing positions halfway around the pylon. The real gun still controls the trigger. No new destinations, roles or damage.

Practice 441001–002, then 447001–048. Each cell gives **exits out of 48 · all hits/min · pilot gun kills/min**. Shots into the large stationary target count as hits, so these rates are much higher than ship-combat rates.

| Pilot and route | Ordinary | Reachable positions | Opposite positions |
|---|---:|---:|---:|
| 18° straight | 8 · 61.5 · 4.1 | 15 · 73.6 · 5.5 | 32 · 80.6 · 5.7 |
| 18° around | 48 · 76.5 · 0.1 | **47 · 77.4 · 0.7** | 48 · 76.9 · 0.0 |
| 4° straight | 3 · 42.3 · 2.8 | 16 · 57.4 · 3.3 | 24 · 63.1 · 5.7 |
| 4° around | 48 · 82.3 · 0.0 | **48 · 84.0 · 0.3** | 48 · 82.8 · 0.0 |

The 18° bypass cost 18.2 more damage [7.5, 29.3]. Its one loss was to gunfire. More pilots got in from the front. The observer correctly identified the near ship in the [unlabelled stills](r6/shape.png) on 441021 and saw a horseshoe, open below. The observer knew the hypothesis.

The shape changed too late. On only **3/96** bypasses was a guard in the rear half when the pilot crossed. On 80/96 one reached it at some point. With the pilot within 18 units, the largest gap between adjacent guard centers averaged 262° and 273° across the two aim settings. Even the opposite control narrowed it further, to 258° and 261°, without stopping a bypass. Orders to push the wreck remained common and almost all pointed forward. That is a competing use of the crew. These trials do not isolate it as the reason the ring failed.

## What survived better sight

[Shared sight](../petri/sky.mjs) keeps a delayed history for every observer and opponent. Changing aim no longer erases what the ship saw. Each ordinary gun takes one aim point. [The crew adapter](r6/crews.mjs) lets Bastion score every incoming line, keeps the pilot separate from other Veil tracks and leaves the historical Shoal pack's hostility calculation on one representative. It matched the original single-crew flights on all 24,000 paired ticks. A separate test matched 1,785 individual sightings.

The war survived. Each row uses the same 48 empty skies, 445001–048, for 180 seconds. Each cell gives **any crew fight / Shoal–Veil specifically**.

| Collision rules and sight | Two wanted hulls | No middle hulls | Same hulls ignored |
|---|---:|---:|---:|
| Original, one opponent | 47 / 47 | 8 / 5 | 8 / 5 |
| Original, all contacts | 46 / 45 | 5 / 4 | 5 / 4 |
| Game, one opponent | 46 / 46 | 6 / 5 | 6 / 5 |
| Game, all contacts | **47 / 46** | **2 / 1** | **2 / 1** |

With game bumps, all 46 Shoal–Veil meetings included weapon hits. Veil fired 3,424 times with one opponent and 2,180 with all contacts. Shoal lost 76 ships to guns and 15 to rocks before, 37 and 13 after. No hull or wreck contact deaths. Only one map in the final wanted arm had a hit past 90 seconds. **The wiring changed who paid for the fight. The wreck still started it.**

## Why the survival price comes out

On 445101–148, under game bumps, all 192 guards died to guns in each sight treatment. When the fatal projectile launched, the victim knew the shooter in 57/192 cases with the old wiring and **191/192** with all contacts. Of those 192 deaths, 173 occurred within eight units of the deck. Seeing the gun makes the guard want to stand in front of it.

I discounted only the cover a living guard supplies by its chance of surviving the trip and its useful time on station. On 445301–348 total deck shade went from 2.60 to 2.72 equivalent seconds over a minute, a change of **+0.12 [−0.05, 0.27]**. Guard lifetime changed by +1.39 combined ship-seconds [−0.48, 3.20]. All 192 died to guns either way. The integrated amount of hostile gun pressure screened by guards fell from 15.71 to 12.07. An informed observer identified 8/12 [blind pairs](r6/blind.png).

Opus values a look over two seconds and also charges for the loss of one perfect future look. On 533401–448, 4° pilots escaped Veil 37/48 times at 15.6 hits and 9.0 gun kills/min before and 15/48 at 14.1 and 7.6 after. Quiet pilots went from 27 to 28 exits, zero hits or kills. Applying that shape of cost to one exposed Bastion hatch on 445601–648 gave only +0.10 seconds of shade [−0.12, 0.31]. All 192 guards in both groups were shot dead. The two factions have different reasons to face a gun. A watcher can see from another angle. A shield that leaves the line can surrender precisely what it was protecting.

## What a player can do with the rejected version

- [Aim at an end](r6/pilot.html). On 445501–548, five seconds per end opened the **first** end on 22/48 maps versus one ordinary and zero reading the nose backward. A virtual shot could pass through a sustained opening on both ends on 16, zero and zero. Only one map had a same-guard return at both ends. At 2.5 seconds per end nobody completed that return by five seconds.
- **Both ends thin.** On 446001–048 the far end's shade fell from 68% to 55% while the aimed end fell to 44%. More guards crowded the center. Remove the wreck and the far end still thins. Under a separate Trawl launcher on 445901–948 a light hull passed untouched 25/48 times looking at the intended end, 26 looking at the opposite end, 10 looking away. Soft and rock-like wrecks agreed. A heavy perpendicular throw gave three versus two. The pilot never shot.
- **Waiting lost the job.** On 445801–848 the 18° pilot staring, then shooting the open hatch, escaped 42/48 times at 26.1 hits and 1.2 kills/min. Rounding the end scored 48 at 42.7 and 1.0. For 4° the same comparison was 45 at 24.9 and 0.5 against 48 at 42.2 and zero. Charging straight in also passed every time. [First, late and guard-first outcomes](r6/measurements.md)
- **There was no trap.** On 446101–148 all 48 pilots starting at rest in the middle got out. Removing the guards saved 0.89 s [0.74, 1.05]. Brake to stay two units inside and 31 pilots were shot entering the center. All 17 who got in also got out. Approaching an end cost two gun deaths. No rock, wreck or live-hull deaths in those arms.

These intermediate fights preceded the friendly-fire correction. The following pylon rows and the ring test above include it.

## Why going around works

I chose the game's shield pylon before running. Radius 4.5, 240 health, ten actual laser hits at 24 damage. Friendly rounds stop on it harmlessly. Only rocks hide a pilot. The earlier claim that a pylon hid the pilot for 2.04 s was a simulation error. **The guards kept sight and fired 706 rounds into their own pylon.**

On the [corrected 446201–248 flights](r6/finalPylon.csv) the ordinary wall let just 3/48 straight pilots out at 18° (59.6 hits, 4.1 kills/min) and 0/48 at 4° (42.5, 3.0). Around the end both got 48/48 (76.3, zero and 82.9, zero). All 93 pilot losses were gunfire. Of 32 guards lost head-on, 30 were shot by the pilot and two by allies. No guard died on the bypass. These four arms used game collisions, soft wrecks, all-side healing and friendly fire.

**The guards understand the direction. They fail to hold the route.** The first rear destination was chosen a median 0.10 s *before* the pilot crossed, using the extrapolated sighting. The first rear hit landed 0.30 s after crossing. Even the optimistic flight bound missed it on 92/96 runs. Starting the calculation at the crossing itself gives a median 0.70 s shortfall.

There was time for later shots. The crew issued 582 continuous orders to move a living guard to the rear. The median commitment lasted **0.42 s**. Reaching within a guard radius of the initial destination required at least **1.68 s** on the median order. 530 expired sooner. Only 18 reached the original mark during that commitment. Of 10,495 decisions with the pilot behind the pylon, 5,099 still offered to push the loose wreck in front. A direct route to many rear marks crossed the solid pylon, and some desired positions were already occupied by the pilot.

A guard that wants the rear protected would need to get around the rim early and keep a usable position there. By the last shot, arriving faster often cannot help. The [geometric check](r6/fitCheck.csv) tried every point on each shot segment, allowing a guard to stand anywhere outside the two hulls. Even allowing 0.05 units of overlap, 88/96 killing shots still left no room.

**What Bastion are for.** Give a valuable object a dangerous approach. The pylon buys its defenders time if you come straight at it and gives you shelter if you get behind it. That reversal is readable from the physical layout. Keep the front, leave the open back legible, and let the rest of the encounter decide what the detour costs.
