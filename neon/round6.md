# Neon, round 6: lean Shoal, readable noses, real harpoon, and game-bump audit

We deleted `helpGoodwill` permanently from `neon/brains/shoal.mjs`, shrank the file from 976 to 705 lines (-271 lines, including E-key Trawl controls, wreck avoidance, and real-game bump support), paired Shoal's actual-hull trigger with a Wonder-style stare nose, closed the 1v4 `kite49` stalemate with zero-timer haul-outs, added nearby wrecks into the same `safety(...)` obstacle term as rocks in both `shoal.mjs` and `shoal_shared.mjs`, and re-verified our headline rows under `bump: 'game', heals: 'all'` with both `wrecks: 'soft'` and `wrecks: 'rock'`.

Dev tuning stayed inside `620001..620199` (never scored). Held-out scoring used disjoint fresh blocks inside `621001..628032`:
- **Block A (`621001..621032`, n=32)**: Line-by-line deletion table on `shoal.mjs`.
- **Block B (`622001..622048`, n=48 + 24 blind panels `622501..622524`)**: 5 s turnback pass mark and nose stare (`neon/r6_point_sheet.png`).
- **Block C (`623001..623048`, n=48; endless 180 s `623501..623524`, n=24; strip `623902`)**: 1v4 stalemate, no-harpoon play, Opus `best10` human hands, and endless 3-hull boss preservation (`neon/r6_leave_strip.png`).
- **Block D (`624001..624032`, n=32 Q1; `624501..624532`, n=32 Q3)**: Real `Harpoons.cs` Trawl throws and 3-hull boss rip vs guns (`best10`).
- **Block E (`625001..625048`, n=48; `625101..625132`, n=32; `625201..625212`, n=12)**: One-hull two-crew trials on `astra/r5/sector.mjs` (`neon/r6_twocrew_tracks.png`).
- **Block F (`626001..626048`, n=48)**: Lead's 3-stop and Sit jobs plus identical-mass rock control under legacy bump rules.
- **Block G (`627001..627048`, n=48 jobs; `627501..627548`, n=48 1v4/clock; `628001..628032`, n=32 Q1)**: Post-avoidance headlines under `bump: 'game', heals: 'all'` for both `wrecks: 'soft'` and `wrecks: 'rock'`, plus `node lead/wreck_deaths.mjs 12 28401` before and after.

---

## 1. Failures, costs, and limits first

