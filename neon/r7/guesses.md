# Round 7 Pre-Registered Guesses, Seed Plan, and Sheet Rule

Written BEFORE running any held-out block (`>= 631001`). Every run uses `friends: 'game', bump: 'game', heals: 'all', wrecks: 'soft'`.

## Disjoint Seed Map (`630001..634999`)
- `630001..630099`: dev / practice probes only (never scored).
- `631001..631048` (n=48): **Block R7-A** (Question 1: ordinary squad, 1-hull emergence and ripping vs ignoring/spinning, current unmodified `shoal.mjs`, `petri/more.mjs` reinforcements).
- `632001..632048` (n=48): **Block R7-B** (Question 2: frozen want candidate(s) for "keep wearing instead of leaving" vs 1v4 `kite49` stalemate trade-off).
- `633001..633006` (n=6): **Block R7-C** (Question 3: blind 6-row x 10-frame fresh-reader sheet `neon/r7_boss_sheet.png`, key in `neon/r7/boss_sheet_key.json`).
- `634001..634048` (n=48): **Block R7-D** (Bonus probe: player hanging a hooked dead hull between itself and Shoal Rippers, zero brain edits).

---

## Block R7-A Guesses (Question 1: Does ripping work at one hull?)
- **Emergence in ordinary endless squads (`petri/more.mjs`, current `shoal.mjs`):**
  - Against `best10` (high kill rate, faster corpse supply): any ship wears `>=1` hull in ~35% of fights by 30 s, ~65% by 60 s, ~80% by 90 s; `>=2` hulls in ~15% by 90 s; `>=3` hulls in <= 5% by 90 s (because 1-hull carriers bank quickly).
  - Against `typical` (slower kill rate, ~1-2 kills/min): `>=1` hull in ~15% by 30 s, ~40% by 60 s, ~55% by 90 s; `>=2` hulls in <= 10%; `>=3` hulls in <= 3%.
- **Does ripping a 1-hull carrier beat ignoring it (`guns`) or spinning it (`spin`)?**
  - **Honest guess: SMALL or NO on overall 90 s survival against `best10` and `typical`**, because (a) a single bolted prow plate is much less lethal than three plates (and only blocks a fraction of shots while adding mass), (b) most Shoal ships are bare (`0` welds), and (c) against `typical`, spending 6.5 s / 37% misses hooking one minion while 2-3 bare mates shoot you may cost as much as it saves.
  - **Pass bar for calling ripping an "everyday move" at 1 hull:** on 48 paired maps, `rip` beats BOTH `guns` and `spin` on 90 s survival by >= +12 points (95% CI clear of 0) OR reduces damage taken / raises kills on welded-encounter maps by >= 15% with 95% CI clear of 0, for at least one of `best10` or `typical`. Otherwise say plainly: ripping is a multi-hull / boss move, not an everyday 1-hull move.
- **Addendum Block R7-A2 (`631501..631548`, n=48, written BEFORE running `631501..631548`):** Code audit of `opus/r4/hands.mjs` revealed that `ring26(w, { hands })` with `side: null` switches from `26 u` pack-clearing (`clear = 20`) to a `13.5 u` close orbit (skipping pack-clearing) whenever `T.welds.length > 0`, which confounds `guns`/`spin` vs `rip`. Block R7-A2 runs the exact same test with `ring26(w, { hands, side: 'plain', pull: 0 })` (identical 26 u steering regardless of welds) and identical `pickTrawlTarget` hook/miss matching on `spin` vs `rip` (single `applyTrawlDrag`). **Pre-registered guess for R7-A2:** once the `13.5 u` suicide-dive confound is removed, `guns` survival will rise sharply (from ~38% to ~65-80% on `best10`), and the `rip` vs `guns` / `spin` survival gap will shrink to small or null (< +12 pts, CI likely crossing 0), unless removing the 2nd Ripper + distracting mates with the thrown plate still buys a genuine edge. Pass bar unchanged (>= +12 pts over BOTH `guns` and `spin`, CI clear of 0).

