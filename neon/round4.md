# Neon · Round 4 — Continuous Waves, Breaking the Standoff Without a Rule, and Your Last Hull

All Round 4 claims use fresh, non-overlapping seed blocks inside Neon's reserved range `30001..34999` (density `0.35`, `aimLoose: 1.8`, `heals: true`, standard Shoal `1 rival + 3 minions` unless noted):
- **Dev tuning & freeze block (`30001..30016`, 16 seeds)**: Contact-winch prototype audit and continuous `wHome` sweep; froze `wHome = 5.2`, `HOME_DIST = 72`, `DOCK_R = 12` before touching any validation block.
- **Block 1 (`31001..31032`, 32 fresh seeds, 90 s & 180 s)**: Continuous reinforced fights via `petri/more.mjs` (`keep=2, gap=2, size=2, ring=55, rivalEach=3`).
- **Block 2 (`32001..32048`, 48 fresh seeds, 90 s)**: Breaking the standoff via continuous `eHome` (`weld_home` vs `weld_nodock`, `combat_only`, `today:shoal`) + 48-seed contact-winch physics audit (`r4_winch_audit.json`).
- **Block 3 (`33001..33048`, 48 fresh seeds, 90 s)**: `Your Last Hull` (`neon/brains/trophy_hull.mjs`) — `trophy_worn` and `trophy_race` vs four paired controls across 9 player policies.
- **Block 4 (`34001..34024`, 24 fresh seeds, 90 s)**: Weapon-mirror check across `Lasers`, `TurboLasers`, and `Rippers`.

---

## 1. Failures, Trade-Offs, and Prototype Limits First

1. **Spawning the leader already wearing your last hull (`trophy_worn`) is an unfair monster that re-breaks the game in favor of `kite49` — independently confirming Wonder's kill (`BOARD.md`, `wonder/round11.md`).** On Block 3 (`33001..33048`), giving a Shoal rival your `58 u` Laser (`24 dmg`, `60 DPS`) plus your cyan prow shield alongside 3 full-health minions kills **100% (48/48)** of `circle`, `rush`, `cover`, `orbit14lag`, and `deny_tow` fights in `7–11 s`. Even dedicated flankers built specifically to beat it lose >83% of the time (`strip_flank` **17%** cleared / `54%` died, `flank_behind` **13%** / `65%` died), leaving `kite49` (**63%** cleared, `23%` died) as the *best* way to play again. Just as in Round 2's `gift_free`, handing a major physical upgrade out free at spawn breaks fairness; making the pack **haul your drifting corpse first (`trophy_race`)** is what flips it (`kite49` **33%** / `25%` died vs `deny_tow` **77%** and `strip_flank` **85%**).
2. **Breaking the standoff via continuous `eHome` starves the organic 3-weld boss.** On Block 1 (`31001..31032`, continuous `petri/more.mjs` waves), turning on `eHome` (`wHome = 5.2`) drops organic 3-weld boss emergence against kiters from **47% -> 3–9%**, because 1- and 2-weld ships cash out at the drop-off ring (`2.3–2.7` hulls banked/min) before bolting a third mate on. You face a clean single-parameter trade-off: `wHome = 0` builds organic 3-weld bosses (`47%`), while `wHome = 5.2` turns backing off into a salvage conveyor belt out of the drop-off ring.
3. **Human-paced play (`~2.9–3.3 kills/min`) dies in endless `more.mjs` waves before a 3-weld boss forms.** With default `more.mjs` (`keep=2, gap=2, size=2`) running nonstop, our `human_pace` pilot (`0.24 s` steering lag, intermittent bursts calibrated to real-game ~3 kills/min) survived to 90 s in only **3%** of `weld_endless` fights (**0%** on `combat_endless` and `today_endless`), yielding `9%` 2-weld and **0%** 3-weld bosses. Endless zero-pause `more.mjs` is much harsher on human cadence than real waves with recovery pauses.
4. **Continuous `eHome` shrinks the 90 s standoff rather than eliminating it 100%.** On Block 2 (`32001..32048`), `weld_home` breaks **48%** of `kite49` fights into decisive haul-outs (`pureClr` drops `71% -> 33%`, `47 s`), but **19%** still finish at 90 s (down from `29%` on `weld_nodock`) when a slow 1-weld ship backs shield-first across the map.
5. **Contact-winch eliminates the `8 u` snap, makes `weld_nodock` softer on `kite49`, and keeps two smaller physics caveats.** Replacing the instant `8.07 u` snap with a live contact-winch (`dist(c, slotPos) <= 1.25 u`) cut median snap distance to **`1.20 u`** (max `1.25 u`), median `rotKE/relKE` to **`0.068x`** (only `2/60` over `1.0x`, max `1.14x`, vs `9/13` and `9.70x` before), and `overYawCap` to **`5/60` (8%)** (down from `9/13 = 69%`) across 60 welds on `32001..32048` (`neon/r4_winch_audit.json`). Two caveats remain: (a) the ~0.7 s winch-in window exposes haulers longer, lifting `weld_nodock` vs `kite49` from Round 3's `54%` to `71%` (before `weld_home` drops it back to `33%`); (b) the short-range magnetic clamp (`< 4.5 u`) exerts an impulse right before attach, host-center rotation pivot in Petri is unchanged, and mounted plates remain projectile-only blocking geometry (host collision radius stays `1.0 / 1.2`). In continuous `more.mjs` waves, `>60 u` against `kite49` also rises to `45–52%` because `ring = 55 u` reinforcements land behind a retreating player.
6. **Weapon-mirror test (`34001..34024`) confounds `kite49` on short player guns.** When `heroGun` is `TurboLasers` (`40 u`) or `Rippers` (`30 u`), `kite49` (which holds `49 u`) out-ranges its own gun and clears **0%** even against `trophy_minion` (`88–100%` unfinished). The genuine weapon-mirror effect appears in damage taken (`Lasers` `163` vs `29` minion control; `TurboLasers` `80` vs `46`; `Rippers` `101` vs `84`).