1. **On the 3-stop job, `throw` over `burn` still crosses zero in completion rate under game bumps, and turning off bogus ship-on-ship bump damage lifted `burn` by +25 points.** Under `bump: 'game', heals: 'all'` (`627001..627048`, n=48), `3stop throw` vs `burn` is `66.7%` vs `60.4%` (`+6.3 [-12.7, +24.5]`) on `soft` wrecks and `64.6%` vs `47.9%` (`+16.7 [-3.1, +34.7]`) on `rock` wrecks (`45.8%` vs `35.4%`, `+10.4 [-9.0, +28.8]` under legacy bumps on `626001..626048`). Why it does not separate further despite slashing Shoal gun damage by `27.3` to `33.0` points (`112.7 -> 84.7` soft, `109.0 -> 81.7` rock) and saving `+17.9` to `+19.9` hull: removing fake ship-ramming damage let `burn` surge from `35.4%` to `60.4%` (soft), while the tethered harpoon pilot takes nearly double the 3x game rock damage (`25.5` vs `13.4` on `burn`). Where `throw` clearly separates on completion rate with CIs clear of zero is **Sit (8 s at 6 u)** in both `soft` (`37.5%` vs `12.5%` burn, `+25.0 [+7.7, +40.6]`; vs `10.4%` `throw_rock`, `+27.1 [+10.1, +42.4]`) and `rock` (`31.3%` vs `8.3%` burn, `+22.9 [+7.0, +37.9]`; vs `6.3%` `throw_rock`, `+25.0 [+9.5, +39.7]`).
2. **Closing the 1v4 `kite49` stalemate starved endless `kite49` bosses and cut mid-range human-hands clears.** Letting empty survivors leave from a finished pile dropped 1v4 `kite49` unfinished fights from `39.6%` to `4.2%` (`2.1%` under game bumps), but in 180 s endless fights (`623501..623524`, n=24) `kite49` 3-hull bosses fell from `37.5%` (R5) to `4.2%` (`-33.3 [-53.4, -10.4]`; `kite38` `54.2% -> 25.0%`; `orbit14lag` rose `20.8% -> 33.3%`) because out-of-range haulers bank faster (`2.90` vs `1.96` hulls/min). In 1v4 with Opus `best10` human hands (`mid range, nearest first`, full gun damage), slower human output (`12.9` to `15.5` hits/min, `3.75` to `4.06` kills/min vs bot `41.3` h/m, `13.63` k/m) lets Shoal haul out in `83.3%` to `97.9%` of fights, dropping clears from `39.6%` (bot) to `0.0%` legacy / `6.3%` soft game bumps.
3. **Deleting `helpGoodwill` lowered `shove_help` survival, and `punt_leave` still fails without a harpoon.** Without goodwill, nose-shoving an outer wreck into the pile drops from `93.8%` to `75.0%` on Block A (`68.8%` on Block C, `66.7%` soft game bumps, still `+66.7 [+50.1, +78.1]` over `quiet_intrude`'s `2.1%`). Without a harpoon, `punt_leave` still dies `79.2%` of the time (`20.8%` alive, `129.1` dmg); drop-and-run still needs the harpoon.
4. **Wreck avoidance cut pile suicides by 93%, leaving 1 to 3 fast mate-tow deaths and a real rock-collision tax under game bumps.** Adding wrecks into `safety(...)` cut `lead/wreck_deaths.mjs 12 28401` deaths from `15/48` to `1/48` legacy (`-29.2 [-43.4, -14.8]`, `0` loose, `0` self-tow, `1` mate-tow at `33 u/s`) and `3/48` under `PETRI_BUMP=game PETRI_WRECKS=rock`. Under 3x game rock bumps, Shoal still lose `10/192` ships (`5.2%`) to rocks over 40 s in `clock5s`, and the non-rock-avoiding `ring26` human-hands fighter (`behind_best10`) drops from `50.0%` (legacy) to `35.4%` soft / `27.1%` rock because `15` to `21` of its deaths are rock crashes (`121.6` to `167.5` rock dmg).
5. **One-hull two-crew (`astra/r5/sector.mjs`) burns the prize in the sun most of the time.** With nobody there (`625001..625048`, n=48), Shoal win first possession `48/48` (fixed cable), hold the prize alive in their pile `35.4%` quiet (`0%` live), and `58.3%` quiet / `100%` live burn in sunlight before 90 s (`0%` saved in shade unless Shoal's want is off: `91.7%` shade).
6. **Remaining small pieces.** Deleting `screen/escort` (6 lines) broke nothing on Block A and is the next clean cut. Mechanical guards (`hCd = 2.0 s`, `dropTimer = 0.36 s`), contact-winch (`<= 1.25 u`), host-center rotation pivot, and projectile-only bolted shield geometry remain documented unchanged from Round 5.

---

## 2. Held-out results (one consolidated table + deletion table)

### Master held-out scoreboard (`622001..628032`, plus `lead/wreck_deaths.mjs 12 28401`)

| Question & seed block | Arm / condition | Headline outcome (95% CI vs control) | Secondary / cause breakdown (`gun / rock / wreck / hull`) |
|---|---|---|---|
| **Wreck avoidance** (`28401..28412`, 12 maps, 48 Shoal) | Before (`shoal_shared`) | **15/48** wreck kills, 244 knocks, 1238 dmg | loose 9 (182 kn), self-tow 4 (35 kn), mate-tow 2 (27 kn) |
| | After (legacy) | **1/48** wreck kills (`-29.2 [-43.4, -14.8]`), 25 knocks | loose 0 (10 kn), self-tow 0 (1 kn), mate-tow 1 (14 kn) |
| | After (`game+rock`) | **3/48** wreck kills, 19 knocks, 280 dmg | loose 1 (6 kn), self-tow 0 (2 kn), mate-tow 2 (11 kn) |
| **Noses & 5 s turnback** (`622001..622048`, n=48; game `627501..627548`) | `shoal_r6` (legacy) | `clock` **2/48 (4.2%, 0 shots)**; `nose30` **8.15 deg** | vs `today` 36/48 (`-70.8 [-81.4, -53.9]`); decoy 109.9 deg; blind sheet 11.35 deg |
| | `shoal_r6` (`game+soft`) | `clock` **0/48 (0.0%, 0 shots)**; `nose30` **9.54 deg** | foe deaths: `0/10/0/0` (zero wreck/hull deaths) |
| | `shoal_r6` (`game+rock`) | `clock` **0/48 (0.0%, 0 shots)**; `nose30` **9.54 deg** | foe deaths: `0/10/3/0` (3 wreck deaths over 40 s across 192 ships) |
| | `shoal_r5` / `wonder_r14` / `today` | `clock` 2/48 (4 shots) / 4/48 (1 shot) / 36/48 (36 shots) | `nose30`: 102.0 / 9.3 / 75.9 deg |
| **1v4 stalemate & human hands** (`623001..623048` legacy; `627501..627548` game, n=48) | `kite49` (`r6` vs `r5` vs `today`) | `unf` **4.2%** vs 39.6% (`-35.4 [-49.8, -19.5]`) vs 0% | `r6` clr 0%, bank **95.8%**, >60 u 2.3% (10.7 h/m, 2.74 k/m); `today` clr 100% |
| | `kite49` (`game+soft` / `rock`) | `unf` **2.1%** / **2.1%**; `bank` **97.9%** / **97.9%** | `soft` >60 u 3.6%, 17.1 h/m, 5.13 k/m, foeDead `63/0/0/0`; `rock` `64/0/0/0` |
| | `kite49_best10` (`game+soft` / `rock`) | `unf` **2.1%** / **0%**, `bank` **97.9%** / **100%**, >60 u 4.1% | `soft` 6.3 h/m, 1.00 k/m, dmg `4.2/20.9/0/0`; `rock` 6.2 h/m, 1.24 k/m |
| | `flank_best10` (mid-range, nearest first; `soft` / `rock`) | clr **6.3%** / **6.3%**, bank 83.3% / 79.2%, alive 93.8% / 87.5% | `soft` 15.5 h/m, 4.06 k/m, dmg `48.5/35.5/0/0`; `rock` dmg `46.4/40.7/13.2/0` |
| | `quiet_pass` / `shove_help` (`game+soft` / `rock`) | alive **100%** (0.0 dmg) / **66.7%** (73.4 / 77.8 dmg) | `shove_help` `soft` `69.9/3.6/0/0`, `rock` `68.1/3.6/6.1/0`; foeDead `0/0/0/0` |
| **3-stop job under game bumps** (`627001..627048`, n=48, `bump=game, heals=all`) | `soft`: `throw` vs `burn` / `throw_rock` / `noseaway` | **66.7%** (45.6 hp) vs 60.4% (27.7) / 54.2% (20.4) / 14.6% (5.2) | gun dmg: **84.7** vs 112.7 / 117.7 / 143.8; heroDead `throw`: `14/2/0/0`; foeDead `0/7/0/0` |
| | `rock`: `throw` vs `burn` / `throw_rock` / `noseaway` | **64.6%** (39.4 hp) vs 47.9% (19.5) / 45.8% (17.4) / 14.6% (4.9) | gun dmg: **81.7** vs 109.0 / 110.9 / 137.9; heroDead `throw`: `12/2/3/0`; foeDead `0/5/2/0` |
| | `soft` / `rock`: `behind_best10` (mid-range, nearest first; full gun) | **35.4%** (46.1 hp) / **27.1%** (22.0 hp) | `soft` 11.8 h/m, 3.68 k/m, hDead `4/15/0/0`; `rock` 12.2 h/m, 3.98 k/m, hDead `6/21/7/0` |
| | `soft` control: `shoal_r5_nohelp` | `3stop` burn 77.1% (41.8) vs throw 79.2% (47.3); `sit` 12.5% vs 8.3% | R6 lowers `3stop burn` -16.7 [-33.7, +1.9] and lifts `sit throw` **+29.2 [+12.5, +44.2]** |
| **Sit 8 s at 6 u under game bumps** (`627001..627048`, n=48) | `soft`: `throw` vs `burn` / `throw_rock` | **37.5%** vs 12.5% (`+25.0 [+7.7, +40.6]`) / 10.4% (`+27.1 [+10.1, +42.4]`) | gun dmg: **123.8** vs 140.0 / 136.4; heroDead `throw`: `27/3/0/0`; foeDead `0/5/0/0` |
| | `rock`: `throw` vs `burn` / `throw_rock` | **31.3%** vs 8.3% (`+22.9 [+7.0, +37.9]`) / 6.3% (`+25.0 [+9.5, +39.7]`) | gun dmg: **118.3** vs 136.1 / 131.7; heroDead `throw`: `27/4/2/0`; foeDead `0/5/3/0` |
| **Real `Harpoons.cs` Trawl Q1 & Q3** (`624001..624032`, `624501..624532`, `628001..628032`, n=32) | Q1 legacy: `throw_past` / `back` vs `timeout` / `hold` | esc **84.4%** / 78.1% vs 37.5% (`+46.9 [+23.3, +63.9]`) / 0% | mean turned: **2.41** / 2.59 vs 1.66 / 0.00; half-shooter ctrl 68.8% |
| | Q1 `game+soft` / `rock`: `throw_past` / `back` vs `timeout` | `soft`: **93.8%** / **90.6%** vs 59.4% (`+34.4 [+13.8, +52.1]`); `rock`: **100%** / **87.5%** vs 56.3% (`+43.8 [+24.8, +60.7]`) | `soft` `past` 41.8 dmg, hDead `0/1/0/0`; `rock` `past` 41.1 dmg, hDead `0/0/0/0`, foeDead `0/3/5/0` |
| | Q3 3-hull boss (`allowBank:false`, legacy): `best10_rip` vs `best10_guns` | won **93.8%** (12.6 h/m, 1.97 k/m, 33.3 dmg) vs 28.1% (`+65.6 [+43.5, +79.0]`) | bot `orbit_wreck` (throw loose hull in front) 50.0% vs `orbit_guns` 15.6% (`+34.4 [+11.4, +52.9]`) |
| **One-hull two-crew** (`625001..625048`, n=48; `625101..625132`, n=32) | Empty (`both_quiet` / `both_live`) | first pile **48/48** / 44/48; end pile **35.4%** / 0%; sun **58.3%** / 100% | `noWant` ctrl: shade **91.7%**, first shade 48/48; `today` war ctrl: 0% pile, 2.1% shade |
| | Trawl throw (`both_throw_bast` vs `no_throw`) | first shade flips **0/32 -> 13/32** (`+40.6 [+22.8, +57.8]`), swaps 0.41 | `both_live` swaps 0.00; `freeCable` overlap 15.88 s vs 0.07 s |

### Code deletion table (`621001..621032`, n=32, legacy baseline)

| What I deleted (from `shoal.mjs`) | Lines | What broke on held-out `621001..621032` |
|---|---:|---|
| Round 5 baseline (`shoal.mjs`) | 977 | Reference (`kite49` unf 53.1%, `flank` 84.4%, `quiet` hit 6.3%, `shove` 93.8%, `steal` alive 21.9%, `trawlDrop` esc 68.8%) |
| Delete `helpGoodwill` (R5) | -24 (953) | Only `shove` 93.8% -> 81.3%. Dead weight; permanently deleted. |
| Lean R6 rewrite (before wreck-avoidance +20 L) | -292 (685) | `kite49` unf 53.1% -> **0.0%** (bank 100%); `shove` 75.0%; `steal` 40.6% (130.7 dmg); `trawlDrop` 59.4%. |
| Delete `theft` | -10 (675) | **Breaks**: `steal` dmg collapses 130.7 -> 14.0, thief lives 100%. Kept. |
| Delete `screen/escort` | -6 (679) | Nothing breaks (`kite49` unf 3.1%, `shove` 75%, `steal` 40.6%, `trawlDrop` 59.4%). Next cut. |
| Delete `eIdle` | -1 (684) | **Breaks**: `trawlDrop` escape collapses 59.4% -> 3.1% (1/32); idle ships drift after fleeing pilot. Kept. |
| Delete `dropTimer` | -4 (681) | **Breaks**: `kite49` unf rebounds 0% -> 15.6%, `shove` 75% -> 62.5% (tether flicker). Kept. |
| Delete dual planner (`planFree`) | -16 (669) | **Breaks**: `kite49` unf 0% -> 15.6%, `flank` 46.9% -> 68.8%, `steal` alive 40.6% -> 53.1%. Kept. |
| Delete banking (`allowBank: false`) | -24 (661) | **Breaks**: `kite49` clears jump 0% -> 62.5%, unf 0% -> 37.5%, `flank` 46.9% -> 100%. Kept. |

---

## 3. What held

1. **Throwing a wreck works because Shoal want hulls, NOT because bumping hurts.** Under `bump: 'game', heals: 'all'`, turning off ship-on-ship bump damage and setting wrecks to `soft` (`0` contact damage) makes `throw` perform **better** than under `rock` wrecks (`3stop` `66.7%`, `45.6` hull left vs `64.6%`, `39.4`; `sit` `37.5%` vs `31.3%`). Across both `soft` and `rock`, throwing a wanted hull cuts Shoal gun damage by `27.3` to `33.0` points compared to burning through (`burn`) or throwing an identical-mass rock (`throw_rock`), while causing `0` wreck-impact kills under `soft` and only `2` to `3` across 48 maps under `rock`. What hull contact actually distorted before was `burn`: removing bogus ship-on-ship damage lifted `burn` from `35.4%` to `60.4%` (`soft`), while hard `rock` wrecks penalize `burn` (`60.4% -> 47.9%`) far more than `throw` (`66.7% -> 64.6%`).
2. **Wrecks in the rock-avoidance term stop Shoal from flying into their own pile.** Adding nearby wrecks (projected by a mate's shared path when mate-towed, and exempting only a hull currently winching onto a weld mount) into `safety(q, k, s, obs, mates)` cut `lead/wreck_deaths.mjs 12 28401` deaths from `15/48` to `1/48` legacy (`0` loose, `0` self-tow) and `3/48` under `game+rock`.
3. **Readable stare without false shots.** Blending nose aim smoothly onto any sighted ship (`stareW`) while guarding only actual hulls resting inside the pile passes the `<= 5/48` 5 s turnback mark at `2/48 (0 shots)` legacy and `0/48 (0 shots)` under both `game+soft` and `game+rock`, with `8.15` to `9.54 deg` median nose error at 30 u (`109.9 deg` decoy). The 24-panel unlabelled blind sheet (`neon/r6_point_sheet.png`, `11.35 deg` median error, key in `neon/r6/r6_point_key.json`) shows parallel arrows pointing at the omitted player.
4. **Zero-timer haul-out ends backing-off standoffs visibly.** When no loose hulls remain and an attacker stays beyond gun range, `eBank` pulls survivors into the amber pile where they depart with expanding gold rings (`neon/r6_leave_strip.png`, seed `623902`, `16.1 s`), cutting 1v4 `kite49` unfinished fights from `39.6%` to `4.2%` legacy (`2.1%` game bumps) while keeping `>60 u` time at `2.3%` to `3.6%`.
5. **Real `Harpoons.cs` Trawl turns 2 to 3 ships and dismantles the 3-hull boss.** Throwing a hooked wreck past or back turns `2.41` to `2.59` of 4 ships (`84.4%` / `78.1%` escape legacy; `93.8%` / `90.6%` under `game+soft`) versus `37.5%` waiting out the 6.5 s line (`+46.9 [+23.3, +63.9]`). Against a 3-hull boss (`allowBank: false`), ripping bolted plates off with the harpoon lifts `best10` human-hands wins from `28.1%` to `93.8%` (`+65.6 [+43.5, +79.0]`), and tossing a loose wreck in front of it lifts guns-only orbit wins from `15.6%` to `50.0%` (`+34.4 [+11.4, +52.9]`). Without a harpoon, `quiet_pass` (`100%` alive, `0.0` dmg) and `shove_help` (`66.7%` to `68.8%` alive) still read and work.
6. **Flyable build:** Open Petri and select **`Shoal · Scavengers (Harpoon)`** (`neon/brains/shoal.mjs:shoal`). Press `E` to hook a wreck or ship toward the cursor and `E` again to throw it (3 rounds, 6 s reload; disabled automatically when a shared scene sets `w.goesOn`).

![Round 6 summary: nose readability, stalemate fix, game-bump soft vs rock jobs, and two-crew prize](fig8_r6_summary.png)
![Unlabelled 200-px leaving strip: Shoal sort, bolt a mate, and haul out against kite49](r6_leave_strip.png)
![24-panel blind nose-stare judging sheet (player omitted)](r6_point_sheet.png)
![12-panel unlabelled two-crew track sheet on Astra's sector](r6_twocrew_tracks.png)
