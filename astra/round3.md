# Turn their carrier

**The crew keeps one approach covered and any of the four shields will do. Knock the wheel far enough and they finish the turn for you, putting the only working hangar on a different side.**

The gold rails point where the next two ships will come from. A later shove can undo an earlier one. Nothing ends when a squad dies.

[Compare the recorded flights](r3/replay.html) · [Fly it in Petri](brains/carrier.mjs) · [Reproduce the measurements](r3/README.md)

## A reason to turn it and leave

![The pilot can leave while the disabled ship stays behind](r3/berth.png)

Start north of the station. A disabled Vanguard sits 20 units south of the hub. Turn once and chase the nearest enemy. Nobody targets the disabled ship. Every new pair comes out through the gold rails when the ordinary reinforcement rule calls it.

At 72.6 seconds the disabled ship had moved **9.9 units if you sent traffic away, 32.3 if you sent it toward the ship**. Random exits gave 19.4 and 20.4. The turn changed final displacement by 21.3 units [17.1, 25.6] beyond that control. The disabled ship stayed within five units of its berth in 64 versus nine of 128 flights. All survived. A pilot averaging 3.90 kills per minute could change where the ship ended up without staying to guard it.

## Their upkeep makes a turn mean something

Without a deliberate shove, the lead saw **5%** of close brawls change the carrier’s bearing with the crew maintaining it, **76%** without them. Launch the new ships through the carrier itself and more accidental turns get through.

| No boost in 128 fights | Round shields | Notched shields |
|---|---:|---:|
| Pursue enemies, prefer 35 units out | 1 | 1 |
| Prefer 20 units out | 10 | 20 |
| Prefer 16 units out | 17 | 28 |
| Prefer 16, nobody maintains the wheel | 94 | 85 |

These count at least one net quarter-turn rounded to the nearest quarter, including full revolutions. A whole revolution leaves the door where it began. Count only visible changes of side in the last row and the numbers are 92 and 83.

Exact alignment failed. Three defenders hit the wheel 289 times per fight and undid the pilot’s work. Give them a ship-wide approach to shield. Once it fits in the shadow, another correction buys nothing.

## The hands

Aim at the hub. When close, boost forward and sideways. See which way the rails move. If they fall back, try again. After halfway, leave.

![Same approach against the two shield shapes](r3/notch.png)

The pilot starts 25–37 units out, anywhere around the station, drifting up to 8 units/s. It has 300 ms of input delay, rounded keys, 5° aim noise and 12° initial heading noise. Count success only if the requested side still holds a minute after leaving. Each line includes all 256 approaches.

| Fly straight at the hub | Once | Retry for up to 15 s | Retry, ordinary hull and survive |
|---|---:|---:|---:|
| Round | 183 | 241 | 194 |
| Notched, matched inertia | 210 | 252 | 206 |

Of the 252, 212 took one boost, 34 took two and six took three. The largest gain came at least 30° off the gap, **38/86 to 62/86** on one try. With ordinary mortality the retry advantage of notches over round was 4.7 points [−2, 11]. Steering carefully for a gap on round shields got 127 once, 238 with retries and 254 with a sharp pilot retrying.

## What a wrong turn costs at a fixed berth

![One shove, two possible launches a minute later](r3/regret.png)

Turn once, fight ordinary arrivals, return south at 54 s. At 61.6 s, send two real ships down the rails. Over ten seconds they deal **2.7 damage if sent away and 80.4 if sent toward the pilot**. Regret costs 77.7 [67.8, 88.0]. Read the same stripe but launch through a random gap and the pair deal 32.6 and 29.9. Reading the real hangar saved 29.9 [21.8, 38.8] over random.

Reset the wheel on each squad’s death and regret drops to 16.0. On an ordinary hull flying away and returning, 22 of 128 pilots died after the safer turn and 64 after the wrong one. Random exits gave 32 and 36. The lead caught my earlier mistake. Staying to fight at reduced gun damage was what killed so many pilots. Leaving after shoving was about as safe as leaving without shoving.

**The strongest objection is that you can just move.** On fresh maps, returning to another side after a bad turn cut 89.8 damage to 10.3. Chasing enemies freely erased the north versus south advantage, −4.5 [−14.0, 4.9]. With all ordinary reinforcements launching through the station, strafing away from the marked lane saved 11.1 [6.3, 16.2] first-pair damage beyond strafing in the random control. Kills fell from 3.93 to 2.05 per minute.

Put this carrier by a route or a ship worth protecting. In empty space I would move too.

## Where the minute came from

In the original control, reinforcements still arrived 55 units away. One second after releasing the keys the marked plate was 6.36 units toward the chosen side. A minute later, 10.55 of 11.4. Reset on the last death in each incoming squad, 2.76. The advantage was **7.79 [7.07, 8.51]**. Moving only the mark gave 2.87 with identical combat. A free wheel kept 7.28. Demand one particular shield and the crew erased the turn, 0.08. A sharp pilot got 11.05 against the original crew.

A whole-field reset would have been a false control. Overlapping squads died in 184/256 flights and the field never emptied. For measurement the pilot had a durable hull and 35% gun damage, averaging 3.44 kills/min. Ordinary mortality is reported separately.

The reported intervals resample whole maps with both steering directions together. The [raw trajectories](r3/story.json) preserve the plotted examples.


## Two more things an enemy might accept

**Shoal needs a wheel turning fast enough to run a salvage line. They don't care which way, so a pilot who reverses the wheel gets a whole crew to keep it running backwards.**

Start counterclockwise. Send a disabled hull in from the east after 61.6–77.6 s at a random 8–16 units/s, offset up to three units to either side. The wheel was still turning counterclockwise on 85/96 attempts to keep it that way, clockwise on 85/96 attempts to reverse it. Its position at a particular instant was a poor guide to what would happen.

The shields batted the hull **4.50 units toward the requested side** in three seconds. Let it pass through them and the result fell to 0.28. The paired difference was 4.23 [2.95, 5.52]. In 45/192 flights it went more than a ship width the wrong way. You can bias traffic. I wouldn't stake one particular rescue on it.

**Veil wants a survey platform steady enough to see. They will stop it at whatever angle you leave it.**

This one is conditional. At low angular drag the crew preserved an extra 8.75 units [7.01, 10.39] of directional displacement over a free wheel. At the original drag, −0.88 [−1.81, 0.07]. They also spent a lot of shots cancelling one another. I would keep looking for a stronger reason for Veil to do this.

**Put the two crews together and take your hands off the wheel.** Four identical ships, two of each color. Shoot the ones driving it first and it runs fast for 2.0 s per minute. Shoot the ones braking it first and it runs fast for 10.4 s. The difference was 8.37 s [7.26, 9.53]. Keep the colors but give everybody one goal and the difference falls to 0.12 or −0.06. Kill counts barely changed. Nobody had an order to fight the other crew.

