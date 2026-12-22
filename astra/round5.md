# Bastion needs a wall with ends

**Keep the [round-four crew](brains/bastion.mjs).** The new screen weakened the rescue. Guards could plan to cover a teammate's back but usually arrived late. Shoal took the loose wreck and kept it. Even when a player needed three clean shots at a hatch, going around the end worked as well as pulling a brick and cost less health.

[Compare the flights](r5/replay.html) · [Methods and seed blocks](r5/README.md) · [Check the counts](r5/report.py)

## Why a back is so hard to cover

**The helper was eight units away. The opportunity lasted 0.39 seconds.** On maps 437001–016 I tracked 96 occasions when a guard's intended destination lay across an exposed rear gun line. I followed the same threatened ship even if the pilot changed targets. Median distance to the line was 7.97 units. Even granting perfect steering and maximum simultaneous thrust and strafe, the assigned guard could reach the moving line in only 19 cases. Seven got there. Twelve more arrived within a second too late. In 38 cases the gun turned away. In 40 the target ceased to be facing away. [Exposure records](r5/promises.csv)

I gave each stern the same value as another hatch, with a matching point on each bow as a control. Planned rear coverage including live hulls rose from 12.5% to 21.5%. The bow control gave 21.2%. **Real coverage fell from 9.2% to 8.8%**, a difference of −0.4 points [−3.5, 2.6]. The original hunter still got out 30/32 times either way, at 57.2 hits and 8.7 kills per minute before, 58.6 and 8.7 after. Drop the extra point.

The pilot called “behind” only tries the close flank against welded armor. Against ordinary Bastion it holds roughly 26 units from the nearest enemy and waits for its gun to cool. I activated the close flank in its perception alone. A mirror pilot saw the target heading reversed. Both used the same range setting, boost and trigger discipline. The flank landed 56% of its table-aim hits from behind, yet it lost 21 more jobs than the mirror at nearly identical firing range.

Each cell gives **exits out of 32 · ship hits/min · kills/min**. Same maps 437001–032. The two delayed settings have the full gun. Neither is calibrated to a human percentile.

| Pilot | Table aim, half damage | 4° error, full damage | 18° error, full damage |
|---|---:|---:|---:|
| Published hunter | 30 · 57.2 · 8.7 | 18 · 30.7 · 8.1 | 2 · 19.5 · 4.6 |
| Close rear | 3 · 50.8 · 7.0 | 0 · 23.5 · 6.1 | 0 · 15.1 · 3.8 |
| Close front | 24 · 63.0 · 9.2 | 25 · 34.6 · 9.5 | 0 · 26.1 · 6.1 |
| Seek rear at 26 units | 28 · 57.6 · 8.5 | 0 · 24.6 · 6.1 | 0 · 17.8 · 4.1 |
| Seek front at 26 units | 31 · 58.9 · 8.8 | 20 · 30.9 · 8.3 | 0 · 19.6 · 4.7 |

An earlier run combined the 4° delay and error with **half damage**. Hunter 1/32 at 39.3 hits and 5.0 kills/min. Close rear 0/32 at 22.9 and 2.5. Those numbers double-penalize aim. Even the slower full-gun pilots often exceed the observational reference of 12 hits and 3.2 kills/min. [All settings](r5/scoreboard.py)

## The brick in the wall

Bastion want the deck covered. A loose wreck can do the job, so when somebody moves one the guards may leave their posts to put it back.

Four guards line a twelve-unit deck. A cold hull fills the center. When Shoal took it, the central lane was open **4.42 of the next ten seconds**, versus 1.74 with wreck and worksite 25 units farther south, and 0.74 with the same empty hole and no Shoal. A living guard stood over the center for 2.66, 5.02 and 8.80 seconds respectively. An informed judge called all 12 [unlabelled crew tracks](r5/watch.png) correctly before seeing the key. Those tracks suppress hostile targeting. [438001–048](r5/opening.csv) · [438051–062](r5/watch-key.json)

**The guards followed the wreck.** On 438201–232 I replayed the recorded trajectories without letting those bodies hit the guards. The wreck alone drew at least two guards away on 31/32 maps. Shoal alone, an equally visible wreck the planner could not push, or the same wreck path 25 units south drew them away on zero. Every planned shove of the isolated wreck in the first ten seconds aimed over the deck. In the actual quiet theft, 29 of 31 departing crews returned by a minute, averaging 8.7 seconds away among returners. They went out again. Only 1.8 of four were home at one minute. [Matched replays](r5/shadowOnly.csv)

### Why the live guards died

