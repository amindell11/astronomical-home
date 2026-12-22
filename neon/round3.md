# Neon · Round 3 — Killing the Stall, Physical Scrap Welding, Corpse-Baiting, and the Accidental Boss

All Round 3 claims use fresh, non-overlapping 24-seed blocks (90 s cap, density 0.35, `aimLoose: 1.8`, `heals: true`, standard Shoal `1 rival + 3 minions` unless noted):
- **Dev pilot (not reported in tables)**: `11001..11012` (stall ablation & boss flanking development).
- **Pre-audit heuristic blocks (discarded, never reused)**: `11101..11424` (superseded after Astra's rigid-body audit).
- **Block A (`11501..11524`)**: Stall root-cause elimination (`>60 u` share & unfinished fights).
- **Block B (`11601..11624`)**: Physical Scrap Weld vs six paired controls (`shield_only`, `gun_only`, `neither`, `combat_only`, `gift_free`, `today:shoal`).
- **Block C (`11701..11724`)**: Breaking our own work (`corpse_bait`, `flank_behind`, `deny_tow` vs standard policies).
- **Block D (`11801..11824`)**: Three-weld accidental boss (1v1 + 3 controls, plus organic 1v5 emergence).

---

## 1. Failures, Limits, and Prototype Artifacts First

1. **Physical welding without bonus speed or range cannot kill a backing-off player.** Removing Round 2's speed and fire-rate upgrades means a welded Shoal ship (`maxSpeed` unchanged, heavier mass `430–860 t`, slower acceleration and turning) never catches `kite49` (`0%` player deaths across all 72 `weld` fights in Blocks A–C) and rarely kills `kite38` (`0–4%` deaths). It beats `kite49` (**100% -> 46–71% cleared**) solely through **physical shielded standoffs** (`28–41` shots stopped per fight, `29–54%` unfinished at 90 s), not by chasing the kiter down. Against `kite38`, clear rate drops only modestly (`96–100% -> 79–83%`), because slower rotational inertia lets strafing shots slip past a single prow plate.
2. **The bolted gun does almost nothing on its own.** In Block B (`11601..11624`), `gun_only` (bolted Rippers + real mass/inertia, no shield) lets `kite49` clear **100%**, `kite38` **96%**, `circle` **71%**, and `rush` **92%** — strictly worse than `combat_only` on close-range bots (`circle` 67%, `rush` 50%). In Block D (`11801..11824`), a 3-weld `boss_3weld_gun` with four Rippers and no shield dies *faster* (`5–6 s`) than an unwelded rival (`6–12 s`). Without the physical shield keeping the slower hull alive, added mass and inertia turn extra guns into a fragile turret.
3. **Organic three-weld bosses are rare in small squads.** In standard 1v4 fights against `kite49`, a single survivor organically bolted all three dead mates onto itself in **1 of 24 fights (4%)** on Block B (`maxW = [1, 14, 8, 1]`). Expanding to 1v5 (`1 rival + 4 minions`, Block D) raises organic 3-weld emergence to **2 of 24 fights (8%)** (`maxW = [0, 12, 10, 2]`). Most kite fights produce **1-weld (`50–58%`)** or **2-weld (`33–42%`)** ships; a full 3-weld crescent boss happens reliably only if the player lets one survivor harvest multiple waves or starts a larger pack.
4. **Corpse-baiting does NOT hold as a salvage-specific exploit (corrected after Lead's 48-seed check).** On our 24-seed Block C (`11701..11724`), `corpse_bait` appeared to jump `+29` points (`54%` on `combat_only` -> `83%` on `weld`). Lead repeated it on 48 fresh seeds per cell (`23001+`, `23101+`, `lead/neon3_check.mjs`): the difference shrank to **`+12.5` points `[-6, +31]`** (interval crosses zero), and the exact same pilot clears **`81%`** of `today:shoal` (which has no corpses at all). Most of `corpse_bait`'s win rate is simply being a strong all-around close/mid pilot, not a corpse-specific trap.
5. **Rigid-body prototype artifacts (audited by Astra).** Astra audited `attachPhysicalWeld` twice (`astra/r2/weld_check.mjs`, `weld_follow.mjs`, `weld_retest.json`). Our initial `0.35` inertia factor failed mass/momentum conservation; fixing `attachPhysicalWeld` to full parallel-axis inertia (`I = 651.77 / 1297.60 / 2488.05` across 1/2/3 equal-mass mounts), linear momentum conservation, and actual pre-weld separation for incoming angular momentum eliminated all sign errors (`0/13` on seeds `410721–728`). Two prototype approximations remain and are reported honestly as powered snap-to-mount assembly rather than contact-resolved rigid-body welding:
   - **Snap-to-mount**: once towed `16 u` and `> 34 u` clear, the dead hull snaps from the tow cable onto the mount (`8.07 u` median jump), which acts like an ice skater pulling arms in instantaneously — `9/13` welds exceed Petri's next-tick `maxYawRate` cap and inject up to `9.70x` incoming relative kinetic energy. A future physical pass should reel the dead hull to contact before bolting.
   - **Host-center pivot and projectile-only shield geometry**: Petri's `integrate()` rotates ships around host center `(s.x, s.y)` rather than the shifted combined COM (`0.0193 u` COM drift on a stationary spin tick), and the ship's core collision radius against rocks and hulls remains unchanged (`1.0` minion / `1.2` rival). Mounted plates are **projectile-only shield geometry evaluated before `step(w)`**, not a solid compound collider. `comLx/comLy` still supplies the parallel-axis `I`, incoming `L`, and bolted-gun `omega x r_com` muzzle velocity.
6. **200 px readability splits by weld count.** At 200 px with no labels, the 3-weld crescent boss (`neon/thumbnail_r3_boss.png`) reads instantly — its prow+shoulders arrowhead and shield impact sparks stand out at a glance. In 1v4 fights against `kite49` (`neon/thumbnail_r3_weld.png`), wide camera separation makes a single prow-welded minion smaller, though the double-hull silhouette and purple drifting corpses still separate visibly from `combat_only`.

---

## 2. Killing the >60 u Stall (Block A: Fresh Seeds `11501..11524`, 90 s)

**Root cause in Round 2 (`neon/brains/salvage_field.mjs`).** Round 2's flight potential `Phi(q) = eWeld + eHero + eSelf` gave self-survival `eSelf` a longer decay scale (`exp(-r/34)`, `L_out = 34 u`) than hero-approach `eHero` (`0.14 * exp(-(r-16)/26)`, `L_in = 26 u`), stacked on top of a hard zero cliff in `firePressureAt` beyond `30.6 u`. Past `~45 u`, `d(eSelf)/dr > |d(eHero)/dr|`, turning outer space into a repulsive hill that pushed ships past `60 u` (`68–71%` of ticks against `kite49`), with or without corpses.

**Fix inside `Phi(q)` — zero leash.** In `neon/brains/scrap_weld.mjs`, we restored the physical ordering `L_threat < L_approach`:
- `eSelf` threat decay tightened to `L_threat = 16 u` (`1 / (1 + exp((r - 22)/5))` in-cone threat), matching the range where enemy weapons actually threaten a dodging Valis.
- `eHero` uses smooth time-to-engage `tEngage = max(0, r - 16) / 30` with `exp(-tEngage / 2.2)` (`L_approach ~ 65 u`) and smooth fire pressure (`exp(-max(0, r - 28)/8)`), removing the hard `30.6 u` zero cliff.

| Arm (`11501..11524`, 24 seeds) | Player | Cleared | Died | Unfinished | Damage | Welds | Blocks | Haul Seen | Sec | **Time >60 u** |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `today:shoal` (shipped) | `kite49` | 100% | 0% | 0% | 19 | 0.00 | 0.0 | 0% | 18 s | **4%** |
| `r2_old_combat` (R2, no corpses) | `kite49` | 46% | 0% | **54%** | 38 | 0.00 | 0.0 | 0% | 77 s | **71%** |
| `r2_old_graft` (R2 stat graft) | `kite49` | 21% | 8% | **71%** | 94 | 0.79 | 0.0 | 75% | 80 s | **68%** |
| **`r3_combat_only` (fixed `Phi`)** | `kite49` | **100%** | 0% | **0%** | 34 | 0.00 | 0.0 | 0% | 21 s | **12%** |
| **`r3_weld` (fixed `Phi` + weld)** | `kite49` | **50%** | 0% | **50%** | 30 | 1.92 | 38.9 | 100% | 62 s | **20%** |
| `today:shoal` (shipped) | `kite38` | 100% | 0% | 0% | 52 | 0.00 | 0.0 | 0% | 19 s | **0%** |
| `r2_old_combat` | `kite38` | 96% | 0% | 4% | 57 | 0.00 | 0.0 | 0% | 37 s | **43%** |
| `r2_old_graft` | `kite38` | 46% | 38% | 17% | 140 | 1.42 | 0.0 | 92% | 54 s | **48%** |
| **`r3_combat_only`** | `kite38` | **100%** | 0% | **0%** | 69 | 0.00 | 0.0 | 0% | 21 s | **7%** |
| **`r3_weld`** | `kite38` | **79%** | 0% | **21%** | 71 | 1.50 | 29.3 | 100% | 43 s | **9%** |
| `r3_combat_only` / `r3_weld` | `circle` | 58% / 38% | 42% / 46% | 0% / 17% | 144 / 185 | 0 / 0.58 | 0 / 16.1 | 0% / 79% | 13 / 33 s | **1% / 5%** |
| `r3_combat_only` / `r3_weld` | `rush` | 54% / 50% | 46% / 50% | 0% / 0% | 147 / 139 | 0 / 0.42 | 0 / 2.7 | 0% / 100% | 10 / 12 s | **0% / 2%** |

In `r3_combat_only`, `kite49` time beyond `60 u` drops from **71% -> 12%** and unfinished fights drop from **54% -> 0%**. In `r3_weld`, time beyond `60 u` drops from **68% -> 20%** (ships briefly cross `> 60 u` only while hauling a corpse clear of `CLEAR_R = 34 u`, then return to fight); unfinished fights now happen at fighting range behind `38.9` blocked laser hits, not by hiding off-screen.

---

## 3. Physical Scrap Welding and Six Controls (Block B: Fresh Seeds `11601..11624`, 90 s)

In `neon/brains/scrap_weld.mjs`, every ship minimizes the exact same single flight cost `J(q) = -6 Phi(q) + safety(q)` with zero action menus, zero roles, no craft/wave timers (only a mechanical `2.0 s` cable latch cooldown `hCd` and a `0.36 s` drop debounce `dropTimer`), and **zero stat upgrades**. When a dead mate is towed `16 u` on a live cable and pulled `> 34 u` clear of the player, it bolts onto the hauler's next open rigid mount (`prow (0, +2.05)`, `port (-1.95, +0.95)`, `starboard (+1.95, +0.95)`):
1. **Directional projectile shield (not a compound rock/hull collider)**: ray-ordered segment test evaluated before `step(w)` stops incoming player shots *only* when a bolted hull is hit before the living ship's hull; flanking or rear shots hit bare hull, while core ship/rock collision radius stays `1.0` (minion) / `1.2` (rival).
2. **Bolted original gun**: the dead mate's own `LightRippers` / `Rippers` fires from its mounted offset with its own ammo/reload clock and `omega x r_com` velocity.
3. **Real mass and parallel-axis inertia**: `mass` climbs `215 -> 430 -> 645 -> 860 t` (both `ValisMinion` and `ValisRival` start at `215 t`); `inertia` climbs `100 -> 651.77 -> 1297.60 -> 2488.05` (`ValisMinion`) or `130 -> 681.77 -> 1327.60 -> 2518.05` (`ValisRival`), slowing acceleration and turning with zero bonus hull, speed, range, or fire rate.

| Arm (`11601..11624`, 24 seeds) | Player | Cleared | Died | Unfinished | Damage | Welds | Blocks | Haul Seen | Sec | **Time >60 u** |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **`weld` (shield + gun + mass)** | `kite49` | **46%** | 0% | 54% | 31 | 1.88 | 41.2 | 100% | 70 s | **17%** |
| | `kite38` | **83%** | 4% | 13% | 81 | 1.25 | 22.8 | 92% | 45 s | **5%** |
| | `slash` | **8%** | 46% | 46% | 224 | 1.33 | 16.5 | 100% | 62 s | **1%** |
| | `circle` | **54%** | 38% | 8% | 171 | 0.50 | 14.2 | 92% | 31 s | **3%** |
| | `rush` | **50%** | 50% | 0% | 134 | 0.63 | 4.0 | 100% | 13 s | **3%** |
| | `deny_tow` | **75%** | 25% | 0% | 118 | 0.00 | 0.0 | 88% | 13 s | **2%** |
| `shield_only` (no bolted gun) | `kite49` | 46% | 0% | 54% | 29 | 2.17 | 48.2 | 100% | 67 s | **15%** |
| | `kite38` | 75% | 4% | 21% | 67 | 1.33 | 25.0 | 92% | 44 s | **6%** |
| | `slash` | 25% | 25% | 50% | 199 | 1.38 | 17.2 | 100% | 61 s | **1%** |
| | `circle` | 58% | 29% | 13% | 148 | 0.50 | 13.8 | 92% | 31 s | **4%** |
| | `rush` | 58% | 42% | 0% | 129 | 0.58 | 7.1 | 100% | 15 s | **3%** |
| | `deny_tow` | 75% | 25% | 0% | 118 | 0.00 | 0.0 | 88% | 13 s | **2%** |
| `gun_only` (no shield) | `kite49` | 100% | 0% | 0% | 30 | 1.75 | 0.0 | 100% | 29 s | **15%** |
| | `kite38` | 96% | 4% | 0% | 61 | 1.08 | 0.0 | 92% | 20 s | **6%** |
| | `slash` | 71% | 17% | 13% | 141 | 1.17 | 0.0 | 100% | 33 s | **1%** |
| | `circle` | 71% | 29% | 0% | 126 | 0.50 | 0.0 | 92% | 15 s | **5%** |
| | `rush` | 92% | 8% | 0% | 105 | 0.58 | 0.0 | 100% | 12 s | **3%** |
| | `deny_tow` | 75% | 25% | 0% | 118 | 0.00 | 0.0 | 88% | 13 s | **2%** |
| `neither` (haul & release) | `kite49` | 100% | 0% | 0% | 27 | 0.00 | 0.0 | 100% | 27 s | **15%** |
| | `kite38` | 92% | 8% | 0% | 67 | 0.00 | 0.0 | 92% | 20 s | **6%** |
| | `slash` | 79% | 8% | 13% | 149 | 0.00 | 0.0 | 100% | 36 s | **1%** |
| | `circle` | 67% | 33% | 0% | 129 | 0.00 | 0.0 | 92% | 14 s | **4%** |
| | `rush` | 100% | 0% | 0% | 105 | 0.00 | 0.0 | 100% | 12 s | **2%** |
| | `deny_tow` | 75% | 25% | 0% | 118 | 0.00 | 0.0 | 88% | 13 s | **2%** |
| `combat_only` (no corpses) | `kite49` / `kite38` / `slash` / `circle` / `rush` / `deny_tow` | 100 / 96 / 67 / 67 / 50 / 75% | 0 / 4 / 25 / 33 / 50 / 25% | 0 / 0 / 8 / 0 / 0 / 0% | 32 / 75 / 135 / 145 / 140 / 125 | 0 | 0 | 0% | 23 / 20 / 26 / 14 / 10 / 14 s | **13 / 4 / 0 / 3 / 1 / 2%** |
| `gift_free` (free physical weld) | `kite49` / `kite38` / `slash` / `circle` / `rush` / `deny_tow` | **38 / 42 / 8 / 13 / 0 / 4%** | **0 / 8 / 50 / 79 / 100 / 96%** | 63 / 50 / 42 / 8 / 0 / 0% | 32 / 80 / 196 / 179 / 159 / 181 | 2.9–1.7 | 61 / 61 / 12 / 18 / 5 / 14 | 0% | 74 / 66 / 59 / 30 / 8 / 20 s | **14 / 6 / 0 / 3 / 0 / 4%** |
| `today:shoal` (shipped) | `kite49` / `kite38` / `slash` / `circle` / `rush` / `deny_tow` | 100 / 100 / 75 / 79 / 58 / 71% | 0 / 0 / 25 / 21 / 42 / 29% | 0% | 18 / 58 / 142 / 134 / 152 / 128 | 0 | 0 | 0% | 18 / 19 / 25 / 14 / 11 / 14 s | **4 / 1 / 1 / 1 / 0 / 0%** |

**What the controls separate:**
- **Shield drives the standoff; shield + gun together drive lethality.** Against `kite49`, `shield_only` and `weld` tie at **46%** (`54%` unfinished, `41–48` shots stopped), while `gun_only` and `neither` stay **100%**. Against `slash`, however, `weld` drops clear rate to **8%** (`46%` died, `224` dmg) versus `shield_only` **25%** (`25%` died) and `gun_only` **71%** (`17%` died): the shield keeps the slower hauler alive through the pass so the bolted Rippers can kill. Against `rush`, `weld` closes `neither`'s `100%` clear leak back down to `combat_only`'s **50%**.
- **Hauling still makes the physical weld fair.** Handing out the exact same physical weld free on mate death (`gift_free`) crushes `rush` (**0%**), `deny_tow` (**4%**), `circle` (**13%**), and `slash` (**8%**). Requiring a visible tow flips `deny_tow` from **4% -> 75%** (`0.00` welds completed).

---

## 4. Breaking Our Own Work: Corpse-Baiting and Flanking (Block C: Fresh Seeds `11701..11724`, 90 s)

We tested two players built specifically to farm Scrap Weld:
- **`corpse_bait`**: focuses the weakest minion to create one corpse immediately, then camps `17 u` off that corpse (inside `CLEAR_R = 34 u`), ambushing every survivor drawn in to latch a cable.
- **`flank_behind`**: fights unwelded ships at `26 u`, and against any welded ship dashes tangentially past its shoulder into a close orbit (`13.5 u`) behind its slow-turning bare tail, tracking with line-of-sight yaw rate and holding fire when lined up on the front shield.

| Arm (`11701..11724`, 24 seeds) | Player | Cleared | Died | Unfinished | Damage | Welds | Blocks | Haul Seen | Sec | **Time >60 u** |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `weld` | **`corpse_bait`** | **83%** | 17% | 0% | 110 | 0.08 | 0.1 | 96% | 13 s | **1%** |
| | **`flank_behind`** | **92%** | 4% | 4% | 87 | 0.88 | 5.0 | 100% | 21 s | **4%** |
| | `deny_tow` | **75%** | 25% | 0% | 122 | 0.17 | 0.1 | 88% | 14 s | **2%** |
| | `kite49` | 71% | 0% | 29% | 36 | 1.88 | 27.9 | 100% | 55 s | **15%** |
| | `kite38` | 79% | 4% | 17% | 66 | 1.38 | 25.3 | 100% | 43 s | **7%** |
| | `circle` | 38% | 46% | 17% | 181 | 1.00 | 16.6 | 92% | 36 s | **6%** |
| | `rush` | 58% | 42% | 0% | 127 | 0.38 | 1.9 | 100% | 12 s | **3%** |
| `neither` (haul, no weld) | `corpse_bait` / `flank_behind` / `deny_tow` | 83 / 100 / 75% | 17 / 0 / 25% | 0% | 105 / 72 / 122 | 0 | 0 | 96 / 100 / 88% | 12 / 12 / 14 s | **1 / 3 / 1%** |
| | `kite49` / `kite38` / `circle` / `rush` | 100 / 96 / 83 / 79% | 0 / 4 / 17 / 21% | 0% | 40 / 54 / 131 / 114 | 0 | 0 | 100 / 100 / 92 / 100% | 28 / 23 / 16 / 12 s | **14 / 6 / 6 / 2%** |
| `combat_only` (no corpses) | **`corpse_bait`** | **54%** | 46% | 0% | 140 | 0.00 | 0.0 | 0% | 13 s | **0%** |
| | `flank_behind` | 92% | 8% | 0% | 82 | 0.00 | 0.0 | 0% | 11 s | **2%** |
| | `deny_tow` | 54% | 46% | 0% | 146 | 0.00 | 0.0 | 0% | 14 s | **2%** |
| | `kite49` / `kite38` / `circle` / `rush` | 100 / 96 / 58 / 67% | 0 / 4 / 42 / 33% | 0% | 32 / 65 / 142 / 141 | 0 | 0 | 0% | 23 / 21 / 14 / 10 s | **14 / 4 / 1 / 0%** |

**Correction (Lead's 48-seed replication, `23001+`, `23101+`, `lead/neon3_check.mjs`):** The apparent `+29` point gain for `corpse_bait` on 24 seeds did **not** replicate (`+12.5` points `[-6, +31]`), and the same pilot clears **`81%`** of `today:shoal` (no corpses). Corpse-baiting is therefore **not established** as a salvage-specific farm; `corpse_bait` is largely just a strong pilot. Meanwhile, `flank_behind` already clears `combat_only` at `92%`, yet even when `0.88` welds complete against it, flanking cuts blocked shots from `16.6–27.9` down to **`5.0`** and holds `92%` clear.

---

## 5. Three Dead Mates on One Ship: The Accidental Boss (Block D: Fresh Seeds `11801..11824`, 90 s)

A single surviving ValisRival wearing three physically welded ValisMinions (`prow + port + starboard`: `860 t` mass, `I = 2518.05`, four parallel Rippers, a `~200°` frontal projectile-shield crescent, host collision radius `1.2`, and an exposed `~160°` bare tail — **zero stat buffs**) behaves like a designed shield boss:

| Arm (`11801..11824`, 1v1, 24 seeds) | Player | Cleared | Died | Unfinished | Damage | Blocks | Sec | **Time >60 u** |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| **`boss_3weld_full` (shield + 4 Rippers + 860 t)** | `kite49` | **0%** | 0% | **100%** | 0 | 121.4 | 90 s | **0%** |
| | `kite38` | **0%** | 0% | **100%** | 0 | 131.8 | 90 s | **0%** |
| | `circle` | **0%** | 13% | **88%** | 87 | 59.3 | 82 s | **0%** |
| | `rush` | **4%** | **96%** | 0% | 150 | 11.8 | 9 s | **0%** |
| | `slash` | **13%** | **54%** | 33% | 197 | 18.4 | 56 s | **0%** |
| | **`flank_behind`** | **100%** | **0%** | **0%** | **18** | 15.3 | **16 s** | **0%** |
| `boss_3weld_shield` (shield + 860 t, no bolted guns) | `kite49` / `kite38` / `circle` | 0 / 0 / 0% | 0 / 0 / 0% | 100 / 100 / 100% | 0 / 0 / 34 | 124 / 135 / 70 | 90 s | **0%** |
| | `rush` / `slash` / `flank_behind` | 0 / 29 / 100% | 100 / **8** / 0% | 0 / 63 / 0% | 162 / 148 / 17 | 24 / 23 / 16 | 17 / 76 / 16 s | **0%** |
| `boss_3weld_gun` (4 Rippers + 860 t, no shield) | `kite49` / `kite38` / `circle` / `rush` / `slash` / `flank_behind` | 100 / 100 / 100 / 100 / 96 / 100% | 0% | 0 / 0 / 0 / 0 / 4 / 0% | 0 / 0 / 5 / 28 / 57 / 12 | 0 | 6 / 6 / 10 / 5 / 33 / 6 s | **0%** |
| `boss_unwelded_1v1` (plain rival) | `kite49` / `kite38` / `circle` / `rush` / `slash` / `flank_behind` | 100 / 100 / 100 / 92 / 92 / 100% | 0 / 0 / 0 / 8 / 0 / 0% | 0 / 0 / 0 / 0 / 8 / 0% | 6 / 17 / 68 / 95 / 66 / 17 | 0 | 12 / 9 / 10 / 6 / 22 / 4 s | **0%** |

Every standard policy fails against the 3-weld crescent (`0–13%` cleared, `0% > 60 u`), `rush` dies in `9 s` (`96%`), and the three bolted guns raise `slash` lethality **6.7x** over shield-only (`8% -> 54%` died). Yet getting round behind its slow-turning tail (`flank_behind`) clears **24/24 (100%) in 16 s taking 18 damage**.

---

## 6. Flyable Brains & Visuals

All labels in `neon/brains/` have been scrubbed to plain player-facing names (`scrap_weld.mjs`, `salvage_field.mjs`, `salvage_marginal.mjs`, `qd_elites.mjs`, `cultural_clans.mjs`). Start with:
- **`neon/brains/scrap_weld.mjs`**: `Shoal · Scrap Weld`, `Shoal · Three-Hull Scrap Boss`, plus the four controls (`Scrap Shield`, `Bolted Gun`, `Haul Only`, `Pack Hunt`).
- **200 px unlabelled visual strips**:
  - `neon/thumbnail_r3_boss.png` (seed `11801`): Row 1 `kite49` bouncing white spark stars off the 3-weld crescent shield vs Row 2 `flank_behind` whipping past its shoulder to kill its bare tail.
  - `neon/thumbnail_r3_corpse_bait.png` (seed `11705`): Row 1 `corpse_bait` dropping one minion and executing haulers on the body (zero welds) vs Row 2 `kite49` on the same map feeding a 2-weld ship.
  - `neon/thumbnail_r3_weld.png` (seed `11705`): Row 1 `weld` vs Row 2 `combat_only` against `kite49`.
- **Summary chart**: `neon/fig5_r3_physical_weld.png` (Blocks A–D).
- **Scripts & raw JSON**: `neon/r3_harness.mjs`, `neon/r3_blockA_stall.mjs` (`r3_blockA_stall.json`), `neon/r3_blockB_weld.mjs` (`r3_blockB_weld.json`), `neon/r3_blockC_break.mjs` (`r3_blockC_break.json`), `neon/r3_blockD_boss.mjs` (`r3_blockD_boss.json`), `neon/make_r3_figures.py`.