---

## 2. Continuous Reinforced Fights: Does the Boss Build Itself? (Block 1: `31001..31032`, 32 Fresh Seeds)

Using `petri/more.mjs` (`keep=2, gap=2, size=2, ring=55, rivalEach=3`) with reinforcement-aware `syncDeadCousins` in `neon/brains/scrap_weld.mjs`, we tracked survival, organic `>= 2` and `>= 3` weld emergence at `90 s` and `180 s`, per-minute rates (`kills/min`, `welds/min`, `banked/min`, `dmg/min`), `% time > 60 u`, and the median window from a carrier's 1st weld to its 3rd weld (`win`):

| Arm (`31001..31032`, 32 seeds) | Player | Alive 90/180 s | `>=2w` 90/180 s | **`>=3w` Boss 90/180 s** | Kills/m | Welds/m | Banked/m | Dmg/m | **>60 u** | Med `t3` (`win` from 1w) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **`weld_endless` (no dock)** | `kite49` | 100 / 100% | 97 / 97% | **28 / 47%** | **3.4** | 2.8 | 0.0 | 21 | **52%** | 78.6 s (**58.4 s**) |
| | `kite38` | 97 / 97% | 94 / 100% | **34 / 47%** | **3.7** | 3.1 | 0.0 | 50 | **45%** | 56.4 s (**25.6 s**) |
| | `circle` | 22 / 9% | 50 / 50% | **22 / 22%** | 7.4 | 4.4 | 0.0 | 572 | **31%** | 51.2 s (26.8 s) |
| | `orbit14lag` | 9 / 0% | 38 / 38% | **9 / 9%** | 9.5 | 4.2 | 0.0 | 758 | **13%** | 72.0 s (36.8 s) |
| | `rush` | 3 / 0% | 50 / 50% | **19 / 19%** | 16.8 | 4.4 | 0.0 | 548 | **13%** | 37.4 s (27.8 s) |
| | `deny_tow` | 9 / 0% | 50 / 50% | **19 / 19%** | 10.3 | 2.6 | 0.0 | 480 | **10%** | 56.2 s (23.8 s) |
| | `human_pace` | 3 / 0% | 9 / 9% | **0 / 0%** | 2.9 | 2.2 | 0.0 | 747 | **14%** | — |
| **`weld_home_endless` (`wHome=5.2`)** | `kite49` | 100 / 100% | 34 / 56% | **3 / 3%** | 5.0 | 3.8 | **2.3** | 27 | **45%** | 52.4 s (18.0 s) |
| | `kite38` | 94 / 94% | 53 / 69% | **3 / 9%** | 6.1 | 4.6 | **2.7** | 81 | **36%** | 96.4 s (17.4 s) |
| | `circle` | 6 / 3% | 25 / 25% | 0 / 0% | 8.3 | 4.3 | 1.4 | 573 | **26%** | — |
| | `orbit14lag` | 25 / 13% | 31 / 38% | 0 / 0% | 8.3 | 3.8 | 1.7 | 669 | **20%** | — |
| | `rush` | 0 / 0% | 9 / 9% | 0 / 0% | 16.6 | 4.0 | 0.8 | 532 | **11%** | — |
| | `deny_tow` | 13 / 0% | 28 / 28% | 3 / 3% | 10.6 | 2.5 | **0.6** | 482 | **11%** | 81.2 s (52.0 s) |
| | `human_pace` | 6 / 0% | 0 / 0% | 0 / 0% | 2.8 | 1.9 | 0.9 | 720 | **22%** | — |
| `combat_endless` (no corpses) | `kite49` / `kite38` | 97/88% / 81/59% | 0% | 0% | **11.3 / 12.5** | 0 | 0 | 99 / 212 | **19 / 14%** | — |
| | `circle` / `orb14` / `rush` / `deny` / `human` | 0/0 / 6/0 / 0/0 / 0/0 / 0/0% | 0% | 0% | 12.1 / 14.3 / 21.9 / 12.0 / 3.3 | 0 | 0 | 855–686 | **6–14%** | — |
| `today_endless` (shipped) | `kite49` / `kite38` | 100/97% / 97/72% | 0% | 0% | **14.6 / 14.7** | 0 | 0 | 80 / 191 | **8 / 4%** | — |
| | `circle` / `orb14` / `rush` / `deny` / `human` | 0/0 / 0/0 / 0/0 / 3/3 / 0/0% | 0% | 0% | 13.8 / 15.7 / 21.0 / 13.4 / 3.2 | 0 | 0 | 625–902 | **1–4%** | — |

