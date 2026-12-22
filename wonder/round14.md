# Wonder — round 14

**Failures first.** (1) I could not break the table: across five waves and 34 faction-blind pilots on practice seeds 611001–611024, nothing is at or near the best pilot in all three rows, and every compound that fixes one row breaks another. (2) Job 2's reactive leaver — the pilot who leaves when the screen geometry forms — is still hit in 13/48, worse than the blind clock pilot's 2/48; the shape forms after the rope-drop radius is already crossed. (3) Messenger results are below; where they are weak I say so rather than dress them up.

## Job 2 first, because it worked: Shoal's trigger

**Root cause.** Round 13's "being shot" quantity was team-max `sinceHit` plus team hull lost. In this sim `sinceHit` resets on *any* damage — rock scrapes (`hurt(..., null)`), ship bumps, and the constant contact of towing work. Tracing the lead's seeds (28601–28606, `trace_clock.mjs`): at the first shot against the clock pilot the footprint gate itself was **0** in 5 of 6, but the damage term was 0.64–1.0 — mates had bumped something 0–1.6 s earlier, and cumulative work damage had eaten up to 29% of team HP before the player fired a shot (the player never fires in this test). Shoal broke and Bastion/Veil didn't because towing is the contact-heaviest job on the board. My round-13 claim that the gate was "working as written" was wrong; the gate was being opened by the work itself.

**Fix** (`brains/ordinary.mjs`, round-13 version kept as `brains/ordinary_r13.mjs`; stare nose untouched):

