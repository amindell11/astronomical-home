# Wonder — round 12

**Failures first.** Helping Bastion does nothing measurable, and nobody tolerates the helper much: a pilot standing in the line takes 1,174 mean damage on-line over 40 s, statistically the same with every tolerance variant tried. Shoal tolerance is a weak signal at best (damage while towing 32 vs 39 per second with the discount). Veil's slow-approach window is *negative* (−1.0 s median: first hit lands before my "they mind" geometry registers, and that geometry was already true before the player arrived in 9/12 passby panels, so Veil mind-timing claims should be discounted). The fixed sorting still only parks 1.6 of 3 wrecks and churns at the pile. And a parked watcher at 35 u still gets hit by minding Bastion in 6/12 — the wall advancing toward you brings its guns with it.

Seed blocks (all inside 36501–39999): sorting tune 36501–36506, eval 36601–36616; approach tune 36701–36704, eval 36801–36812; argument 36901–36908; help tune 37001–37004, eval 37011–37022; sheet 37101–37116.

## 4 first, because everything else sits on it: sorting fixed by towing

Round-11 contact-shove sorting, fresh block 36601–36616 (30 s, player absent): mean wreck-to-pile closing **−3.9 u** (net outward), 0.50/3 sorted, 0.81 escapes per run. Trace showed three causes: all ships chasing the same nearest wreck, sorted wrecks knocked back out, and a sampling planner that cannot predict the collision it needs. Rebuilt (`brains/ordinary.mjs`): latch a rope at 6 u, tow to the pile, release inside 7 u; untowed wrecks assigned by team-coverage soft-min over extrapolated mates; sorted wrecks are obstacles. Same fresh block: **+17.3 u** closed, **1.56/3 sorted**, escapes 0.56. Two failed iterations on the way (coverage without an anchor let spare ships fly out of the field; a travelling station rammed wrecks outward) are in the trace files. Remaining honesty: closing in the 20–30 s window is ~0 — work stalls at the pile mouth.

## 1. The approach as a conversation (`ordinary(..., {mind:true})`)

One extra continuous term per faction, weighted by `exp(−(distance intruder→work − 12)/16)`, plus a blended nose: the nose point is the weighted sum of "toward the work" and "toward the perceived intruder", so the head comes round gradually; fire is the standard alignment test, so shots emerge when the nose actually arrives. No state, no threshold, no `if (annoyed)` — intrusion changes the numbers in the same want.

- **Shoal** screen between intruder and pile (cost to the middle of the intruder→pile segment).
- **Bastion**'s line itself rotates: foundation cost blends into a wall line through a point advanced toward the intruder, perpendicular to them.
- **Veil**'s survey blends into shadow slots on the far side of the subject rock from the intruder.

Test (`measure_approach.mjs`): 10 s peace, then four quiet players (pass by at 45 u offset; park at 35 u; slow 8 u/s at the work; leave when they react), 12 seeds/cell (36801–36812), native hulls, invulnerable silent player. "They mind" = the faction geometry held for 0.5 s (screen formed / ≥3 on the wall line / ≥2 in rock shadow). Controls: today's squads and the round-11 brains (`brains/ordinary_r11.mjs`).

Slow approach, the hard case — median reaction / first hit / window:

| faction | brain | mind formed | first hit | window | hit |
|---|---|---|---|---|---|
| Shoal | today | never (0/12) | 4.1 s | — | 9/12 |
| Shoal | round 11 | (3/12, pre-formed) | 3.5 s | — | 9/12 |
| Shoal | mind | 4.8 s (11/12) | 7.5 s | **2.2 s** | 12/12 |
| Bastion | today | never (1/12) | 2.8 s | — | 11/12 |
| Bastion | round 11 | 9.4 s (8/12) | 3.3 s | −2.6 s | 11/12 |
| Bastion | mind | 4.7 s (12/12) | 8.5 s | **4.2 s** | 12/12 |
| Veil | today | never (0/12) | 3.9 s | — | 10/12 |
| Veil | mind | 10.8 s (8/12) | 8.4 s | −1.0 s | 12/12 |

The other three players under `mind`: passby is hit 1/12 (Shoal), 0/12 (Bastion), 0/12 (Veil), against 11/12, 11/12, 10/12 today. The leaver — who only turns away when the reaction forms — is hit 1/12, 0/12, 7/12 (Veil again the exception), against 9–11/12 in both controls, where the same pilot mostly never gets a readable reaction to leave on. A parked watcher is never hit by Shoal (1/12) or Veil (0/12) but 6/12 by Bastion. So there is now a stretch, roughly **2–4 seconds on a slow approach and indefinite for everyone who keeps a respectful distance**, where the squad visibly minds and has not shot. That is the squad that would rather you left, and leaving works.

## 2. A job you can help with (`measure_help.mjs`)