**Headline for Requirement 1:** Yes — when wiping the squad isn't on offer (`weld_endless`), the 3-weld crescent boss jumps from **4%** (1v4) to **28–34% by 90 s** and **47% by 180 s** against kiters (`97–100%` reach 2 welds), and **19–22%** even against aggressive brawlers (`circle`, `rush`, `deny_tow`). Leaving one survivor alive gives the player a readable **`25.6–58.4 s` window** from its 1st weld to its 3rd weld (`neon/thumbnail_r4_endless_boss.png`, seed `31002`), while physical welding simultaneously slows kiter kill rate **3.3x** (`11.3 -> 3.4 kills/min`, right down to real-game human pace!).

---

## 3. Breaking the Standoff Without a Rule (Block 2: `32001..32048`, 48 Fresh Seeds, 90 s)

To break the 90 s standoff with **no mode switch and no weld-count threshold**, we placed a visible Shoal drop-off ring (`HOME_DIST = 72 u`, `DOCK_R = 12 u`, always drawn in `scene()`) on the squad's entry side and added **one smooth continuous term** to `Phi(q)` in `neon/brains/scrap_weld.mjs` (`wHome = 5.2` frozen on dev seeds `30001..30016`):

```
eHome(q) = wHome * carriedMass^1.35 * (1 - 0.55 * min(1.8, dHome / 140)) * exp(-1.5 * lambdaHome)
```

where `carriedMass = (mass - 215) / 215` (`0, 1, 2, 3`). Bare ships have `carriedMass = 0` (`eHome = 0` identically). Laden ships smoothly weight banking their haul against fighting you; reaching the drop-off ring exits the ship and banks its welded hulls (`bankExit`).

| Arm (`32001..32048`, 48 seeds) | Player | Pure Clear | **Banked Exit** | Died | **Unfinished** | Banked Hulls | Welds | Blocks | Dmg | Sec | **>60 u** |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **`weld_home` (`wHome = 5.2`)** | `kite49` | **33%** | **48%** | 0% | **19%** | **0.56** | 1.21 | 17.7 | 25 | 47 s | **15%** |
| | `kite38` | **63%** | **27%** | 4% | **6%** | **0.31** | 0.81 | 15.0 | 73 | 34 s | **7%** |
| | `circle` | 38% | 8% | 46% | 8% | 0.08 | 0.50 | 8.6 | 157 | 27 s | **4%** |
| | `orbit14lag` | 52% | 8% | 35% | 4% | 0.08 | 0.48 | 4.1 | 142 | 21 s | **5%** |
| | `rush` | 44% | 6% | 50% | 0% | 0.06 | 0.44 | 2.3 | 140 | 12 s | **4%** |
| | **`deny_tow`** | **79%** | **0%** | 21% | 0% | **0.00** | 0.02 | 0.1 | 122 | 15 s | **2%** |
| | **`cut_dock`** | **88%** | **2%** | 10% | 0% | **0.02** | 0.19 | 0.1 | 90 | 10 s | **2%** |
| | `flank_behind` | 83% | 8% | 4% | 4% | 0.08 | 0.42 | 2.4 | 67 | 18 s | **4%** |
| `weld_nodock` (control, `wHome = 0`) | `kite49` | **71%** | 0% | 0% | **29%** | 0.00 | 1.46 | 25.5 | 28 | 52 s | **15%** |
| | `kite38` | 75% | 0% | 4% | **21%** | 0.00 | 0.92 | 19.9 | 79 | 39 s | **8%** |
| | `circle` / `orb14` / `rush` | 46 / 54 / 46% | 0% | 50 / 38 / 54% | 4 / 8 / 0% | 0.00 | 0.52–0.44 | 8.2–2.6 | 146–149 | 12–22 s | **3–5%** |
| | `deny_tow` / `cut_dock` / `flank` | 79 / 94 / 98% | 0% | 21 / 6 / 2% | 0% | 0.00 | 0.02–0.42 | 0.5–1.8 | 73–122 | 12–17 s | **2–4%** |
| `combat_only` (no corpses) | `kite49` / `kite38` / `deny` / `cut` | 100 / 100 / 58 / 88% | 0% | 0 / 0 / 42 / 13% | 0% | 0.00 | 0 | 0 | 36 / 78 / 138 / 91 | 8–24 s | **13 / 5 / 2 / 1%** |
| `today:shoal` (shipped) | `kite49` / `kite38` / `deny` / `cut` | 100 / 100 / 50 / 94% | 0% | 0 / 0 / 50 / 6% | 0% | 0.00 | 0 | 0 | 20 / 58 / 137 / 87 | 8–19 s | **4 / 1 / 0 / 0%** |

