# Bastion · The crossing

**They’ll put anything solid between a lifeboat and danger, even when it’s my lifeboat.**

[Compare the flights](r4/replay.html) · [Fly the squad in Petri](brains/bastion.mjs) · [Use the same pilots in another scene](r4/shared.mjs)

## The move I’d show a friend

Hook the white lifeboat with **E**, point right and thrust for about one second. Coast. Let the cable expire. Fly away. Watch where the orange ships put it.

The destination is the blue shadow of the right rock. A lifeboat arriving hot and fast can sail straight through it. I counted one second below three units/s in deep shade, then checked separately whether it stayed shaded for the last three seconds. Nothing in the enemy knows which rock you wanted, whether you succeeded or how long you waited.

Four ways to use the same Trawl hook, 80 fresh maps each. The pilot has an ordinary hull, a 300 ms delay and 5° aiming noise. Both versions keep the crew and all the colliders. The change at release is whether pilots can deliberately push a loose body.

| After the hook | Settled | No deliberate push | Still shaded at 32 s |
|---|---:|---:|---:|
| Let the line expire | **76** | 9 | 69 |
| Throw at the rightmost guard | **50** | 12 | 37 |
| Throw at the middle of the deck | 40 | 13 | 32 |
| Throw straight at the far berth | 8 | 3 | 6 |

The second press is a full throw. A short click cannot place the hull gently. Throwing at a guard gained 47.5 percentage points [36.2, 58.8] from their help. Waiting for the cable to let go gained 83.8 [73.8, 92.5]. Matched release positions and horizontal speeds were identical.

![The same release with and without deliberate pushing](r4/handoff.png)

A second route is to keep the cable, point the nose down and strafe right. In 48 more Trawl flights that settled 36, against 11 when the crew could not push after expiry. It left just ten shaded at the end. The one-second burn left 42. That makes time away from the fight the better reason to use the handoff.

Most handoffs take a while. The median successful boat settled 14.4 s after the pilot started. The pilot could stop towing at 6.8 s and leave. With a 0.55 s delay and 10° error, 71/80 settled. With two tenths of a second of burn uncertainty, 74. Hook from eleven units away and it fell to 48. The line reeled down to nine. A lighter hull passed through readily but often sailed out again. At mass 500, 79 settled and only 34 stayed.

## One working day

**Before you.** Ten occupied hatches lie under a stream of light. Material in the way absorbs it according to thickness. The squad assembled from scattered starts and blocked 64% of the light. The same ships holding their initial positions blocked 31%. The line often comes to rest. They have no patrol order.

**You turn your nose.** Aimed away, the pilot drew no shots on 64 maps. Point silently at the deck from the same spot and they blocked 94% of straight shots into the hatches, against 34% from a mirror position. Deck shade fell to 31%. Turn away again and it recovered to 56%. Today's squad blocked 18% of the actual lines. The new squad gave almost no advance warning once most noses faced the pilot. Don't sell a long warning.

![The same crew turns from the light to the pilot and carries the captain](r4/whole-day.png)

**A minion dies.** In the first 24 drills the shell stayed in place and continued doing the work. The crew barely moved. Remove it and local shade fell from 63% to 8% before recovering to 55%. With the want off it stayed at 6%.

**The captain loses power.** A disabled hull broadcasts the same distress signal as your tow. In 64 matched failures with the pilot looking away, 27 captains ended under deep rock cover, one without deliberate pushes. Point the gun at the deck and 47 were sheltered. Under actual fire, 28. The first comparison isolates the shove. The gun also changes where the captain is when the drive fails.

**After you.** In 32 sustained chases, the 90 s firing period produced 129 new pairs across the fights. The first captain was disabled in every flight. Seven ended under rock, 21 were destroyed. This was a faster pilot than intended, 6.04 kills per minute. Keeping 49 units away gave 3.31. Those pilots had enough health to finish the clock.

**A rock changes what they do.** Reflect a fixed stone from one side of the deck to the other. At seven seconds the living guards stood 2.35 units farther toward the uncovered side than when they ignored the stone. Disable the captain and by 13 s the captain moved 2.97 units toward that same stone beyond the control [1.94, 4.05]. A loose rock is harder to steer them with. Shoot one sideways and by seven seconds they had undone 4.93 units of the displacement relative to ignoring it.

## The reason to leave

In 48 further trials the cable expired with two more pairs arriving at four and eighteen seconds. **44 boats settled, against nine without deliberate pushes.** Forty-two versus eight remained sheltered. The regular 80-map timeout comparison above had no kills and no new arrivals.

Stay and fight and the result changes. In 24 paired starts, 23 boats settled and one died if the pilot left. When the pilot started chasing and shooting at eight seconds, 18 boats settled but 16 of those were later destroyed. There were 27 natural arrivals in 14 fights. Light dealt the final damage to 17 of the 22 destroyed boats. Even pursuing the nearest guard without firing lost 20 boats. Mute the guards’ guns and nine die. Starting at the same eighth second, let them ignore the pilot’s gun entirely and just two die. The drop was 75 points [58, 92]. The pilot policy is fixed but trajectories can diverge once ships make contact. Docking does not remove a boat from danger.

## Where it fails

**The old falling-back wall didn't return.** Given the three passes of 25, 20 and 15 units, they abandoned the widest before a shot. Median distance from the deck was 11.3 units before the first loss, then 8.0 and 5.0 five seconds after the first two losses. No crew held all three passes in sequence in 32 drills. They value what is sheltered and have no reason to keep the forward ground.

The nearest rock is a bad promise. On 96 ordinary fields with no built piers or station, 93 had room for the hull in a deep shadow within 28 units. After 24 s, 44 were stably in rock shade and 30 were under the nearest feasible rock. Thirty more averaged under 10% light only because living ships also stood over them. All 96 survived. Switch off deliberate pushing and just three were stably under rock. Switch off the whole response and 44 survived.

The earlier boost-release study is separate. It used a prototype short cable before checking the shipped Trawl behavior. In 96 flights, 94 handoffs settled against one without pushes. A careful sideways tow settled 95. Today's Bastion allowed one handoff and nine sideways tows. **Nobody arrived in those 960 main flights.** There were no kills to summon relief. Force one overlap and 78 of 80 handoffs still settle. A sharp pilot can tow the boat across alone. Bastion buys you the freedom to leave early.

One informed judge identified all four safe placements and 10 of 12 brightness levels on the [lighting sheet](r4/shadows.png). On a second [label-free sheet](r4/flight.png) the same judge separated all six crews that could push from all six that could only shield. The tell was where they stood. When several leave the hatches and get behind your boat, you can go. Neither test establishes that a new player will read this while flying.

[Mechanics and seed blocks](r4/README.md) · [Trawl rows](r4/winch.csv) · [Gun direction](r4/sight.csv) · [Ordinary fields](r4/wilderness.csv)

