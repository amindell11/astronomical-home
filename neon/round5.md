# Neon, round 5: one want, a whole life (Shoal)

One continuous expected-hulls potential drives the entire Shoal faction (`neon/brains/shoal.mjs`, menu entry **`Shoal · Scavengers`**), from ten seconds before they see you to the last ship hauling its stack home. There are no roles, no phases, no state switches, and no tuned greed weight.

All results below were frozen on a dev block (`46001..46032`, never reused) and scored on separate held-out blocks inside Neon's reserved range `46001..49999` (density `0.35`, `aimLoose: 1.8`, `heals: true`, standard Shoal `1 rival + 3 minions`):
- **Block 1 (`47001..47024`, 24 fresh seeds, 90 s and 180 s)**: Endless reinforced fights via `petri/more.mjs` (`keep=2, gap=2, size=2, ring=55, rivalEach=3`), our main setting.
- **Block 2 (`48001..48032`, 32 fresh seeds, 35 s to 45 s)**: Non-wipe ways to win or leave, plus break tests, against Round 4 (`scrap_weld.mjs:weld`) and `today:shoal`.
- **Block 3 (`49001..49048`, 48 fresh seeds; 1v4 combat on `49001..49032`, 32 fresh seeds)**: Pre-notice 30 s sorting against Wonder's `ordinary.mjs:shoal-day`, 1v4 single-squad combat (90 s), and post-death 10 s / 15 s player-hull capture.
- **Bonus nose-readability check (`49501..49524`, 24 fresh seeds)**: Direct measurement of Shoal nose pointing error on slow approach just before first fire, answering the board's readability test.

---

## 1. Failures and limits first

[PENDING HELD-OUT NUMBERS — populate immediately after Blocks 1, 2, 3 and nose readability finish:]
1. **Throwing a wreck after you open fire does not save you.**
2. **Physical shoving with WASD (`shove_help`) takes more stray hits than towing (`trade_help`).**
3. **Human-paced play in endless zero-pause waves.**
4. **Post-death 10 s capture edge cases.**
5. **1v4 single-squad standoff remainder and trophy-start lethality on close brawlers.**
6. **Physics caveats carried forward from Round 4.** The contact-winch (`median snap 1.20 u`, Round 4 audit `neon/r4_winch_audit.json`) still uses Petri's host-center rotation pivot, projectile-only bolted shield geometry (host collision radius remains `1.0 / 1.2`), and a short-range `< 4.5 u` magnetic clamp right before contact.

---

## 2. One want: how a whole life falls out of expected hulls

Every Shoal ship runs the same dual-mode MPC planner (`planHero` vs `planFree`, 24 samples, 10 steps) over one continuous expected-hulls potential `H(q)`:

```
H(q) = eLoose(q) + eHero(q) + eSelf(q) + eBank(q) + eIdlePile(q)
```

One unified `hulls` list holds every salvageable body on the field: three derelict wrecks (`armed: false`, value `0.92`), every dead Shoal wingmate (`armed: true`, value `1.0`), and your dead ship if you die (`armed: true`, `isTrophy: true`, value `1 + max(0, (gun.range - 30) / 28) = 2.0` for `Lasers`).