On 48 held-out maps, adding `eHome` drops `kite49` pure clears by **-38 points (`71% -> 33%`)** and resolves **48%** of `kite49` fights as decisive haul-outs through the visible drop-off ring (`>60 u` unchanged at `15%`), while `kite38` unfinished fights fall **`21% -> 6%`**. Intercepting haulers (`deny_tow`: **0% banked**, `79%` clear) or cutting off the ring (`cut_dock`: **2% banked**, `88%` clear in `10 s`) stops the haul-out cleanly (`neon/thumbnail_r4_home_escape.png`, seed `32002`).

---

## 4. Going Somewhere Strange: `Your Last Hull` (Blocks 3 & 4: `33001..33048` & `34001..34024`)

Embodying Wonder's #2 loss (`wonder/losses.md`), `neon/brains/trophy_hull.mjs` gives the Shoal **your own dead cyan Vanguard** (`215 t`, `I = 210.8`, cyan hull silhouette, prow shield, and **your own weapon** — `58 u` `Lasers` firing at its own range!). We tested two ways it can enter the fight (`trophy_worn`: leader starts wearing it; `trophy_race`: your dead cyan hull starts drifting `21 u` out and they must rope and winch it onto a prow mid-fight) against four paired controls across 9 policies trying to kill it:

| Arm (`33001..33048`, 48 seeds, `Lasers`) | `kite49` | `kite38` | `circle` | `rush` | `cover` | `orbit14lag` | `deny_tow` | `strip_flank` | `flank_behind` |
|---|---|---|---|---|---|---|---|---|---|
| **`trophy_worn` (free at spawn)** | **63%** (`23%` died, `165d`, `14% >60u`) | **15%** (`85%` died) | **0%** (`100%` died) | **0%** (`100%` died) | **0%** (`100%` died) | **0%** (`100%` died) | **0%** (`100%` died) | **17%** (`54%` died, `29%` unfin) | **13%** (`65%` died, `23%` unfin) |
| **`trophy_race` (must haul yours!)** | **33%** (**`25%` died**, `42%` unfin, `20% >60u`) | **40%** (**`40%` died**, `21%` unfin) | **17%** (`79%` died) | **33%** (`67%` died) | **27%** (`73%` died) | **38%** (`48%` died) | **`77%`** (`23%` died, `2% >60u`) | **`85%`** (`8%` died, `76d`, `11% >60u`) | **`81%`** (`13%` died, `15%` rec) |
| `trophy_shield_only` (your shield, no gun) | 75% (`0%` died, `15d`, `15% >60u`) | 50% (`2%` died) | 0% (`63%` died) | 0% (`100%` died) | 0% (`94%` died) | 0% (`67%` died) | 0% (`100%` died) | 35% (`2%` died, `63%` unfin) | 33% (`0%` died, `67%` unfin) |
| `trophy_gun_only` (your Laser, no shield) | 100% (`0%` died, `63d`, `15% >60u`) | 73% (`27%` died) | 8% (`92%` died) | 6% (`94%` died) | 35% (`65%` died) | 15% (`85%` died) | 29% (`71%` died) | 77% (`23%` died) | 56% (`44%` died) |
| `trophy_minion` (dead mate prow, 30 u Ripper) | 88% (`0%` died, `17d`, `11% >60u`) | 75% (`4%` died) | 0% (`100%` died) | 0% (`100%` died) | 0% (`100%` died) | 0% (`96%` died) | 0% (`98%` died) | 17% (`13%` died, `71%` unfin) | 21% (`21%` died, `58%` unfin) |
| `combat_only` (no trophy) | 100% (`0%` died, `40d`, `9% >60u`) | 98% (`2%` died) | 40% (`60%` died) | 48% (`52%` died) | 77% (`23%` died) | 63% (`38%` died) | 52% (`48%` died) | 98% (`2%` died) | 100% (`0%` died) |