## Block R7-B Guesses (Question 2: Keep wearing instead of leaving vs 49 u stalemate)
- **Hypothesis:** Making home unsafe while an armed attacker is within gun range of the pile (`pHomeSafe` in `eBank` + pile exit check) plus counting bolted armor durability in `pMore` should raise 90 s / 180 s multi-hull (`>=2` and `>=3`) emergence sharply against `best10`, `typical`, and `orbit14lag` while keeping 1v4 `kite49` unfinished fights <= 10% (because at 49 u backing off, `dHeroPile` clears the pile).
- **Hard constraint:** 1v4 `kite49` unfinished fights must stay <= 10% and `>60 u` time <= 10%. If endless `kite49` 3-hull bosses and 1v4 `kite49` non-stalemate genuinely pull against each other, report the exact trade-off table across candidates honestly.
- **Frozen Block R7-B frontier (`632001..632048`, n=48, frozen from dev `630001..630016` BEFORE running `632001..632048`):**
  - Four arms along one pure-want axis (`friends: 'game', bump: 'game', heals: 'all', wrecks: 'soft'`):
    1. `baseline`: current unmodified `shoal.mjs` (control).
    2. `home_and_greed`: Lead's "home isn't safe while you're there" (`pHomeSafe` at `rHome = 48` inside `eBank` + `carriedVal * (1 - pHomeSafe)` inside `eHero` + pile exit blocked while hostile hero within `48 u` of pile) + armor durability (`effHp = hpFrac / (1 - 0.65 * frontShieldCover)`) & pack fire in `pMore`.
    3. `hag_58`: same pure-want formula with `rHome = 58` (wider home-safety radius).
    4. `no_bank`: `allowBank: false` (upper bound showing the full cost of turning haul-out off).
  - **Pre-registered numeric guesses for `632001..632048` (n=48):**
    - `1v4 kite49 unf`: `baseline <= 4%`, `home_and_greed <= 6%`, `hag_58 <= 10%`, `no_bank >= 50%` (stalemate returns strongly when banking is off!).
    - `end_plain26_best10` (gun-only): `home_and_greed` will cut banked hulls sharply (~`5 -> 2`) and cut gun-only 90 s survival sharply (`baseline ~55%` -> `home_and_greed ~20-35%`), while raising 3-hull boss emergence moderately (`baseline ~6-10%` -> `home_and_greed ~15-25%`, higher when the player stays alive via ripping!).
    - `end_kite49`: honest guess is that **1v4 `kite49` non-stalemate and endless `kite49` 3-hull bosses genuinely pull against each other**: `home_and_greed` and `hag_58` will stay around `8-18%` 3-hull bosses by 180 s (near `baseline`'s `8-12%`), while `no_bank` will rise to `25-40%` 3-hull (`75-95%` 2-hull) at the cost of `50-70%` 1v4 stalemate.
    - **Regression guards:** `home_and_greed` keeps `clock5s <= 5/48` (`0` gun hits) and `quiet_pass = 0/48` hit.
    - **Pass bar for porting `home_and_greed` into `neon/brains/shoal.mjs`:** `1v4 kite49 unf <= 10%` (`>60 u <= 10%`), `clock5s <= 5/48`, `quiet_pass = 0/48`, AND clear held-out improvement over `baseline` (either >= +15 pts in 3-hull boss emergence OR >= 20 pts drop in mid-range gun-only survival while `rip` still beats `guns` by >= +20 pts, 95% CI clear of 0). Otherwise leave `shoal.mjs` unchanged and present the full trade-off frontier to Lead.
    - **Pre-registered guess for `exp_r7B_ripcheck.mjs` (`632001..632048`, n=48, `plain26_best10` with ripping on `baseline` vs `home_and_greed`):** on `home_and_greed`, ripping will rescue `plain26_best10` 90 s survival by >= +25 pts over gun-only (from ~20-35% back up to ~60-75%), AND keeping the player alive through 180 s will let `>=3`-hull bosses appear in ~20-35% of `home_and_greed` fights (vs ~10% on `baseline`).

## Block R7-C Rule (Question 3: Blind 6-row x 10-frame fresh-reader sheet)
- **Deterministic row selection rule (no cherry-picking):** Use the first 6 untouched maps `633001..633006`. Odd seeds (`633001, 633003, 633005`) fly **Boss A (wants hulls: current `scrapWeld('boss')`, solo 3-hull boss)**. Even seeds (`633002, 633004, 633006`) fly **Boss B (indifferent control: identical starting 3-hull boss, shields, guns, mass, inertia, and rip physics, except loose/ripped hulls are excluded from its want and tow logic)**. Same `typical` human-miss harpoon-ripping pilot on all 6 maps (`friends: 'game', bump: 'game', heals: 'all', wrecks: 'soft'`).
- **Frame timestamps (frozen from dev `630001..630006` before touching `633001..633006`):** 10 fixed timestamps `T = [2, 5, 8, 12, 16, 20, 25, 30, 36, 44]` s, camera centered on the player at `+-45 u` (later re-rendered from the exact same untouched `633001..633006` frames at `+-38 u` with 2.6 s trails and ropes drawn on top so ropes and bolted plates read cleanly at 200 px), shots colored by shooter (cyan = player, orange = boss), red ring when player hit in last 0.8 s, white plate flash when a bolted plate blocks a shot in last 0.6 s, cyan line = player harpoon, gold line = enemy tow rope, all loose dead hulls identical neutral silver-grey.
- **Row order:** Shuffled deterministically with seed `707`; key saved to `neon/r7/boss_sheet_key.json` (never printed in reports or chat). Zero text labels on the sheet except row letters A-F and column timestamps.

## Block R7-D Guesses (Bonus: Player Meat-Shield with zero brain changes)
- **Guess:** In current `shoal.mjs`, hanging a hooked dead hull between yourself and an angry Shoal pack will cut incoming gun damage by >= 25% over 20 s compared to the exact same flight path with no hooked hull AND compared to dragging a hooked hull behind you, because `shoal.mjs` both physically blocks shots on loose hulls and holds enemy fire when a wanted hull sits on their line of sight.
