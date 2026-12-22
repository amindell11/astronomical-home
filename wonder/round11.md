# Wonder — round 11

**Failures first.** Both carried losses fail the test this round set: on the scored blocks neither one changes what the best tactic *is*. Frozen per-arm picks gain exactly **0** over the best fixed tactic for the pod (51/56 denied either way) and **0** for the worn hull (46/56 cleared either way). The pod rescue the loss exists to enable almost never happens (4 recoveries in 196 first-fight openings, 0 in 196 taken openings; the dedicated shove pilot dies in 22/28 and 17/28). The tail-attack pilot built for the worn hull clears 1/28 against it. Per instructions, both are dropped below as designed — with the salvageable parts named. In part 2, one of the three ordinary builds is weak by its own metric.

Seed discipline: tuning/smoke block 35001–35099 discarded. Pod freeze 35201–35220, score 35301–35328. Worn freeze 35401–35420, score 35501–35528. Ordinary/pre-notice 35601–35612. All within the assigned 35001–39999. Extra bots (`shove`, `escortkiller`, `behind`) use visible geometry only — pod position, foe nearest the pod, a plated ship's nose and drawn plate; none takes a faction argument or reads brain state beyond drawn bodies.

## 1a. Loss 1: the pod (`brains/carryover.mjs`, `pod-mid` / `pod-taken`)

Build: the pod is a physical body (215 t, no thrust) midfield between two docks (30 u each way). The crew (4 Bulwark minions on today's Bastion weights; the rival hull became the pod) flies one extra cost: stand 1 u behind the pod on the far side from home, with velocity toward home paid near it — contact does the pushing, no roles, no phases. Fight 1 opens `pod-mid` (pod at 0, crew scattered 24–34 u). Fight 2 after they got away with it opens `pod-taken`: pod at +8 moving their way, crew already on the pushing side. Control second fight is `pod-mid` again on the score block. Primary metric: **Pod recovered**. Secondary: alive-and-not-taken ("denied"), reported separately so clock/wipe wins cannot hide as rescues.

**Fight 1, does the loss happen?** Rarely. On the score block as fight-1 openings, "They took the pod home" occurs 10/196 (5%) across seven tactics: the crew is usually wiped (kites average 3.8–3.9 of 4 kills) before a ~30 u push can finish. Recoveries: 4/196, one each for circle, slash, shove, escortkiller — incidental, not a tactic.

**Freeze picks** (denied, 35201–35220): mid — kite and kite49 tie 20/20; taken — kite49 17/20.

**Score** (denied of 28, 35301–35328):

| tactic | mid (control) | taken |
|---|---:|---:|
| rush | 18 | 21 |
| circle | 23 | 19 |
| slash | 11 | 20 |
| kite 38 | 27 | 24 |
| kite 49 | 27 | 24 |
| shove | 4 | 8 |
| escortkiller | 22 | 19 |

Frozen per-arm picks: 27 + 24 = **51/56**. Best fixed tactic (kite or kite49): **51/56**. Gain **0**. What the carryover does change: took-home verdicts (taken score: 4–9 per tactic vs 0–3 in mid) and mid-table order (rush and slash deny *more* often when behind; circle and escortkiller less). The top never moves. Rescue in taken openings: **0/196**.

**Verdict: drop the pod as a rescue mechanic in this form.** Two causes, both measured: the push is slower than the crew's lifespan, so the contest is decided by wiping pushers at distance — backing off again; and a pure shove under four guns at contact range is suicide (died 22/28 mid). What might survive: the *opening* (it starts in their grip, moving) as story/difficulty, and a two-stage player verb (kill pushers, then shove) which no pure bot here plays — untested, not claimed.

## 1b. Loss 2: your hull on their prow (`worn` / `worn-none` / `worn-noshield`)

Build: Shoal rival + 3 minions on the combat-only scrap-weld brain (flight identical across arms). In `worn`, the rival opens fight 2 with one 80 t prow plate from the player's previous hull: it physically blocks shots (Neon's weld geometry, prow slot), adds mass/inertia, carries no gun. `worn-none` is the same second fight with nothing taken. `worn-noshield` keeps the mass, lets shots through. Fight-1 trigger is the player's death: on the worn-none score block the hero dies 59/196 (never under either kite; 17–18/28 under rush and behind) — the loss only ever happens to players who close.

