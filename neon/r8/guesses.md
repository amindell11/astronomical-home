# Round 8 Pre-Registered Guesses, Seed Plan, and Blind-Sheet Rule

Written BEFORE running any held-out block (`>= 641001`). Every run uses `friends: 'game', bump: 'game', heals: 'all', wrecks: 'soft'`. Ordinary squads use the restored Round 6 default (`homeSafe: false`), while `homeSafe: true` (`rHome: 48`, Round 7 `home_and_greed`) is kept as an explicit boss-encounter option.

## Disjoint Seed Map (`640001..649999`)
- `640001..640099`: dev / practice probes only (never scored).
- `641001..641006` (n=6): **Block R8-A1 (failed first try, reported honestly)**: 9.5 u latch only caught `1/3` `wants_hulls` boss ropes (`[0, 1, 0]`) before heavy 645 t boss died chasing 28 u/s flung hulls. Retired, never reused.
- `641051..641056` (n=6): **Block R8-A (final blind sheet)**: upgraded `fetchFix` on dev `640001..640006` to an `18 u` reel-in tow harpoon (`reel: 4.5 u/s`, `min: 6.0`, `stiffness: 6500`, `snap: 18 u`, clear sightline required, applied to all Shoal armed-hull fetches) so the boss visibly reels torn dead Valis hulls straight toward itself across the real game camera (`T = [0.6, 1.8, 3.0, 4.4, 5.8, 7.4, 9.2, 11.2, 13.5, 16.0]` s, shuffle seed `808`, `neon/r8_boss_sheet.png`, key `neon/r8/boss_sheet_key.json`).
- `641101..641148` (n=48): **Block R8-A2** (Question 1 combat cost of `fetchFix`: solo 3-hull boss `best10` + `typical`, `guns` vs `rip`, plus 1v4 `kite49` stalemate guard).
- `642001..642048` (n=48): **Block R8-B** (Question 2: helping `typical` middling hands join in at one hull on restored R6 default vs `easy_everywhere` controls, plus direct R6 vs R7 middling-hands verification).
- `643001..643048`: aborted on arm 1 after code audit caught a duplicate `tickBoltedGun` / `ripCharge` block in `shoal_r8_dev.mjs`. Retired, never reused.
- `643101..643148`: aborted mid-run after code audit caught that `ripBossPlate` in `neon/r6/weld_phys.mjs` did not recompute `comLx`/`comLy`, causing `I` to drift downward on repeated wear/rip cycles (`762.57 -> 423.74 -> 258.24` worn, `210.80 -> 130.00` bare). Fixed `ripBossPlate` with exact closed-form parallel-axis COM & inertia recomputation. Retired, never reused.
- `643201..643248` (n=48): **Block R8-C (final exact-inertia Q3 run)**: player nose-clamp `wear` second harpoon mode with exact `430 t` / `I = 762.569` on every wear and exact `215 t` / `I = 210.800` on every rip, across `best10` + `typical` endless and `best10` 1v4.

---

## Block R8-A & R8-A2 Rule and Guesses (Question 1: Readable Real-Camera Sheet + `fetchFix` Cost)
- **Root-cause behavior fix (`fetchFix`):** Dev probe `640001..640006` revealed two behavioral defects explaining why Round 7's fresh reader never saw the boss pulling a hull back:
  1. `ripBossPlate` spawned the ripped plate at `2.05 u < 9.5 u` while the boss's `hCd` was `0`, so the boss instantaneously re-hooked its own plate on tick 0 before it could fly away (`firstRipT == firstBossRopeT`). Fix: set `m.hCd = 1.4` on the carrier when a plate is ripped off so the torn hull visibly flies 18 to 24 u across space.
  2. Once the torn hull flew 20 u away, `beta = 3.2 / (1 + cSp / 6)` and `tauFree = 16` dropped `eLoose` below `eHero`, so on 2 of 3 dev seeds the boss ignored its lost hull and killed the player instead of fetching it. Fix inside `H(q)`: drag-predicted intercept (`tx = cx + c.vx * 0.9`, `tauFree = 28`, `beta = 3.4`, `dHaul / 26`) for armed loose hulls when `slotsOpen`, `freeStare = 0` while chasing an armed loose hull (nose turns cleanly toward the hull), and full-length initial tow cable (`len = max(7.5, d)`, `reel = 0.9`, `min = 6.5`).
