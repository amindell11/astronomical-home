# Wonder — round 8

**Failures first.** Player-caused sweep does not give the Veil fight the intended answer profile: on fresh seeds, circle is photographed 92% of the time and eclipse only ties kite as the best reply. My earlier diagnosis — self-generated ship sweep was the main flaw — was incomplete. The replacement Bastion chase separates statistically from Trailer, but no blind multi-image or classifier test yet proves it reads to an eye. The top wrongness build's lie is real and measurable, yet under stock bots it almost never changes who wins.

## 1. Player-caused sweep (`brains/pass2.mjs`)

Both accumulator and planner now use a frozen-ship counterfactual. Between ticks, hold both pair ships at their previous positions, move only the player to the current position, and credit that Δφ (weighted by sinφ after the move, capped at 1.5 rad/s, plus the previous 0.10 posed trickle). The planner does the same one-step finite difference along perceived player velocity at each predicted state, holding candidate ship positions frozen for that difference. No gate, phase, or charge condition was added.

**Tuning.** Kite only, seeds 3001–3016, 16 fights/cell. Static at NEED 4.5: player wins 31%, photographed 69%. Only pass2 NEED was tuned: 3.0 → 63% player wins; **2.4 → 31% wins / 69% photographed**, an exact match. That value is now the default.

**Fresh evaluation.** Seeds 4001–4024, 24 fights/cell, density 0.35, Veil 1 rival + 4 minions. Player win %:

| bot | pass2 (NEED 2.4) | pass (NEED 3.4) | static (NEED 4.5) |
|---|---:|---:|---:|
| rush | 33 | 17 | 50 |
| circle | 8 | 17 | 25 |
| eclipse | 54 | 67 | 79 |
| slash | 17 | 21 | 38 |
| kite | 54 | 42 | 50 |

Rush remains fixed relative to static, and kite remains matched. But pass2 is harsher than pass on circle and eclipse, while eclipse is only joint-best (with kite), not the clear answer. The missing distinction is therefore **crossing versus orbiting**, not player- versus ship-caused motion: an orbit really does sweep the included angle. I did not retune after these seeds.

## 2. Eye test, and what a Bastion chase is instead

I generated unlabeled 200×200 panels from the same seed/map (703) and weaving runner, wrote guesses before opening either key, and got trailer2/shoulder2/pacer and trailer2/overrun/pacer each 3/3. Files: `eye_test.png`, `eye_test2.png`, `eye_guesses.md`, keys beside them. Evidence is weak by construction: one image per set and the designer as subject.

![First blind eye test](eye_test.png)
![Replacement blind eye test](eye_test2.png)

Independent of the guesses, **arrive-and-stop is killed**: round 7 measured stop fraction (~under 3 u/s) at 0.000–0.001 for shoulder2. The replacement in `brains/chase2.mjs` is **overrun**: lock one point 22 u beyond the intercept along the approach, keep the nose on it until reached, then relock. A slow-turning heavy ship therefore has a station made of momentum — long approach, pass through, wide return — instead of a place it unsuccessfully tries to stop at.

Same Shoal base/hulls for isolation, unarmed runners, seeds 601–616, 46–48 ship tracks/cell. Past-track overlap (fraction of samples within 3 u of the player's earlier track): overrun is below shoulder2 in every style — straight 0.249 vs 0.296, weave 0.048 vs 0.091, stop-go 0.180 vs 0.258 — and far below trailer2 (0.577 / 0.161 / 0.639). That supports three different track families, not yet a blind visual proof for overrun at scale.

## 3. Eight fights from being wrong (`wrong.md`), and the top one built

Ranked list with sentence-afterwards, 200 px description, single quantity, and killing control for each:

1. Veil photographs a lie
2. Shoal screen for two players
3. Bastion charges a ghost
4. Veil triangulates inside a rock
5. Shoal rumour wave
6. Bastion follows the captain's eyes
7. Veil no-consensus freeze
8. Bastion haunted pass

Top build: `brains/ghostphoto.mjs`. For up to 3 s after losing sight, a ship still counts as a camera if the line to its **own believed point** is clear; pair quality is the angle between two ships' bearing lines to their own believed points. `strict` in the same file is the control (only currently seeing ships count). Density 0.6, NEED 4.5 both arms, seeds 5001–5024, 24 fights/cell:

| bot | player win ghost/strict | photographed ghost/strict | ghost pair time | ghost picture/fight | mean ghost-belief error |
|---|---:|---:|---:|---:|---:|
| cover | 42% / 42% | 58% / 58% | 0.72 s | 0.50 | 8.9 u |
| eclipse | 92% / 92% | 8% / 8% | 0.76 s | 0.39 | 10.3 u |
| circle | 54% / 50% | 42% / 46% | 0.36 s | 0.24 | 7.1 u |
| kite | 63% / 67% | 38% / 33% | 0.72 s | 0.40 | 9.5 u |

Ghost pairs unambiguously happen, and 9 of 35 photographed verdicts banked at least 0.5 of the 4.5 picture from ghost views. They mostly substitute for true pair time rather than changing outcomes under these bots. A bot built to feint behind a rock and emerge elsewhere is the missing test; I have not measured decisiveness against that player.

## Files and reproducibility

- Photograph iteration: `brains/pass2.mjs`; harness `measure_pass.mjs`.
- Eye test and overrun: `eye_test.mjs`, `eye_render.py`, `brains/chase2.mjs`, `measure_chase2.mjs`, `chase8_score.json`.
- Wrongness catalogue and build: `wrong.md`, `brains/ghostphoto.mjs`, `measure_ghost.mjs`.
- Every Node run above completed and exited; no tuning was changed after held-out evaluation seeds were read.