Shoal guns killed **127 of 128 guards**, a Shoal collision killed one and rocks killed none. Disable Shoal's triggers alone and all 128 survive. I matched every fatal shot to its launch on 438201–232. Bastion really saw Shoal as a gun source in 4,476 of 7,602 decisions. The adapter gives the whole crew one opponent at a time. The killer was that opponent on only **49/127 launches**. The victim saw it on all 49. At launch 99 victims recognized some threat to the deck and 105 were within eight units of it, 106 at impact. Shoal fired 4,262 shots to Bastion's 669. Protecting the deck gives no reward for dodging. We have evidence for omitted shooters, but no estimate of how many deaths that caused. A separate friendly-side assumption in the shared sky affected teammate forecasts. This wall already used the expected side 1. [Causes](r5/causes.csv) · [Launch and impact](r5/atDeath.csv)

## Can the pilot use the opening?

**Yes through the middle. No reason to rely on it on this map.** No Shoal. The pilot starts 18 units out and uses one Trawl. All attempts count, including misses. Delayed inputs have 300 ms lag, 5° aim error and a brushed strafe key every five seconds. Clean inputs remove all three. Both use rounded keys. The target alone loses thrust under tow. The main [round-four crossing](r4/winch.json) already kept full player engines. Only its separate `half` sensitivity reduced them.

### Stay eight seconds and leave without firing

On [438301–364](r5/heist.csv), bank eight seconds within seven units of the center and cross 35 units south alive in 26 seconds. Each cell gives **exits out of 64 · mean damage · seconds banked** across all attempts. Every player has zero laser hits and zero kills per minute.

| Route | Delayed | Clean |
|---|---:|---:|
| Throw the plug | **21 · 141 · 6.24** | 14 · 145 · 6.46 |
| Throw the loose wreck | 11 · 150 · 3.75 | 0 · 155 · 1.79 |
| Same aim without a hook | 0 · 156 · 2.23 | 1 · 157 · 3.31 |
| Straight in | 0 · 155 · 2.01 | 1 · 156 · 3.38 |
| Throw and back in | 59 · 56 · 8.00 | 63 · 49 · 8.00 |
| Back straight in | **64 · 39 · 8.00** | 39 · 26 · 8.00 |

At least two guards followed the delayed plug away in 30 flights versus none straight in. Keep the solid throw but deny the crew the option to push it and only [one pilot gets out](r5/planDenied.csv). A loose wreck is farther from the same starting point. The hook threw the intended body 60 times at the plug and 36 at the loose wreck. With [both hulls present in every arm](r5/twinPower.csv), pulling the plug got 50 out versus nine pulling the loose one, 25 straight and 26 sham.

### Make the job require the gun

Three real Vanguard hits on a 1.2-unit hatch, then the same exit. Every hull stops shots. Player lasers do zero ship damage and no guard died. The corner pilot starts facing away, backs around an end, turns and shoots from the other side. Routes were frozen after practice. Each cell gives **exits out of 64 · mean damage · hatch hits/min · kills/min**. [438501–564 controls](r5/laser.csv) · [Full-engine throws](r5/engines.csv)

| Route | Delayed | Clean |
|---|---:|---:|
| Throw the plug | **47 · 103 · 19.6 · 0** | 64 · 42 · 33.7 · 0 |
| Throw the loose wreck | 20 · 139 · 14.6 · 0 | 34 · 128 · 29.0 · 0 |
| Same aim without a hook | 4 · 154 · 10.1 · 0 | 41 · 129 · 26.9 · 0 |
| Straight in | 7 · 152 · 14.5 · 0 | 49 · 113 · 31.4 · 0 |
| Back up the middle, turn | 31 · 118 · 11.0 · 0 | 60 · 30 · 21.1 · 0 |
| Back around an end, turn | 47 · 98 · 11.4 · 0 | 64 · 4 · 28.6 · 0 |
| Fly around an end | **50 · 79 · 13.9 · 0** | 62 · 12 · 35.6 · 0 |
| Throw and shoot from farther out | 45 · 72 · 20.9 · 0 | 55 · 58 · 22.7 · 0 |
| Throw with retrieval disabled | 23 · 136 · 21.2 · 0 | 61 · 75 · 35.3 · 0 |

The throw beat straight in by 62.5 points [48.4, 75.0]. Against going around it lost 4.7 [−18.8, 9.4] and cost **24 extra damage [9, 39]**. Standing off after throwing saved an uncertain seven damage [−14, 27]. Successful plug flights took a median 8.48 seconds versus 11.21 around the end. Those are different sets of survivors.

## Do they get the brick back?

Often for a moment. **Of 41 successful delayed throws, 28 came back over the gap. Only six settled there.** A brief return requires the wreck itself to shade at least half the original patch for a second after losing it for half a second. Settling requires that shade and speed below one unit/s throughout the final three seconds of 40. The physical check also requires the wreck to block the original centerline within nine units of the deck at the end. The last column counts shade at the center or any of the ten smaller deck hatches. [438401–448](r5/return40.csv) · [Full-engine player arms](r5/free40.csv)

