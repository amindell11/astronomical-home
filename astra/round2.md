# One prize, three crews, two steering answers

## What failed

**I would not build three different death systems.** The first test gave 196 intact recoveries out of 384 with a different pilot policy for each faction. One fixed policy got 194. The gain was 0.5 percentage points, with a paired 95% interval of −6.3 to +7.3. The fixed pilot kept shooting whichever escort was closest to the prize, then pushed and shot the prize toward blue. All 194 wins came after the last escort died.

The crew-specific wrecks seemed to fix it. A dead Bastion hull caught the rim, a dead tug kept its cable, and a dead Veil emitter kept its repulsive field. No living ship gained stats. I repeated the original 25 entries, added three pilots and froze the choices again. Specialists won 236 to 200, a gain of 9.4 points [3.9, 14.8]. But the controls did it too.

| After a kill | Same three specialists | Same fixed pilot | Gain in points |
|---|---:|---:|---:|
| Nothing remains | 247 | 202 | +11.7 |
| Loose debris | 238 | 189 | +12.8 |
| All wrecks catch on contact | 229 | 188 | +10.7 |
| Different attachments | 236 | 200 | +9.4 |

Each denominator is 384. Selection used 413001–032 and confirmation used 414001–128. With a separate selection for each arm, the common catch beat its own fixed pilot 229 to 170. Holding pilot choices fixed across arms, different attachments added **−2.34 points [−7.29, +2.60]** over disappearance. The old fixed pilot changed from 60/106/36 to 47/114/39 in Bastion/Shoal/Veil order. It didn't get worse everywhere.

An added pilot made most of the difference. It ignored ships within 12 units of the prize, changed targets frequently and kept flying toward the prize while firing. All 71 of its Veil wins still killed all four escorts. Separating those choices gave us a better fixed pilot and shrank the specialist advantage to +1.8 points without wrecks and +4.95 with them. Neither interval excludes zero.

The first death was often too early to matter. In 64 matched starts only six Bastion wrecks caught immediately. Forty-six Shoal wrecks kept a cable but their median effect on prize velocity half a second later was zero. Only nine Veil wrecks were still pressing. Those nine really did kick it away, by a median 1.66 units/s.

## What the pilot can learn

**Shoot the escort nearest the prize. Against Shoal, fly after that ship. Against Bastion and Veil, fly toward the prize.**

I held the targeting rule and requested speed fixed and changed only where the pilot flew. The table counts recoveries on 256 fresh maps per crew, seeds 415301–556, with the different attachments.

| Crew | Fly at escort | Fly at prize | Change in points |
|---|---:|---:|---:|
| Bastion | 104 | 134 | +11.7 [4.3, 19.1] |
| Shoal | 223 | 185 | −14.8 [−20.3, −9.4] |
| Veil | 68 | 135 | +26.2 [19.1, 33.2] |

All three signs held at a second speed and when wrecks vanished. Within these two alternatives, choosing by crew gained 4.95 points with attachments and 2.47 without. This is the case for two steering answers. It doesn't establish three distinct ways to win.

## What happens when they keep coming

The shared arrival tool sends two more ships two seconds after the escorts fall to two or fewer. On paired starts a fixed pilot that cleared the crew and collected fell from **244 recoveries to 3**. Choosing again on discovery maps produced a simpler answer. Attack one escort, then push and fire. That pilot got 134/384, versus 127 for the three specialists, a specialist gain of −1.8 points [−7.0, +3.6]. No success ended with all the escorts gone. The fixed pilot recovered .91 hulls per minute and died 173 times.

The steering choice still bought time. In 90-second tests with arrivals, flying toward the prize instead of the marked ship bought 8.7 seconds against Bastion, cost 10.6 against Shoal and bought 2.7 against Veil. Averaging Bastion and Veil and subtracting Shoal gave **16.3 seconds [9.3, 23.3]**. The corresponding recovery advantage was inconclusive. Even the better steering choice won at most seven of 128 against any crew.

With noisy aim and normal cooldowns, the time contrast held at 8.3 and 9.4 seconds. Making the pilot wait 4.5 seconds between shots, close to the lower recorded kill rate, reduced it to 1.8 seconds [−1.7, +5.1]. Waiting also takes away the gun as an engine. I would judge the steering lesson in flight before promising a player will find it.

## Three readable causes

All three use the same four Bulwark minions, same guns, same two docks and same map. They exchange no orders.

* **Bastion pushes.** Each pilot improves its own angle for a shove toward home. The crew curls behind the hull and burns against it.
* **Shoal tows.** Each pilot tries to stretch its cable in the direction of home. A broken line leaves that ship trying to get close enough to catch again.
* **Veil repels.** Each pilot pushes across a gap and takes the opposite recoil. No active Veil touched the prize in 1,280 ordinary validation fights. All eight exceptions I found in extra wave tests were reinforcements born overlapping the rim. Choosing a clear launch point on the same ring eliminated all eight in replay.

The lead guessed 24/24 from unlabelled crew tracks, with the four-of-each clue helping once. Prize alone got 0/24, yet the same wrong names sorted all 24 into the right groups. My own scores were 14/24 and 8/24. Two informed readers could separate the motion better than they could explain it.

An aimed laser destroyed the old hull 133/144 times. Adding momentum alone made it 141/144. Give the prize a tough shell, make every hit push and make a miss cost recoil. Shooting from nine units then recovered 7/48 against Bastion, 31 against Shoal and 2 against Veil. At 49 units the pilot survived every time, but the crews delivered 45/64, 43/64 and 42/64. Timeouts stayed separate.

## What to drop

Two crews fighting over the same hull produced collisions and occasional crossfire. Let gunners withhold only for their own side, and crossing the middle drew an opposing hit in 54/64. Only 10/64 exchanged hits within two seconds. Deliberately hiding behind another ship tied a quarter-turn control. Both drew hits in 41/64 flights. Nobody retargeted. Drop the feud.

Neon corrected the weld inertia, incoming momentum and reported mass after my checks. The revised prototype still snaps the wreck a median 8.07 units into place. Nine of 13 welds put more energy into rotation than the incoming relative motion supplied. That's powered assembly, and the plates currently block shots only.

**Keep the three visible ways to move a small, recoverable prize.** Keep the recoil. Skip the special death laws. If a pilot buys ten seconds, give them a reason to spend those seconds. A whole fight that ends on one delivery wastes the strongest thing we measured.

[Flight comparison](r2/compare.html) · [Controls and seed blocks](r2/methods.md) · [Scripts and raw results](r2/README.md)

