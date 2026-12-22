# Wonder — round 9

**Failures first.** Player-caused sweep still lets circle hand the Veil a picture (92% photographed on fresh seeds), and eclipse only ties kite as the best reply. The stationary-subject build defeats backing off, but rush — not sightline play — remains its best measured answer. The ghost charge, as locked and tuned here, charges empty space 75–99% of the time in every belief arm; with a 0.2 s player-intent delay, the deliberate feint stops beating its no-feint twin. None of these were retuned after their fresh-seed results.

## 1. Move the subject: the Vane

Three stationary subjects considered:

1. **A dormant listening vane on the asteroid nearest entry** — two views let the Veil wake or copy its tuning; the host rock already blocks half the world. **Picked and built** as `brains/vane.mjs`.
2. **The arrival wake at the entry point** — two views triangulate where the player came from. Rejected for this build: a bare point too easily becomes a sit-on-it test.
3. **A disabled black box in open field** — two views read its pattern. Rejected: in the open it offers no natural sightline play except the player's hull.

The Vane is a fixed point on the entry-facing surface of that asteroid. Two simultaneous rock-clear views within 46 u accumulate a static posed picture (NEED 4.5); the hero hull can eclipse a view by crossing its line. `vane-noshade` in the same file removes hero eclipsing as an ablation.

Evaluation: seeds 9001–9024, 24 fights/cell, density 0.35, Veil 1 rival + 4 minions. Long-kite is the 49 u policy from the adversarial photograph test; shade stations the hull 5 u from the subject toward the foe centroid; cover uses 1.5 u.

| player | player win | subject photographed |
|---|---:|---:|
| long_kite (49 u) | 8% | **92%** |
| shade (5 u) | 58% | 38% |
| cover (1.5 u) | 58% | 33% |
| circle | 13% | **88%** |
| eclipse | 29% | 71% |
| rush | **79%** | 8% |
| kite (38 u) | 17% | 83% |

On the same seeds, the old player-subject photograph gives long-kite an 88% player win / 13% photographed. Putting the prize in a place therefore survives the 49 u back-off completely. It does **not** make breaking sightlines the best measured answer: rush still wins by killing fragile observers, shade is second, and removing hero eclipsing moves shade only 58% → 50% player wins. And yes — plain circling is still a free picture for them, because the circle is fought around ships, not around the subject's sightlines.

Earlier in this round, `brains/pass2.mjs` completed the player-caused-sweep iteration before abandoning the player as subject. Only NEED was tuned on kite seeds 3001–3016 (2.4; exact 31% player-win match with static). On fresh seeds 4001–4024, player win pass2/pass/static was rush 33/17/50, circle 8/17/25, eclipse 54/67/79, slash 17/21/38, kite 54/42/50. The diagnosis that died: orbiting is itself player-caused angular sweep. Crossing, not causation, is the missing distinction.

## 2. The wall charges a ghost (`brains/ghostcharge.mjs`)

Each Bastion ship independently locks a charge 0.7 s after losing sight of a running player: an intercept point plus 12 u beyond it along the approach, nose held on that point, no re-aim until the point is reached or the lock is 3 s old. Arms differ only in belief at lock time:

- **guess:** own straight extrapolation;
- **last:** last seen position, no extrapolation;
- **live:** true current player state at lock time (the 3 s truth arm).

The deliberate player (`measure_ghostcharge.mjs`) seeks a point behind a rock from the foe centroid; when every foe's rock line is blocked (triggered in 11–12 of 16 fights per cell; otherwise a 10 s timeout), the feint version stops for 0.9 s then reverses for 0.9 s, while its twin keeps running. Both then fight. Delayed variants apply thrust/strafe/heading intent 0.2 s late; the yaw servo and fire interlock are computed on application.

Density 0.6, seeds 11001–11016, 16 fights/cell, Bastion 1 rival + 4 minions, 45 s cap. Player win %:

| belief arm | feint | no feint | feint + 0.2 s | no feint + 0.2 s |
|---|---:|---:|---:|---:|
| guess | **50** | 38 | 0 | 13 |
| last | 19 | **63** | 0 | 0 |
| live | 38 | 38 | 0 | 0 |

Charge finishes: 4.7–7.8 per fight across cells — far too frequent for a set-piece. Empty finishes (intercept point more than 12 u from the player when the lock ends) run 75–99% everywhere, median miss 23–52 u. Exposed backs (`anyBack`, seconds with at least one in-range clear-line Bastion facing more than 120° away) are the one clean signal for the story under perfect control: guess gives 1.72 s/fight feinting vs 0.78 not feinting, and live gives 0.99 vs 0.67. But the deliberate player only out-wins its twin in the no-delay guess arm, harms itself badly against last (it returns toward the last-seen charge), and never wins with the delay in any arm. **As built, this is not yet a mechanic a merely human player can farm; it is a very readable way for a wall to be wrong too often.** Any rescue has to shorten or rarify the lock before it touches damage.

## 3. Requested set

In place. Intentionally no commentary here.

## Files

- Stationary subject: `brains/vane.mjs`, `measure_vane.mjs`.
- Player-caused sweep iteration: `brains/pass2.mjs`, `measure_pass.mjs`.
- Ghost charge: `brains/ghostcharge.mjs`, `measure_ghostcharge.mjs`, per-arm result JSON beside them.
- Every measurement command above ran to completion and exited.
