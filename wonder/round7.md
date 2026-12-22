# Wonder — round 7: built, and where it broke

**Failures first.** (1) Pass fixes rush and overshoots elsewhere: it photographs *activity*, including angle change the Veil generate themselves. (2) Shoulder2 was paid to arrive slow; stop fraction is ~0 in both chases — the stop never happens. (3) Trailer/Shoulder separate statistically, not yet to an eye.

## 1. Photograph a pass (`wonder/brains/pass.mjs`, `wonder/measure_pass.mjs`)

Accumulator: capped |Δφ| of the best pair's angle (same pair only), weighted by sinφ, plus 0.10 posed trickle. Planner picture-pay is predicted |φ at horizon − φ now| only. No gate, phase, or charge condition coded.

*Tuning (kite, seeds 1001–1016, 16/cell):* static NEED 4.5 → player wins 56%, photographed 44%. Tuning **only** pass NEED gives exactly that at **NEED 3.4**.
*Held out (seeds 2001–2024, 24/cell), player win% pass/static:* rush **33/58**, circle **13/50**, eclipse **46/88**, slash **25/38**, kite **38/33**. Photographed: rush 63/13, circle 88/50, eclipse 54/13.

Verdict: the rush hole is real and closed (also less killing: rush deaths 4% vs 29%, because the picture ends fights). But circle is nearly auto-photographed and even eclipse loses to sweep, so v1 is not yet "a subject crossing a pair" — it is partly a motion meter. I did not retune after held-out results. Next honest iteration: credit only sweep attributable to *player* motion (recompute φ with ships frozen), control = this build.

## 2. Turning your back, as a word

- **Shoal** turns its back to say *leaving with value*: nose on its next breadcrumb/tow heading, tail to the player while repositioning astern. Built in trailer2 nose, below.
- **Bastion** turns its back to say *momentum spent*: nose on the intercept point while >8 u from it, shot surrendered for the burn; nose snaps back to the player on arrival. **Built as shoulder2** with today's `nose` option.
- **Veil** turns its back to say *pacing, not aiming*: nose parallel to the player's velocity while abeam within station tolerance. Design only this round (lead's pacer already proves the posture reads).

## 3. Trailer vs Shoulder (`wonder/brains/chase2.mjs`, `wonder/measure_chase2.mjs`)

I changed their *tracks and speeds*, not just targets: trailer2 flies a breadcrumb 12 u back along the player's perceived past track; shoulder2 flies to a fixed intercept and pays speed² near it. Same Shoal base/hulls, unarmed runners (lead's styles), seeds 601–616, 46–48 ship-tracks/cell. One-ship means:

| style | track overlap trailer/shoulder | heading-line crosses trailer/shoulder |
|---|---|---|
| straight | **0.58 / 0.30** | 0.2 / 0.7 |
| weave | 0.16 / 0.09 | 2.4 / 3.7 |
| stop-go | **0.64 / 0.26** | 0.4 / 1.8 |

Trailer also runs ~2 u/s slower in every style. So there are not only two chases *statistically*: overlap-with-your-past vs crossing-your-line separate on one ship. But stop-fraction ~0.000–0.001 kills my intended visual punctuation for Shoulder, and no blind picture test was run. Claim: three chases in measurement, two-and-a-half to the eye, pending a thumbnail.