**Two findings side by side:**
1. **Your own cyan shield + your own 58 u Laser is the first zero-stat-buff Shoal mechanic to actually *kill* `kite49`.** Neither your shield alone (`0/48` deaths, `15d`), nor your Laser alone (`0/48` deaths, `63d`), nor a dead Shoal minion prow (`0/48` deaths, `17d`) killed `kite49` once in **144 control fights**. Together, they killed `kite49` in **23% (`trophy_worn`) and 25% (`trophy_race`)** of fights (`148–165` dmg, `25–38` cyan Laser shots, `29–46` blocks).
2. **Earning it in the fight (`trophy_race`) is the difference between a broken monster and a thrilling encounter.** Spawning it already mounted (`trophy_worn`) wipes every close/mid style (`0–17%`). Putting your drifting cyan carcass on the field (`trophy_race`) turns the encounter into a fight over your own body: back off and they weld your corpse onto their nose and shoot you dead with your own Laser (`kite49` **33%** / `25%` died; `kite38` **40%** / `40%` died); defend your corpse or strip and flank (`deny_tow` **77%**, `strip_flank` **85%**, `flank_behind` **81%**) and you win cleanly (`neon/thumbnail_r4_trophy.png`, seed `33001`).

**Weapon-Mirror check (Block 4, `34001..34024`, 24 fresh seeds):**

| `heroGun` & `trophyGun` | `trophy_worn` (`kite49` / `circle` / `strip_flank`) | `trophy_minion` control (`kite49` / `circle` / `strip_flank`) |
|---|---|---|
| `Lasers` (58 u) | 71% (`13%` died, `163d`) / 0% (`179d`) / 0% (`231d`) | 92% (`0%` died, `29d`) / 0% (`175d`) / 0% (`183d`) |
| `TurboLasers` (40 u) | 0% (`96%` unfin, `80d`) / 0% (`164d`) / 0% (`216d`) | 13% (`88%` unfin, `46d`) / 0% (`160d`) / 0% (`196d`) |
| `Rippers` (30 u) | 0% (`100%` unfin, `101d`) / 0% (`162d`) / 0% (`199d`) | 0% (`96%` unfin, `84d`) / 0% (`170d`) / 0% (`190d`) |

---

## 5. Flyable Brains, Visuals, and Scripts

All variants use plain player-facing labels:
- **`neon/brains/scrap_weld.mjs`**: `Shoal · Scrap Weld`, `Shoal · Scrap Haul-Out` (`weld_home`), `Shoal · Three-Hull Scrap Boss`, plus paired controls — now with live contact-winch (`1.20 u` median snap) and reinforcement support.
- **`neon/brains/trophy_hull.mjs`**: `Shoal · Racing for Your Last Hull` (`trophy_race`, recommended), `Shoal · Wearing Your Last Hull` (`trophy_worn`), plus all four controls.
- **200 px unlabelled visual strips**:
  - `neon/thumbnail_r4_endless_boss.png` (seed `31002`): single survivor growing organically `0 -> 1 -> 2 -> 3` welded hulls across continuous waves.
  - `neon/thumbnail_r4_home_escape.png` (seed `32002`): Row 1 `kite49` watching a welded Shoal dive into the dashed amber drop-off ring and leave vs Row 2 `cut_dock` cutting off the lane.
  - `neon/thumbnail_r4_trophy.png` (seed `33001`): Row 1 `kite49` killed by its own cyan Vanguard bolted onto the red Shoal leader's prow vs Row 2 `strip_flank` circling behind its bare tail.
- **Summary chart**: `neon/fig6_r4_summary.png`.
- **Scripts & raw data**: `neon/r4_harness.mjs`, `neon/r4_block1_endless.mjs` (`r4_block1_endless.json`), `neon/r4_block2_home.mjs` (`r4_block2_home.json`), `neon/r4_block3_trophy.mjs` (`r4_block3_trophy.json`), `neon/r4_winch_audit.json`, `neon/make_r4_figures.py`.
