# Wonder — round 17: neighbours you've got used to

**Failures first.** (1) My headline guess fails: median active minutes stay 1 of 10 under habituation, same as control — the distribution goes bimodal instead (three maps transform, five stay fireworks). (2) The opening test regresses: 12/24 counts against the parent's 17/24 (my written tolerance was within 3), because a lit scout crossing steadily habituates mid-crossing and gets watched and shot less (scout deaths 24→12). (3) On the first two formulations habituation did nothing at all — oddity saturates in seconds — and the version that does something only does it when the first encounter happens to be survivable long enough for a habit to form. Guesses were written first in `guesses17.md`; scores below are against them, not against hope.

Setup: Veil copy `veil_habit.mjs` (Opus's `veil.mjs`, `calm` untouched at 4); sky on `petri/sky.mjs` (it had landed — independent delayed tracks, real pilot slot separate, side-fixed local Bastion no longer needed and not used here); new rules everywhere in this round (`bump:'game', heals:'all', wrecks:'soft'` in `createWorld`, death causes stated as gun/rock/wreck). Sky geometry is round 16's firework (spread 0.55, two midfield hulks on Shoal's list) deliberately: if habituation can't soften *that* sky, it isn't an answer.

## The mechanism, as built

In `note()`, the only place a sighting becomes oddity: each track keeps `typ`, its own typical unexplained-motion size, and `hab`, how used to it the network is. What this ship usually does is subtracted from what drift can't explain, scaled by both — `eff = max(0, raw − .92·hab·typ − .8·B.hab·B.typ)` — where `B` is the same pair for a *behaviour key* (speed band × towing-or-not), shared across ships. Habit grows with watched time (τ = 1.2 s of watching, practice-tuned; the first formulations at τ = 8 and pure scaling never beat saturation). A deviation large against the track's own typical size breaks habit exponentially; **firing a shot halves the shooter's habit** — a neighbour who shoots is news again, but not a stranger. A habituated track's *doubt itself* is discounted (×(1 − .96·hab)) and can be watched from farther away (watch distance 24 + 46·hab). Habits are forgotten over ~a minute unseen. No new state machine, no friend list: the same `odd`/`doubt` numbers, with a memory of what's normal inside them.

## Job 1 — simmer, and still burns?

*Exchange-active minute:* a minute counts if a crew pair is inside 70 u for ≥3 sampled seconds (proximity that could matter) **or** any of these land in it — cross-crew hit, acquisition of a foreign ship, midfield/brick tow start or delivery. Nearness alone under 3 s doesn't count. Timeline for every scored map: `onesky17_timelines.png` (bars = cross-crew hits per 10 s, blue = a pair inside 70 u, dots = tow starts, D = deliveries, x = kills).

Eight scored maps (690201–690208, 600 s, nobody flying):

| seed | control active min / alive / shots | habit active min / alive / shots |
|---|---|---|
| 690201 | 2 / 5 / 176 | **5 / 11 / 43** (Veil never fire; one late Bastion death by Shoal gun at 143 s) |
| 690202 | 2 / 7 / 166 | 1 / 6 / 307 (worse: habit delays nobody here) |
| 690203 | 1 / 6 / 145 | 1 / 7 / 148 |
| 690204 | 1 / 7 / 97 | 1 / 7 / 114 |
| 690205 | 1 / 6 / 69 | **5 by exchanges (4 by close-seconds) / 10 / 0** |
| 690206 | 1 / 6 / 181 | 1 / 5 / 152 |
| 690207 | 1 / 7 / 141 | **10 by exchanges (5 by close) / 9 / 106** — exchanges in all ten minutes, a war that never finishes |
| 690208 | 1 / 7 / 151 | 1 / 5 / 141 |

Medians: active 1 vs 1, alive 6.5 vs 7. **Guess 1 fails as stated** (wanted ≥6 active on ≥6 maps with ≥9 alive). What is true instead: habituation is bimodal. On three maps the first tow passes watched long enough (doubt about the tower visibly decays inside a tow — practice trace: 17.9 → 6.4 in three seconds of watching before any shot in earlier builds; in 690205 nobody ever fires and both hulks are worked around for ten minutes), and those maps simmer or smoulder all the way. On five maps some ship does something new in the first minute — a screen turn into the watcher, a tow that starts too close — a shot lands before any habit exists, and from there it's the old firework with the same casualty list. Dear-enemy needs a survivable first meeting; at 0.55 spacing with rail guns, about a third of first meetings are survivable. Nobody needed to die for a hull to change hands in any of this: every delivery in every run is by tow, and most gun deaths under the new bump rules really are gun (rock deaths are wrecks and the occasional Bastion ship; ship-ship contact is free, as in the game).

**Can it still be lit?** CARRY_PENDING

## Job 2 — dressed as a neighbour

TRICK_PENDING

## What it must not break

OPENING_PENDING Coasting through the table job against Veil (why.run, scored seeds): COAST_PENDING

## Three other normals (no building)

1. **The tow road itself.** Shoal run the same lane to the same pile every shift. A crew could get used to *a place having traffic*: the road is normal, off-road is news. Break it: the player cuts across country instead of using the road — same speed, same ship, wrong field. What breaks socially is worse than speed: a trespasser in the garden, not a stranger on the path.
2. **Shift rhythm.** Ordinary days have a tempo — sorting piles up, banks, quietens. A crew could know *what o'clock it feels like*: tow traffic thick at shift start is normal, the same traffic when the pile is finished is odd. Break it by arriving with a hull when nobody is working: right behaviour, wrong time. This is the one that makes "he's doing the usual thing" insufficient — he'd also have to do it at the usual time.
3. **The corpse queue.** In every sky so far, dead ships stay where they fell and get worked around. "There is a body by the lane" could become normal — crews route round it, nobody mourns — until the player *moves the body*. Nothing is less suspicious than a corpse and nothing more alarming than one that wasn't where you left it. Breaking that normal costs the player one harpoon press and buys every crew a reason to look at the same empty patch of sky at once.

## Files

- Brain: `veil_habit.mjs` (copy of `opus/brains/veil.mjs` + habituation in `note()`/`doubt()`/watch distance; `habit:false` reproduces the parent in the opening test exactly).
- Sky: `sky17.mjs` (on `petri/sky.mjs`), `onesky17_score.py`, `render_timeline17.py` → `onesky17_timelines.png`; data in `onesky/s17_*.json` + frames.
- Tests: `measure_opening17.mjs`, `measure_trick17.mjs`, `carry_habit.mjs` + `onesky_lead_habit.mjs` (lead's carry/onesky copies with the Veil swapped by env), `guesses17.md`.