- **Before you arrive (`eLoose`, derelicts).** With no threat (`host = 0`), `eHero` and `lambda` vanish. `planFree` beats `planHero` by thrust physics alone, so ships rope the three scattered derelicts and haul them into the amber salvage pile near a rock.
- **You arrive (`host`, continuous nose blend).** Continuous hull-risk `host = clamp(packHarm / 22 + theft + 0.95 * max(0, intrusion - 0.85 * effectiveHelp), 0, 1)` tracks only whether this stranger is costing the pack hulls right now. `packHarm` tracks player weapon damage (`w.hero.dealt` within `1.5 s` of fire, plus deliberate high-speed rams), ignoring asteroid and wingmate bumps. `helpGoodwill` rises when you tow or physically nose-shove a wreck toward the pile and peaks when your wreck lands inside the pile; firing on Shoal or dragging a wreck away zeros `helpGoodwill` instantly. Noses blend smoothly between salvage work and the stranger (`wAim = clamp(1.35 * host, 0, 1)^2`), and guns fire only when the nose arrives on target.
- **You kill one (`eLoose`, armed hulls).** A dead Shoal ship drops as a `1.0`-value armed hull. Survivors rope it, drag it clear, winch it into contact (`<= 1.25 u`), and bolt it onto prow and shoulder mounts using `attachPhysicalWeld` (real mass, parallel-axis inertia, projectile shield, original gun, zero stat bonuses).
- **They kill you (post-death 10 seconds).** The tick your ship dies, your cyan hull spawns with your weapon (`Lasers`, `value = 2.0`, double a mate). Because `eHero` drops to `0`, survivors drop cheaper work, swarm your cyan hull, bolt it onto a prow, and haul it into their pile.
- **Greed without a tuned weight (`eBank`).** Round 4's fixed `wHome` starved organic 3-hull bosses (`47%` down to `3%`) because 1- and 2-hull ships cashed out early. Here, banking uses the exact same hull unit (`HULL_VAL_SCALE = 3.8`) and compares banking your current stack now against staying for one more hull:

```
bankAdvantage = max(0, carriedVal - (slotsOpen ? (carriedVal + 1) * pMore : 0))
pMore         = clamp(hpFrac * max(bestLooseP, host * pKillHero * 1.45), 0, 1)
```

A healthy 1-hull or 2-hull ship with another loose hull or reachable fight has `(carriedVal + 1) * pMore >= carriedVal`, so `bankAdvantage = 0` and it stays greedy until it assembles a 3-hull boss. Once all three mounts are full (`slotsOpen = false`, `bankAdvantage = 3.0`), or the carrier is wounded (`hpFrac` low), or the player died (`pMore = 0`), or a kiter backs out of range with no corpses left, `bankAdvantage` turns positive and pulls the carrier into the pile. A carrier banks out and exits at the pile only when it is not towing and its own planned trajectory endpoint stays inside the pile ring, removing every `nw`, `hp`, and distance threshold.

---

## 3. Endless fights: the main setting (Block 1: `47001..47024`, 24 fresh seeds)

[PENDING TABLE]

---

## 4. Non-wipe ways to win or leave, and breaking each one (Block 2: `48001..48032`, 32 fresh seeds)

[PENDING TABLE & ANALYSIS]

---

## 5. Whole-life check: pre-notice sorting, 1v4 combat, post-death 10 s, and nose readability (Block 3: `49001..49048` & `49501..49524`)

[PENDING TABLES]

---

## 6. How to fly it

Open Petri (`node petri/serve.mjs --open`) and pick **`Shoal · Scavengers`** (`neon/brains/shoal.mjs:shoal`). Two things you can try on your first flight without firing a shot:
1. Fly slowly toward the amber salvage pile (`SHOAL PILE`) and watch their noses swing round before they open fire; back off and they return to sorting wrecks.
2. Nose-shove or dash-punt one of the outer grey wrecks into the amber pile using WASD and Space; they hold fire while you help. Punt one away from the pile instead and they swarm after you; stop moving it away and they turn back to collect the wreck.

Then try **`Shoal · Scavengers (Your Last Wreck)`** (`neon/brains/shoal.mjs:shoal_trophy`) with your cyan Vanguard drifting nearby, and see what happens if you back off instead of contesting the tow.

## 7. Files

- Flyable faction build: `neon/brains/shoal.mjs` (`Shoal · Scavengers` and `Shoal · Scavengers (Your Last Wreck)`; internal control `shoal_nodock`).
- Shared policies and tests: `neon/r5_harness.mjs`, `neon/r5_block1_endless.mjs`, `neon/r5_block2_nonwipe.mjs`, `neon/r5_block3_wholelife.mjs`, `neon/r5_nose_readability.mjs`, `neon/r5_ci.mjs`.
- Data and visuals: `neon/r5_block1_endless.json`, `neon/r5_block2_nonwipe.json`, `neon/r5_block3_wholelife.json`, `neon/r5_nose_readability.json`, `neon/thumbnail_r5_wholelife.png`, `neon/thumbnail_r5_feed_and_run.png`, `neon/thumbnail_r5_trade_vs_steal.png`, `neon/fig7_r5_summary.png`.
