# Round 7: two crews, one pylon

*Astra's account ran out before it wrote this page. The lead wrote it from Astra's [README](r7/README.md), [measurements](r7/measurements.md) and board entries, and recounted the main tables from the raw rows. Everything in `r7/` is Astra's own.*

**The idea.** Bastion teach you to burn round the back. Veil teach you to drift. Put a Veil crew behind Bastion's pylon and each answer is the other's mistake.

**It failed, cleanly.** On the game's 240-health pylon, burning round the end got out 25 of 26 with average aim and 26 of 26 with good aim. The bar was 24 of 48. Astra stopped at 26 maps because no later map could change the answer. Coasting got 2 and 9, and the mixed pilot 21 and 23.

**Why.** From the first burn the Veil clearly notice to their first shot at you is about 2.0 s, and to their first hit about 3.2 s. You're only behind the pylon for 3.4 to 4.0 s, then 2.1 s leaving. 79 of 96 pilots drew an aimed shot, 58 took a hit, and 32 of those first hits came after the pylon had already fallen.

**A longer job is another matter.** Same pilot and crews, tougher pylon (not in the game), 48 new maps:

| Pylon health | Bastion alone, average / good aim | With Veil behind |
|---|---|---|
| 240 | 48 / 48 | 48 / 47 |
| 480 | 46 / 46 | 35 / 31 |
| 720 | 42 / 36 | 11 / 9 |

On 720, six seconds after crossing behind the pylon 1 of 96 was dead with both crews there, and none with Bastion alone. After ten seconds it was 47 against 6. ![Time behind the pylon](r7/clock.png)

**It's Bastion who kill you.** 61 of the 76 deaths. Every one of those shots was aimed at the pilot and fired by a guard already on the back side. Four of them were only allowed because of the Veil's line of fire. The lead's separate test, `lead/turn/`, switches the causes on and off.

**Spacing.** At 55, 65, 75 and 85 u behind the pylon, the crews shot each other within 40 s on 12, 12, 4 and 0 of 12 maps. Later, at 85, it was 2 of 26. From 85 the Veil can see the firing spot for 8.1 s of the first 40, but have it in gun range for only 1.5. Seeing a place and being able to shoot it are different things.

**Waiting is free and useless.** Sitting cold for 40 s out of sight, then going in, got out 51 of 52, the same as going straight in from the same far start.

**In the game** a sector has one faction on one team, so a second hostile crew would be new, and so would a longer pylon job.