| What moved the wreck | Departures | Brief return | Stable shade at center | Also plugs the lane | Stable shade anywhere |
|---|---:|---:|---:|---:|---:|
| Quiet Shoal | 48 | 2 | 0 | 0 | 0 |
| Armed Shoal | 48 | 1 | 0 | 0 | 0 |
| Player threw, tried to enter | 41 | 28 | 6 | 6 | 20 |
| Same throw, pushes unavailable | 41 | 1 | 0 | 0 | 6 |
| Player threw, flew away | 41 | 24 | 5 | 2 | 24 |
| Unpowered sideways drift at 6 units/s | 48 | 45 | 20 | 17 | 29 |
| Same drift, pushes unavailable | 47 | 26 | 9 | 9 | 38 |
| Drift at 6 sideways and 6 outward | 48 | 20 | 4 | 2 | 20 |

The player rows above condition on hooking the intended body. On all 48 attempts to enter, including misses, there were 29 brief returns and six center settlements. Among the 28 actual throws that returned, the median wait was 11.3 seconds and **23 lost the gap again**. With quiet Shoal the wreck traveled a median 26.6 units in the last ten seconds. With live weapons all 192 guards were dead at 40 seconds. Even left alone, the guards displaced the original plug enough to lose the center on 38/48 maps. They value shade anywhere on that deck. A repair of the original gap can be incidental.

### What if every uncovered second counts?

The original calculation discounts the gain at the destination. I also charged or credited the same light and gun coverage along the flight, with the same eight-second discount. No quota for staying home. The trial lives in a [separate copy](r5/charged.mjs).

- **Quiet theft changed dramatically.** At least one guard went more than ten units from the deck in the first ten seconds on 37/48 maps before and 1/48 after. The change kept almost everybody home. Neither version settled a stolen wreck at center. The final ten seconds averaged 1.76 guards near home before and 3.40 after.
- **The player could still open it.** Two or more guards left for half a second in 30/64 delayed plug flights before and 32 after. The [priced no-fire job](r5/costRaid.csv) gave 22 exits through the plug, zero with the loose wreck, zero straight and 63 backing in. The unrelated distraction disappeared.
- **Repairs remained unreliable.** On the same 41 actual throws, [pricing the trip](r5/cost40.csv) changed 28 brief returns to 29 and six stable center shadows to nine. **Only three of those nine occupied the original lane**, against six of six before. In both treatments just one stable center shadow came from a wreck within one radius of the original seat. Sideways drift gave 17 physical repairs before and 26 after. Adding outward speed cut those to two and one.
- **The open end still wins.** With [travel charged](r5/costGun.csv) the delayed three-hit pilot escaped 38/64 times after pulling the plug at 18.0 hits and zero kills/min, against 56/64 flying around at 13.9 and zero. Difference −28 points [−42, −13]. Pulling the plug still beat straight in, 10/64 at 14.1 hits and zero kills/min.

## What the place must do

**Make the detour a real flight.** Put the wall across a pass whose ends meet solid rock. Give the deck a reason to be there and a task on the sheltered side. Check the approaches from both ends and from behind. Across the open maps the delayed pilot who flew around was already on the far side for all 180 hits. More guards pursuing a brick would leave that route intact. Rock ends are a design inference. This experiment did not establish a required pass width or prove a sealed pass fun.

## Two earlier proposals to leave out

**The harder screen.** With guns silent at matched 20 units/s, the accepted crew let 97/128 forward pilots touch the exact hatch versus 128 in reverse. The new estimate of the gun's spread caused 118 forward knockbacks against three in reverse. Touches fell to 69 versus 128. Hiding aim and showing only velocity gave 107 either way. Restoring full forward acceleration brought forward touches up to 120. Worse, only 70/80 Trawl rescues settled versus 77 with the original, below the required 76. The judge called 8/12 [pre-contact stills](r5/before.png), below the required ten. Keep the rescue. [435001–128](r5/direct.csv) · [435301–380](r5/ferry.csv) · [435401–528](r5/opportunity.csv)

**The loose prize.** The judge separated all twelve [tracks](r5/tracks.png) from ordinary combat before opening the key. But the original fragile hull broke every time. On 32 fresh maps with a durable body, Shoal claimed it first in a median 7.02 seconds. They held it on all 32 at 60 and 90 seconds, with no handovers. Solo Bastion held 29 in shade at 60, solo Shoal 32 in the pile, neither interested zero at either home. Letting Bastion push a tethered hull yielded just one transfer by 90. A passing pilot escaped 48/48 with or without throwing it and took 13.1 extra damage [6.2, 20.0] for stopping. Taking the wreck out worked 30/48 with both crews versus 42 with Shoal alone and 13 with Bastion alone. No move needed both. [436001–032](r5/rivals.csv) · [436101–112](r5/tracks-key.json) · [436401–432](r5/wreck.csv) · [436501–548](r5/escape.csv)

All numbers are from the deterministic flight sandbox. The intervals resample paired maps, not individual frames. The blind calls came from one informed judge.