- **Deterministic blind-sheet rule (`641001..641006`, zero cherry-picking):**
  - Odd seeds (`641001, 641003, 641005`): `wants_hulls` (`fetchFix: true`, `derelicts: 0`).
  - Even seeds (`641002, 641004, 641006`): `indifferent` (`wantHulls: false`, identical 3-hull boss, shields, guns, mass, inertia, and rip physics).
  - Camera: real game flight camera (`opus/r4/screen.mjs`, 16:9 aspect) so ships are at true player-seen scale.
  - Dead hulls (both bolted and loose): exact `Valis` ship silhouette in muted lavender-slate with a dark crack seam and zero flame/bar, plus 1.8 s dotted motion trails on loose hulls.
  - Ropes: ONE identical neutral silver-white cable style for BOTH player harpoon and boss tow ropes; player starts at `range: 28` and holds harpoon `0.85 s` before ripping so ALL 6 rows show the identical white cable on Frame 1 (`0.6 s`), making color-sorting impossible.
  - Fixed timestamps frozen from dev: `T = [0.6, 1.8, 3.2, 4.8, 6.6, 8.6, 10.8, 13.0, 15.4, 18.0]` s. Row order shuffled deterministically with seed `808`; key saved only to `neon/r8/boss_sheet_key.json`.
- **Pre-registered guesses for Block R8-A2 (`641101..641148`, n=48, combat cost of `fetchFix`):**
  - Because `fetchFix` makes the boss genuinely break off from the player to chase and haul back a flung plate (stopping fire while towing), `fetchFix` will **cost the boss some lethality against a ripping pilot** (making `rip` even stronger: `best10 rip` rising ~`+5` to `+15` pts, `typical rip` rising ~`+10` to `+20` pts vs `base`), while leaving `guns`-only nearly unchanged (`<= 5` pts difference, since no plate gets ripped!) and keeping `1v4 kite49` stalemates `<= 6%` (`>60 u <= 8%`).
  - Pass bar for keeping `fetchFix` on `boss` / `shoal.mjs`: `1v4 kite49 unf <= 10%`, `>60 u <= 10%`, `boss guns` drop `<= 8` pts vs `base`, and all 3 `wants_hulls` rows on `641001..641006` visibly turn away and haul a ripped dead Valis ship on a cable while `0/3` `indifferent` rows do.

---

## Block R8-B Guesses (Question 2: Letting `typical` Middling Hands Join In at One Hull, `642001..642048`, n=48)
- **Frozen fiction mechanic (`scrap_snag`, selected on dev `640001..640016`):** A bare Valis fighter stays narrow and hard to hook (`pad = 1.6 u`). A Shoal carrier wearing `>=1` bolted dead hull is bulky, slow-turning, and bristles with protruding dead plates (`weldWorldPos`), so the Trawl grapple snags welded carriers and their bolted plates within `widePad = 5.5 u`. (Pure `rope_snag` was killed in dev `640001..640016`: `18.8%` vs `43.8%` for `scrap_snag`, because hooking non-welded haulers wasted harpoon charges instead of stripping armed carriers.)
- **Matched "aiming got easier everywhere" controls (exact same 48 paired seeds):**
  1. `easy_spin`: exact same welded-carrier targets and exact same wide `pad = 5.5 u` hook envelope, spinning without ripping.
  2. `easy_rip`: wide `pad = 5.5 u` harpoon catch on ALL ships (bare + welded) with ripping.
  3. `easy_guns`: gun aim wander tightened everywhere (`18 -> 12 deg`, `start 36 -> 24 deg`), no harpoon.