- *Attributed being-shot.* The brain tracks each mate's HP per tick; a drop on a tick where nothing was touching that ship — no rock, wreck, mate or intruder within contact distance — counts as a shot; contact scrapes don't. A crew knows the difference between being shot and scraping a wreck. This one quantity replaces `sinceHit`/team-loss in all three places (nose hurt, work-suppression/pressure, fire gate), for all three factions.
- *Drop the rope and stop* (Shoal only). A roped ship cannot fire, and cannot fire above 4 u/s either (the speed limit rises continuously with attributed damage, so real return fire is unimpeded: deliberate fire at a trespasser needs a stopped ship, snap fire under attack doesn't). Ropes are released when the perceived intruder gets properly inside the work (within 30 u of the pile / 16 u of the towed wreck — wider than the fire footprint at 16/6), and the tow/coverage work cost fades continuously over the same approach. So the sequence a player watches is: noses come round (62 u), ropes come off and work stops (30 u), ships stop, then the first shot (inside 16/6). No timer, no warning state — three radii of the same footprint quantity.

**Numbers** (fresh block 612301–612348, 48/cell, `measure_approach.mjs`):

| quiet pilot | Shoal hit | notes |
|---|---|---|
| turn round at 5 s (clock) | **2/48** | pass mark ≤5; lead's rerun of r13 was 36/48 |
| slow at the work | 47/48, first shot median 9.2 s, window 4.5 s | later than r12's 7.9 s |
| parked at 35 u | 6/48 (shots fired in 3) | was 10/12 in r13's small block |
| pass by | 2/48 | |
| leaves when the shape forms | 13/48 | shape is not the cue to wait for |

Bastion and Veil clock pilots: 0/24 each (612301–612324). On the lead's own seeds 28601–28608 the clock pilot is now hit 0/8 (7/8 before). Gun side (`measure_gun.mjs`, Shoal, 12/cell 612201–612212, mean damage / pilot deaths): rush 148/75% (today 145/75%), circle 116/8% (today 156/42%), flank 40/0% (today 77/8%), kite49 6/0% (today 17/0%). Close pilots answered; the 49 u kiter keeps the round-13 discount, stated there and unchanged here.

**Sheets.** `point14_sheet.png` (where is the player; seeds 612401+, some panels nobody) and `shoot14_sheet.png` (Shoal only: 1 s before a real first shot vs turned away in time; seeds 612501+), drawn at 60 u with nose polygons, wreck circles, rope lines, and strobe dots every 0.2 s so speed reads as dot spacing. Keys in `point14/key.json` and `point14/shoot_key.json` only — panel mappings nowhere else. Program-side nose proxy on the point sheet (kept in the key file): mean nose-to-hero error 21.4°. Panels with fewer than two ships in frame are recentred on the ship centroid (flagged in the key; point angles measured from the drawn centre) — round 13 had one empty panel and this one shouldn't.

*Lead's blind verdict, added after judging:* point 15° average (16/17 within 45°, 22/24 on anybody-there), shoot **18/24** using "three or more noses cross at one near point and nobody has a rope on" — the intended tell, read as designed. Bastion pointed worst (29°, both misses) because they face along the wall, not at you; my call is that's right for a crew whose want is cover — the stare already saturates as far as their want asks, and making wall-crew point like Shoal would cost the identity the sheets exist to show. Noted for next sheets: draw ships 1.5× bigger.

## Job 1: breaking the table — I couldn't

Method: copied `lead/table.mjs` to `wonder/table14.mjs` (his untouched), ran through a worker pool (`table_pool.mjs`, raw output in `table14_out/`). All numbers below are percent out alive, kind `new`, 24 practice seeds (611001–611024) unless stated. The lead's held-out table (BOARD, 29601–29664) put the rows at 100 (noseaway) / 53 (throw) / 97 (behind) or 86 (coast+missile); my practice rows run easier (throw scores 92 here), so judge gaps within a table, not across.

Baseline eight, my practice rows: Bastion — noseaway 100, burn 96, throw/shoot 92, behind 79, coast 8, missile 4, backoff 0. Shoal — throw 92, noseaway 83, burn 62, shoot 33, behind 21, coast 12, missile/backoff 0. Veil — behind 88, missile 83, shoot 46, backoff 38, coast 29, throw 17, burn 4, noseaway 0. Already no single winner; everything after this was trying to change that.

What I tried, one sentence each, and what killed it:

- **Longest way round** (`wide`: back out to a 78 u ring between stops, dive straight in): 92/75/8. Helps Shoal (+13 over burn), costs Bastion a little, Veil doesn't care — you still have to sit on their stops.
- **Wide + nose away** (`widenose`): **100/88/0**. Matches or beats the row winners on Bastion and Shoal. Veil still wipe you: you burn in the open the whole way.
- **Wide + nose away + throw a hull away from the next stop** (`thrownose`, frozen below): **100/92/0**. Best two-row pilot I have.
- **Burn only while no nose is on you** (coast reimplemented three ways — drift-match, normal-thrust nerve, hard nerve): Veil 8–29 alone and it destroys the other rows (Bastion 8–17, Shoal 12–38). Slowing down inside other people's work is its own punishment: long dwell under Bastion's hatches and inside Shoal's ground.
- **Coast + nose away + waste a missile when stuck** — the Veil winner rebuilt with correct headings (`hushnoseP3M`): 67/0/79. Veil nearly matches (79 vs 83), Shoal falls to zero. Adding wide legs (`allquietP3M`): 46/17/42 — the combination is worse than either parent everywhere.
- **Waste a missile while flying normally** (first/stuck triggers × burn/wide/noseaway inners): Veil 0–25. The missile only helps if you are otherwise boring; fired from a burning ship it's a second interesting thing, not a distraction.
- **Cold dwell** (engines off inside 12 u of a stop, drift through the dwell): Veil 0. The burns that count are arriving and leaving, not sitting.
- **Wait far away 35 s first** (`waitwide`, `waitquiet`): worse than not waiting on every row (79/67/0 vs 92/75/8). Waiting lets Shoal finish sorting and Veil finish their picture; a settled crew is harder, not easier. (No landing happens while four are alive, so there is nothing to wait out.)
- **Hide behind their loose hulls** (`shieldburn`): 79/71/0. **Hide behind rocks** (`occlwide`, `occlnose`): occlnose takes almost no damage from Bastion or Shoal (mean 19/10) and scores 0/0/0 — it hides so successfully it never does the job, because the stops are out in the open. My favourite failure of the round.
- **Fight from behind, wide or close-triggered** (`widebehind`, `wb35`, `wb45`): Veil 50–96, Bastion 4–29, Shoal 4. Fighting is the Veil answer and it actively feeds Shoal; restricting it to close range doesn't save the job, it just starts the fight standing on the stop.
- **Everything at once** (`throwmissile`, `allquiet*`): best worst-row of the search is the table's own `shoot` at 33 (92/33/46), then `throwmissile` at 25 (96/79/25). A compound whose clauses each handle one faction isn't a costume-breaker; it's evidence the other way.

**Frozen pilot** for the lead's unseen maps (29901–29964 untouched by me): `frozen14` in `wonder/table14.mjs`. One sentence: *"Hook the nearest loose hull and throw it away from your next stop, come at every stop from far outside, and keep your nose turned away from everything they guard."* Practice per row (24 seeds): Bastion 100%, Shoal 92%, Veil 0%. Confirmation on the untouched practice remainder is in the table below. It matches two rows and concedes the third; if it holds on the lead's maps, the table's separation lives or dies on Veil — which is where his own run already puts it.

Confirmation on the untouched practice remainder (611025+, 41–45 per cell, 658 of 720 planned runs — the pool run ended early; cells stated honestly): frozen14 **Bastion 100%, Shoal 82%, Veil 0%**, against noseaway 100/69/0, throw 98/80/11, behind 68/16/91, missile 5/0/77 on the same seeds. The frozen pilot was not a 24-seed fluke on the two rows it wins.
**Table correction (lead, round-15 brief):** all of the above ran on my copy of his *practice* table, not the frozen one — middle stop 21 u instead of 10 u, and Shoal with the hand-written goodwill still in. His score of the frozen pilot on that same older table, maps 29901–29964: 100/83/0 against throw's 91/75/23. A rerun on the real table is his; expect the absolute rows, especially Shoal, to drop.

## Job 3: the messenger is a ship

Built smallest (`measure_messenger.mjs`, 12 seeds/cell, 613001–613012): a Shoal crew late in its shift (wrecks started 9–15 u out) finishes, leaves for an exit 125 u away, and 4 s after the last ship despawns a fresh ordinary squad lands on a 30 u ring round the crew's last sighting of the hero (messenger) or round the pile (control). Hero choices: stay visible at A (45 u out), visible at A then relocate to B, hide at B and show at A only at the end, rush the last ship out, or follow it at 35 u. After they leave, every hero makes for the finished pile and sits on it; the measured pay is seconds there before being seen/hit (35 s cap).

**Nothing pays.** Median time-to-hit at the pile, messenger vs control: stay 3.5 vs 2.6 s, move 1.3 vs 2.7, false 2.7 vs 2.7, block 4.4 vs 3.6, follow 4.2 vs 2.0. Seen essentially at spawn in every cell; the sitting hero ends alive in 0–1 of 12 per cell. Blocking works mechanically (messenger killed 7/12, report suppressed) and buys nothing. Following does track them (hero a median 54 u from the exit at despawn, against 125 u if you stay) and keeps the report fresh (age 4 s vs 10–11), and still buys about two noisy seconds. Two design notes before anyone over-reads this: the loot test sits the hero *on* the new squad's worksite, the one place their want takes them anyway within seconds, so landing position can only ever buy travel time; and leaving ships under my harness don't shoot back, so block's 7/12 is optimistic. But that first note is also the finding: a report that only moves a spawn ring is spent the moment the new squad's ordinary day starts. Opus's arrival rule at least makes them *go to* the sighting; mine only starts them near it, and starting near it is worth 0–2 s here.

**Killing it in this form.** The surviving kernel is not the landing — it's that the leaving ship is followable traffic. Following was the only choice that changed what the player *knows* (where they go) rather than where the next squad starts, and this build had nothing at the exit worth knowing. If the exit ever becomes a place (dock, next worksite, the pile's buyer), the messenger is the signpost; until then, "the next squad lands where it last saw you" should ship, if at all, as Opus's investigate-the-sighting rule, not as spawn placement.

## Files

- Brain: `brains/ordinary.mjs` (attributed shot; Shoal rope/stop), prior `brains/ordinary_r13.mjs`, `ordinary_r12.mjs`, `ordinary_r11.mjs`.
- Approach/gun: `measure_approach.mjs` (+ `approach14_*.json`), `measure_gun.mjs` (+ `gun14_*.json`), diagnostics `trace_clock.mjs`.
- Sheets: `make_point14.mjs`, `render_point14.py`, `point14_sheet.png`, `shoot14_sheet.png`, panel data and keys under `point14/` (keys in files only).
- Table: `table14.mjs` (copy of the lead's, plus candidates and `frozen14`), `table_pool.mjs`, `table_score14.py`, raw runs in `table14_out/` (wave1–wave5, confirm).
- Messenger: `measure_messenger.mjs`, `messenger.json`.
