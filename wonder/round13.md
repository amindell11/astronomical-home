# Wonder — round 13

**Failures first, and the headline is the conflict you predicted.** Fixing hole 2 (they let you shoot them) eats hole 1's safety margin, and neither fix fully passes. On the gun check (24 seeds/cell, 610401–610424), the staring squads still hurt a 49 u kiter less than today's in all three factions (damage 9/4/15 against 31/8/20) and hurt Veil's rush pilot half as much (49 vs 71) — the pass mark fails there. On approach (12/cell, 610501–610512), a Shoal pilot who leaves on the clock at 5 s is now hit in 4/12 and a parked watcher in 10/12, both worse than round 12 on its block. One panel of the point sheet (22) contains no ships in frame. Details and the mechanism below; I would rather ship this tension stated than tune it invisible.

## Hole 1: noses all the way round, feet on the job

Changes in `brains/ordinary.mjs` (`{mind:true}`, round-12 version preserved as `brains/ordinary_r12.mjs`):

- **Stare:** the nose blend now saturates by sight, not by distance to the work: weight `clamp((62 − ship→intruder)/17) × freshness`, blended toward the *lead point*. At the 30 u freeze, noses are on the player, not a third of the way round. Feet keep the round-12 business/screen/wall/shadow costs unchanged.
- **Fire** is the ordinary alignment test plus a continuous work-footprint quantity: how far inside the visible work the perceived intruder is (pile and each wreck; across Bastion's wall line; inside Veil's subject radius or breaking a survey sightline), plus damage terms below. They shoot what steps *into the work*, which is geometry a player can see, not a warning state.

Sheets for blind judging, keys in files and nowhere else: `point_sheet.png` (24 panels, some with nobody there, seeds 610601–610624, your point-test shape: frozen at first shot or 30 u) and `shoot_sheet.png` (24 panels: half ending 1 s before a first shot that really came, half 1 s after a clock pilot turned away with no shot fired; seeds from 610701). Generation: `make_point.mjs`, rendering `render_point.py`.

Approach re-measure (`measure_approach.mjs`, stare version, 12/cell): slow approach first shot 8.4/10.6/7.6 s and windows (reaction→hit) 6.1/5.9/10.3 s median where formed — Veil's window is no longer negative on this block, though its "mind" geometry was already true before arrival in 6/12 slow runs, so treat Veil timing as soft. Clock-leaver (turns at 5 s, no cue): hit 4/12 Shoal, 0/12 Bastion, 0/12 Veil. Parked watcher: 10/12 Shoal (the pilot parks 35 u from the pile, which on these seeds is beside a wreck — inside the work, fairly warned), 0/12 Bastion, 0/12 Veil. Passby: 6/12, 1/12, 1/12.

## Hole 2: being shot is in the want now

Two continuous quantities, both from things a ship can know: its own and its mates' recent hits (`sinceHit`, team-max) and team hull lost. Together as `surv`: business costs scale by `1 − 0.85·surv`, a pressure cost pays for closing to own gun range (`22·surv^1.5`, ring at min(range·0.55, 18)), the nose blend saturates onto the intruder, and the fire quantity adds the same damage terms. Nobody is hit → `surv = 0` → round-12 behaviour untouched. No switch: every term is the same function at 0.