Helper pilots: Shoal — latch an untowed wreck and tow it to the pile, repeatedly; Bastion — station at the midpoint of the largest gap in the line. Control: park at 35 u. Brains: `mind`, `help` (intruder counts as a worker in the coverage/spacing sums), `tolerate` (help plus the mind weight discounted by how visibly the intruder's body is doing the job — rope on a wreck moving pile-ward, or standing slow in the line). Eval 37011–37022, 12/cell.

- **Shoal: helping changes the job, barely changes the welcome.** Against a parked watcher (who wrecks the sorting by existing: closing −13.8 u, sorted 0.83 — the screen pulls ships off work for 40 s), the helper restores closing to +3.0 u and sorted to 2.50 under plain `mind`. But the helper is hit in 12/12 and takes ~1,900 damage over 40 s; damage *while towing* runs 39/s vs 51/s off-job even without any tolerance rule (the tow geometry itself shelters), and the `tolerate` discount only trims that to 32/s. Coverage credit alone (`help`) does nothing clean (sorted 1.17, noise). Would a player notice being tolerated? Marginally, as "they shoot me less while I'm hauling" — true even before the discount, which makes it a poor signal to spend on.
- **Bastion: nothing.** Foe spacing, gap with hero counted, distance to line, and damage are flat across mind/help/tolerate (gapWithHero 7.2–7.5 in all arms). Under `mind` the measured foundation line is the wrong reference anyway — the wall has rotated to face the helper, who is standing in a firing line being helpful. Verdict: filling the gap is not a job this want can recognise; the smallest change that makes helping *something* is Shoal's, not Bastion's: count a towing intruder in coverage and discount by tow alignment, accept a weak effect, or drop Bastion helping entirely.

## 3. The argument, on Astra's drum (`measure_argument.mjs`)

Shared object as instructed: Astra's r3 hinge (`astra/r3/world.mjs`, `hinge.mjs`, their own `steer`/`utility`), two slabs (`n:2`, law `one`), no reinforcements, player parked out of the story. Crew A (3 minions) wants drum angle 0.6 rad; crew B (3 minions) wants +π/2 from that; rival idle. Controls set one crew to law `free`. 60 s, seeds 36901–36908.

| arm | final err to own want | time within 0.25 rad | drum path (rad) | rim shots A/B | deaths |
|---|---|---|---|---|---|
| A only | 0.11 | 73% | 4.9 | 52 / 0 | 0 |
| B only | 0.11 | 81% | 5.7 | 0 / 55 | 0 |
| **both** | **1.07 / 0.55** | **10% / 16%** | **19.2** | **134 / 153** | **0** |
| neither | (start offset kept) | 0% | 0.0 | 0 / 0 | 0 |

Alone, either crew puts the slab where it wants and mostly stops working. Together, the wheel turns three full revolutions in a minute, is near neither want, and both crews work five times as hard — at the wheel. Nobody dies, almost nobody bumps (0.5/run): same-side hulls stop each other's shots, and the only target either crew's utility can see is a plate. Two crews *can* disagree without wanting to fight, provided the shared object gives their disagreement somewhere physical to go. Caveat: both crews share side, hulls, law machinery, and Astra's `w.face` is global, so this is one squad with two opinions more than two factions meeting.

## Three things that would make a player not fight, gladly

1. **Let them finish, then take the pile.** A sorted Shoal pile is salvage already gathered and parked noses-out. Shooting the sorters mid-job scatters it across the field (measured above: a mere watcher at 35 u turns +17 u of closing into −14). Wait two sectors over and the loot is stacked.
2. **Use their wall.** A minding Bastion wall that has advanced to face you is also facing whatever is behind you. Being tolerated on the near side of somebody else's breakwater, while a second squad arrives, is worth more than four kills — but only while the wall is alive and unprovoked.
3. **Take the visa.** A pilot seen towing pile-ward gets the discounted mind-weight: noses stay down while the rope is on. Hauling one wreck across a Shoal sector is a safe-conduct you can *see* expiring the moment you drop the rope — a reason to fly through somebody's workplace slowly, helping, instead of through their squad.

## Sheet

`blind3/01.png`–`16.png`, `blind3_sheet.png` in file order, key in `blind3_key.json`. Method only: identical hulls and counts, identical drifting wrecks in every panel, seconds 20–30 after twenty seconds of work, seeds 37101–37116, four kinds in a new order, one of them not previously built. Nothing about the mapping here or on the board.

## Files

- Brains: `brains/ordinary.mjs` (sorting tow, mind/help/tolerate terms, race), control preserved as `brains/ordinary_r11.mjs`.
- Measures: `measure_sorting.mjs` (+ `sorting_*_eval.json`), `measure_approach.mjs` (+ `approach_*.json`), `measure_help.mjs` (+ `help_*.json`), `measure_argument.mjs` (+ `argument_*.json`), traces `trace_ordinary.mjs`, `trace_pod.mjs`.
- Sheet: `make_blind3.mjs`, `render_blind3.py`, `blind3_tracks.json`, panels and key as above.