- **Pre-registered numeric guesses (`642001..642048`, n=48, `typical` hands):**
  - On **restored R6 default (`homeSafe: false`)**: `R6_guns` ~`38-44%`, `R6_rip_base` ~`38-44%` (`~60%` miss), `R6_scrap_snag` cuts misses to `~22-28%`, doubles rips (`~1.0 -> ~2.0`), and lifts survival modestly to `~48-58%` (`+8` to `+16` pts over `guns` and `easy_spin`), matching `easy_rip`. Honest chance this crosses zero on R6 default because R6 carriers bank quickly.
  - On **R7 boss option (`homeSafe: true, rHome = 48`)**: `R7_guns` drops to `~12-20%` (`medT ~45-55 s`, confirming Lead's middling watch-out), `R7_rip_base` ~`20-28%`, `R7_easy_spin` stays flat near `~14-22%`, while **`R7_scrap_snag` rescues `typical` to `~38-48%` (`+20` to `+35` pts over `guns` and `easy_spin`, 95% CI clear of 0)** and matches/beats `R7_easy_rip` (`~36-44%`) and `R7_easy_guns` (`~22-32%`).
- **Pass bar:** `scrap_snag` cuts hook misses by `>= 25` pts AND beats both `guns` and `easy_spin` by `>= +15` pts (95% CI clear of 0) on at least one of R6 default or R7 boss mode, without lagging `easy_rip` by more than 6 pts.

---

## Block R8-C Guesses (Question 3: Player Nose-Clamp `wear` + Shoal Wanting Their Dead Back, `643201..643248`, n=48, exact compound COM & inertia fixed)
- **Two physics bugs caught by self-audit before scoring (`643001..643048` and `643101..643148` retired honestly):**
  1. `shoal_r8_dev.mjs` had a duplicate `tickBoltedGun` / `ripCharge` block (2x gun rate, 0.425 s rip); fixed to run once per tick.
  2. `ripBossPlate` in `neon/r6/weld_phys.mjs` subtracted inertia without recomputing `comLx`/`comLy`, so across repeated player wear/rip cycles `comLy` drifted `0 -> 1.025 -> 1.537 -> 1.794` and inertia fell `762.57 -> 423.74 -> 258.24` worn (`210.80 -> 130.00` bare). Fixed `ripBossPlate` to recompute exact closed-form COM and parallel-axis inertia from base ship + remaining welds (`I = 762.569` on every wear, `210.800` on every bare restoration, verified to `0.000` error across 3 cycles).
- **Pre-registered numeric guesses (`643201..643248`, n=48, exact constant `I = 762.569` on every wear):**
  - Because repeated wears now pay the FULL `3.62x` rotational inertia tax (`762.569`) every single time instead of drifting down, `wear_shield` (`~15-32%` `best10`, `~15-30%` `typical`) and `wear_full` (`~30-52%` `best10`, `~20-36%` `typical`) will pay a stiffer turning penalty than before, while **`bare_rip`** (`~72-86%` `best10`, `~30-45%` `typical`) remains clearly the best survival answer (proving nose-wear does NOT become the only answer).
  - **`wear_full`** still boosts kills well above `bare_guns` (`+1.0` to `+2.5` kills) and blocks `~40-65` shots while Shoal dive in and counter-rip their mate back off (`~3-6` rips/fight), beating `wear_full_blind` (permanently stuck at `430 t / 762.57` with zero Shoal counter-rips: `~10-25%` `best10`, `~8-20%` `typical`) by `+15` to `+35` pts (`best10`, 95% CI clear of 0) and `+8` to `+20` pts (`typical`).
- **Pass bar for Q3:** Cleanly answer all three sub-questions on `643201..643248`: (1) does wearing change the best answer? (2) does it become the only answer? (3) do Shoal observably want it back (`sRips >= 2.0` on `best10` and `wear_full` vs `wear_full_blind` CI clear of 0)?