Gun check in your shape (`measure_gun.mjs`, Neon's `getR3Player` pilots, 24/cell, 610401–610424), mean damage done to the pilot, stare vs today:

| pilot | Shoal | Bastion | Veil |
|---|---|---|---|
| kite49 | 9 vs 31 | 4 vs 8 | 15 vs 20 |
| flank_behind | 70 vs 69 | 85 vs 76 | 29 vs 44 |
| rush | 154 vs 138 | 147 vs 125 | 49 vs 71 |
| circle | 135 vs 141 | 139 vs 153 | 70 vs 83 |

Close pilots are now answered (pilot deaths: Shoal rush 50% vs 42% today, Bastion rush 50% vs 13%). The 49 u kiter is not, anywhere. Trace (`trace_gun.mjs`) shows why in one line per faction: Shoal guns reach 30 and the kiter holds 49 from the nearest hull — return fire needs a chase the work keeps interrupting; Bastion guns reach 50 but Bulwarks (19–20 u/s) cannot close on a 25 u/s hull, and today's damage there comes from spawn geometry (ships start on a 45 u ring, already in range, all chasing); Veil's rail and rippers connect least from survey/shadow positions even with shadow faded by damage. **The finding:** a readable warning (stare first, shoot when the work is stepped in) and punishing a standoff sniper are different wants wearing one nose. The first delays every shot until geometry says the work is threatened; the second needs ships to abandon the work *before* damage proves the point, which is today's ring-chase and exactly what makes today's warning unreadable. With damage as the trigger quantity, the first free shots are the price of the conversation — I can move the price (footprint radii, pressure weights) but not to zero on both sides with these hulls and guns.

## Attack: three whole lives

Probes: `measure_attack.mjs`, oblivious one-verb pilots, 8 seeds (610801–610808), plus each author's own break tests. Small blocks — treat percentages as smoke, not scores.

**Neon — Shoal Scavengers (`neon/brains/shoal.mjs`).** Cheapest way to make it look stupid: shoot first, *then* try their own mercies. Their report already has it — feeding a wreck after firing (9% escaped) does not beat running empty-handed, because one ship collects while three run you down; the goodwill meter zeroing instantly on your first shot is a hidden cliff in an otherwise continuous want. One-verb player who never notices: **kite49** — in my probe it is never killed by mk5 (0/8, 19 mean damage), though Neon's own metric counts squad exits differently, so "clears" are not comparable; never-dies is. Sentence after losing: author wants *"they bolted my own ship on and shot me with it"*; the sentence the numbers give is *"I fed them a wreck and they shot me anyway"* — the betrayal runs one way, and players will read the instantly-zeroed goodwill as the game lying about the trade.

**Astra — Bastion carrier (`astra/brains/carrier.mjs`, round 3 report; round-4 exposure build had not landed as a brain when I checked).** Cheapest stupid-maker is Astra's own: **just move**. With nothing to defend, north-vs-south steering is worth −4.5 [−14.0, 4.9]; the whole turn only matters at a berth you must stay near, and their brawl numbers show notched plates doubling *accidental* turns (28 vs 17 of 128 at 16 u) — the readable hangar is also a fumble surface. One-verb oblivious player: **chase-nearest**, measured by Astra to erase the effect entirely. Sentence after losing: author wants *"you can leave, the disabled ship can't"*; in empty space the actual sentence is *"why was I standing at the door?"* — the build needs its berth shipped with it or the lesson evaporates.

**Opus — Veil messenger/doubt (`opus/brains/messenger.mjs`, `doubt.mjs`; no separate whole-Veil report landed beyond round 2).** Cheapest stupid-maker: **weave and keep running** — Opus's own runner table has a weaving runner losing Veil least well fixed (+heading still leaves 7–12 s spells, and fancier lies add nothing on the flown rules: the heading fix that catches runners catches liars, −0.00). My probe: oblivious **circle** clears the forward-eyes gaze version 8/8 taking *less* damage than against today's eyes (23 vs 38) — a pilot who never thinks about sight cones is barely taxed by them in a 1v4. Sentence after losing: author wants *"they came where the last ship told them"*; the sentence supported is *"they landed where I was anyway"* — Opus says as much (ship one rule for every faction), and I'd listen.

## Five wild ones

**1. The finished work is the loot.** Nobody remembers you left them alone — but the sector does, physically. A sorted pile, a finished breakwater line, a surveyed rock with vanes planted are *done work* sitting in space. Let a sector's squads finish and their work becomes infrastructure: the pile is pre-gathered salvage, the wall is cover that faces the way they built it, the survey marks the safe lane. Shooting workers mid-job doesn't just make a fight, it leaves the sector permanently unfinished — looser wrecks, a gap in the wall, an unmapped rock. Restraint becomes an investment with a visible return address, no reputation number anywhere.

**2. Spend the lie on somebody who can't move.** Opus's lie buys 20–30 s and Astra's disabled hull can't spend a second of it — but *you* can spend it for it. Kill the last witness in the wrong place, then use the bought half-minute to tow your own disabled wingmate into the one place the next squad's want already protects: inside Bastion's shadow line, onto Shoal's pile (where it is, legally, a hull), behind Veil's subject rock. The lie is the tow window; their ordinary day is the bodyguard. Rescuing by misdirection plus somebody else's housekeeping.

**3. The messenger is a ship, so escort it.** If squads arrive where they were told, then memory between fights has a hull, a speed, and a route. A crew you left alone finishes its work and *leaves* — and what it tells the next squad is the sighting it carries. Let the player see the leaving ship and choose: let it go (it reports where you were, honestly stale), shadow it (it leads you to the pile, the dock, the next worksite), or be seen by it somewhere false on purpose. Reputation stops being a ledger and becomes traffic you can intercept, follow, or feed.

**4. Park your own wreck as town planning.** You can leave; your dead ship can't — so choose where it dies. A hull abandoned in the carrier's lane becomes next launch's obstacle; on the Shoal pile's approach it becomes their next sorting job and moves the pile; across Veil's survey baseline it breaks a sightline they will spend a sector re-measuring around. Losing a ship in the right postcode is interior decoration with consequences, and "I died there on purpose" is a sentence no other game lets you mean.

**5. Chain the conversations into a smuggling route.** Each faction's tolerance is paid in a different visible currency — a wreck towed pile-ward, a berth kept clear of launches, a sightline unbroken. A route through three sectors that threads three worksites, doing one small correct thing at each (drop the rope inside the ring, cross behind the wall, pass through the shadow without eclipsing), is a smuggling run whose checkpoints are body language. Fail one and you haven't triggered an alarm state — you've just had three noses come round early, and the whole route gets shorter. The win condition is arriving *unshot and unhurried*, with every crew still working behind you.

## Files

- Brain: `brains/ordinary.mjs` (stare/pressure/gate), controls `brains/ordinary_r12.mjs`, `brains/ordinary_r11.mjs`.
- Approach/gun: `measure_approach.mjs` (+ `approach13_*_stare.json`), `measure_gun.mjs` (+ `gun_*.json`), diagnostics `trace_gun.mjs`, `trace_gate.mjs`.
- Sheets: `make_point.mjs`, `render_point.py`, `point_sheet.png`, `shoot_sheet.png`, panel data under `point/`, keys in files only.
- Attack: `measure_attack.mjs`, `attack_neon.json`, `attack_opus.json`.
