# Eight fights that only exist because enemies can be wrong

Premise for all eight: no live truth after sight breaks. A ship carries its last sighting forward in a straight line (Petri's `perceive`: reaction delay, then straight extrapolation capped at 1.5 s in the core helper, `age` exposed). Ships do not pool sightings unless a fight says they do. Ranked by: readable at 200 px × player can cause it on purpose × one clean control kills it.

## 1. Veil — They photograph a lie

- **Sentence afterwards:** "I was behind the rock the whole time — they finished my picture anyway, of where I'd never been."
- **At 200 px:** two green sightlines converge on empty space beside a rock while the real (blue) track exits the other side; the picture arc completes around nobody.
- **Single quantity:** stale-view age — a non-seeing ship's last-sighting age (≤3 s) still counts as a camera if its line to *its own believed point* is clear. Pair quality is the angle between the two ships' bearing lines to their own believed points.
- **Control kills it:** same brain, only currently-seeing ships (`seesFoe`) may form a pair. Ghost accumulation must go to zero.

## 2. Shoal — A screen for two players

- **Sentence afterwards:** "Half of them rushed to protect their wounded from where I *was*, and I shot him through the seam from where I *am*."
- **At 200 px:** the calf screen splits into two short dams on two different lines from the calf, with a visible gap at the true gun line.
- **Single quantity:** dispersion of per-ship perceived player positions (mean pairwise distance between `perceive()` points).
- **Control kills it:** pool the freshest sighting to every ship before the calf cost; one segment, one screen.

## 3. Bastion — The wall charges a ghost

- **Sentence afterwards:** "The whole wall shoulder-charged the exact spot I would have been if I hadn't stopped — in perfect formation, at nobody."
- **At 200 px:** a synchronized front sweeps across an empty point ahead of the player's track and overshoots together; brake hooks behind it.
- **Single quantity:** ghost error at burn start = distance between extrapolated crossing point and true player position when the volley commits.
- **Control kills it:** decide from last *seen position* with no extrapolation (Astra's 0/32 condition), or remove the steering hold so the burn can be re-aimed.

## 4. Veil — They triangulate inside a rock

- **Sentence afterwards:** "Their two best views crossed inside the asteroid, so they set up around a point inside solid rock and shot the stone."
- **At 200 px:** two sightlines cross inside a grey rock circle; ships hold station facing the rock's centre while the player track slips along its far edge.
- **Single quantity:** triangulation residual — closest approach between the two bearing lines (large residual = no real common target).
- **Control kills it:** require residual below a small threshold before the pair counts or stations are paid.

## 5. Shoal — The rumour wave

- **Sentence afterwards:** "You could watch the news travel — ship by ship turning to where I used to be, like a stadium wave arriving after the match moved."
- **At 200 px:** a visible turning wave propagates along the squad at hop speed, always one bend behind the player's actual track.
- **Single quantity:** information-age gradient across the squad (newest minus oldest sighting age) under hop-limited sharing (e.g. within 18 u, every 0.25 s).
- **Control kills it:** pooled sightings (zero gradient) — or pure own-eyes with no hops (no wave, only scatter).

## 6. Bastion — The captain's eyes

- **Sentence afterwards:** "Three of them could see me standing there, and the whole wall turned away because the captain was still watching where I'd been."
- **At 200 px:** a coherent line rotates *away* from the visible player track in unison, following one ship's stale bearing.
- **Single quantity:** captain's belief error (distance between captain's perceived point and truth), adopted by all.
- **Control kills it:** each ship follows its own sighting for facing; the wall frays instead of rotating as one.

## 7. Veil — No consensus, no sync

- **Sentence afterwards:** "I split their views with one rock and the whole squadron just… held its breath, flying straight, waiting to agree."
- **At 200 px:** spaced ships freeze their manoeuvring into parallel straight tracks for a beat while the player crosses between them.
- **Single quantity:** pairwise belief dispersion crossing an agreement threshold (e.g. 5 u) that gates the next sync/replan.
- **Control kills it:** let any single current sighting authorise the sync; the freeze window closes.

## 8. Bastion — The haunted pass

- **Sentence afterwards:** "I never crossed. They saw me cross, gave up the pass to defend the next one, and I walked through the door they abandoned."
- **At 200 px:** an intact line lets go and migrates deeper while the player is still on the near side; the first gap stands empty.
- **Single quantity:** ghost plane-crossing — extrapolated position crosses the defended plane while the true position has not (Astra's feint, run at squad scale).
- **Control kills it:** side-of-plane decided from last seen position only, never extrapolated (Astra's 0/32).

**Build order note:** #1 is built and measured this round (`wonder/brains/ghostphoto.mjs`) because its quantity is one eligibility rule in an existing brain, its control is that rule switched off, and its failure is visible without labels: picture progress while a pair member cannot see the player.