**Freeze picks** (35401–35420): none — kite 20/20; worn — kite49 13/20 (kite 12).

**Score** (cleared of 28, 35501–35528):

| tactic | none | worn | mass only |
|---|---:|---:|---:|
| rush | 11 | 0 | 17 |
| circle | 17 | 0 | 13 |
| slash | 22 | 1 | 22 |
| kite 38 | 28 | 9 | 28 |
| kite 49 | 28 | 18 | 27 |
| cover | 19 | 0 | 23 |
| behind (tail station) | 10 | 1 | 24 |

Frozen per-arm: 28 + 18 = **46/56**. Best fixed (kite49): **46/56**. Gain **0** — the carryover only breaks the kite/kite49 tie toward *more* distance. The ablation is clean: mass alone is neutral-to-helpful to the player (behind jumps 10 → 24 against the sluggish carrier); blocking is the entire effect (5–34 blocked shots per fight by tactic). What does change is the viable set: every closing tactic goes to 0–1/28, including the purpose-built tail attack (kills 0.39/fight, dies 27/28 — with escorts alive the carrier keeps its plated nose on you and the tail station is inside everyone's range; Neon's flank result was against a lone boss).

**Verdict: drop as designed.** Worse than neutral for the programme: the plate punishes exactly the revenge-rush the loss is meant to provoke and rewards colder distance — backing off, further. Salvageable only where the carrier can be isolated (lone boss geometry already on the board) or if killing escorts first is the intended two-stage answer; that composition is untested here.

**Shared caveat for 1a/1b:** every pilot is one pure verb for 60 s. Both losses might reward *sequenced* play (thin the escorts, then shove/flank) that this test cannot see. That is a reason to test compositions next, not a reason to keep either loss on this evidence.

## 2. Ordinary days (`ordinary.md`, `brains/ordinary.mjs`)

Ten businesses in the side file — Shoal sorting the dead / tow-rights racing / scrap market; Bastion breakwater-laying / reversing drill / a burial procession; Veil rock survey / vane-tending / listening watch; plus one two-crew argument over a shared wreck. Built best-per-faction, one continuous business term on today's flying each, no mode for arrival to switch:

- **Shoal — sorting the dead:** stand behind the nearest unsorted wreck, pile-ward (soft-min over wrecks, crowd and ahead penalties, velocity paid only from behind). Weakest build: mean wreck-to-pile distance closed in 10 s across four seeds is only [0.62, 0.11, 2.56, 3.02] u; in a 20 s trace one wreck is still knocked away and escapes, another is never served. Ships visibly congregate at wrecks; the sorting itself is barely winning.
- **Bastion — laying the breakwater:** be on the line between two rocks, evenly spaced. Mean final distance to the line [0.35, 5.52, 3.04, 4.93] u.
- **Veil — the survey:** maximise the two-view angle on a fixed rock point. Final best pair cross [0.941, 0.999, 0.973, 0.969] of a 1.0 maximum.

Pre-notice test for the lead: `blind2/01.png`–`12.png` (200 px each) and `blind2_sheet.png` in file order, key in `blind2_key.json`. Method only: identical hulls and counts in every panel, hero 140 u away and never seen, each ship's perceived hero pinned to itself so the combat cost has nothing to orbit, 10 s of tracks, seeds 35601–35612, panels shuffled. Nothing about the mapping appears here or on the board.

**What is timid** (full version in `ordinary.md`): everything built so far still starts at the gun — prizes exist to be contested, chases to make running readable, losses to be avenged. Nobody has built a squad that would rather you left, a business the player can help with, or enemy life with no player in it. If a faction is only recognisable once it is fighting you, it is a costume with a hobby glued on. The sheet above is the test of that sentence.

## Files

- Losses: `brains/carryover.mjs`, `measure_carryover.mjs`, `carry_pod_{mid,taken}_{freeze,score}.json`, `carry_worn{,_none,_noshield}_*.json`, `trace_pod.mjs`.
- Ordinary: `ordinary.md`, `brains/ordinary.mjs`, `make_blind2.mjs`, `render_blind2.py`, `blind2_tracks.json`, `ordinary_metrics.json`, `trace_ordinary.mjs`; sheet/key as above.
