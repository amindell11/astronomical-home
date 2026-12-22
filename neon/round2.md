# Neon — Round 2: Zero-Menu Flight Cost, Same-Fight Grafts, Live Drift, Nose-Free Evolution, and Breaking Photograph

All Round 2 experiments run on fresh seeds (`7001..7020`, `7101..7120`, `7201..7220`, `8001..8014`) with identical hulls, identical scoring across arms, and paired single-mechanism controls.

---

## 1. One Flight-Cost Quantity, Zero Action Menu (`neon/brains/salvage_field.mjs`)

Round 1's marginal salvage brain still carried a discrete action menu (`haul / screen / hunt / home`). Round 2 deletes the menu entirely: **zero `choice.kind`, zero `decideAction()`, zero role IDs, zero morale flags, zero HP thresholds**.

Every living ship runs the exact same MPC planner minimizing one continuous scalar potential (in units of ship-masses, plus Petri's stock `safety`):

$$J(q) = -6\,\Big[\underbrace{\sum_c m_c \, V_{\text{graft}} \, P_{\text{deliver}}(c \mid q)}_{\text{softmin reach + tow progress + screening}} \;+\; \underbrace{V_{\text{hero}} \, P_{\text{kill}}(h \mid q)}_{\text{concave crew fire pressure}} \;+\; \underbrace{m_s \, P_{\text{survive}}(s \mid q)}_{\text{continuous vulnerability}}\Big] + \text{safety}(q)$$

How behaviours fall out of $J(q)$ with no menu:
- **Haul vs. screen split:** `tReach` uses a smooth softmin ($\tau = 4\,\text{u}$) over untethered ships' distances to each dead cousin $c$. Only the closest ship feels a steep approach gradient onto $c$; farther mates get $\partial t_{\text{reach}}/\partial q \approx 0$ and instead lower $J$ via screening/interposing fire pressure on the hero.
- **Nose freedom without a mode switch:** Each replan compares nose-on-hero (guns active) against nose along steepest descent $-\nabla J(s)$ (guns off, full $5400\,\text{N}$ forward thrust) on the **exact same scalar $J(q)$**; lowest cost wins. Magnetic clamps latch automatically within $9.5\,\text{u}$ of an untethered dead hull and release only if fighting without the rope strictly lowers $J$.
- **Emergent role swaps (no role tags exist in control):** Measured purely from trajectory physics (`tow` vs. `fight` vs. `evade`) across 20 fresh seeds (`7001..7020`), ships spontaneously swap into and out of towing in **70%–100% of fights across all 8 bots** (**0%** in `control_combat`), including Rival↔Minion handoffs (e.g., `rush` seed 7001: Rival swaps `fight→tow` at 1.4 s, drops tow at 5.4 s, Minion #4 picks up `fight→tow` at 5.7 s).

### Where the Single-Quantity Formulation Breaks (Measured Honestly)
1. **Pure defensive "crew mass home" (`HERO_MASS_VAL = 0`, `neon/test_breakage.mjs`):** On 10 seeds (`7001..7010`) with zero pre-placed wrecks, all 4 ships turn tail immediately and never fire (`100%` timeouts; `2.3–4.4` incidental rock damage). Without either pre-placed loot or a threat-neutralization term, pure "hull home" flees at $t = 0$.
2. **Pure 9D `freeYaw: true` (`graft_freeyaw`, 10 seeds `7001..7010`):** Eliminating even the dual-heading comparison keeps **90%–100% emergent role swaps** (`1.0–1.5` grafts/fight) — and **wrecks gun accuracy** because 48 random Gaussian samples in 9D cannot hold a 3° weapon cone (`rush` win jumps to `100%` at `74.4` dmg; `kite` takes only `33.8` dmg with `0%` wins / `100%` alive timeouts).
3. **Myopic horizon ($1.7\,\text{s}$):** Raw terminal rope displacement has zero gradient from $25\,\text{u}$ away; $P_{\text{deliver}}$ must remain a smooth analytical value-to-go over distance remaining.

---

## 2. Same-Fight Cost: Dead-Cousin Graft Cannibalization (No Timers, No Spawn Waves)

To answer why Round 1 made `rush` too easy to survive (`100%` alive) and what a haul does *within the same fight*:
- **Zero timers, zero spawn waves, zero fixed arena circle.** Every killed Shoal ship drops its 215-ton dead hull (which physically blocks shots passing through it — shielding a hauler's back against straight-back kiting).
- If a survivor physically tows a dead hull **$16\,\text{u}$** on a live cable **and** pulls it **$34\,\text{u}$ clear of the player**, it welds the dead cousin's plating, booster thruster, and twin Ripper onto itself (`+55 hull`, `+40 shield`, `+9 u/s` speed, `+12 u` range, `0.55×` fire cooldown, visibly drawn in `scene()` as glowing amber/pink graft rings) and **turns right back into the same fight**. Nobody despawns.

**20 Fresh Seeds (`7001..7020`, Identical Deathmatch Win % / Alive % / Kills / Damage):**

| Player Style | `control_combat` (no corpses, 0% swaps) | `control_nograft_return` (haul & return, no upgrade) | **`graft_field` (same-fight weld upgrade)** | `escape_field` (menu-free escape) |
|---|---|---|---|---|
| **`long_kite` (49 u, Law D)** | 50% win / 100% alive (38.6 d) | 40% win / 100% alive (33.5 d) | **10% win** / 100% alive (**83.7 d**, 1.10 grafts, 85% swaps) | — |
| **`kite` (38 u)** | 65% win / 95% alive (60.4 d) | 75% win / 100% alive (60.0 d) | **45% win** / 80% alive (**123.1 d**, 0.80 grafts, 80% swaps) | 85% win (52.1 d, 0.8 esc) |
| **`slash*`** | 45% win / 80% alive (131.0 d) | 55% win / 95% alive (100.6 d) | **25% win** / 50% alive (**167.9 d**, 1.30 grafts, 100% swaps) | 75% win (97.6 d) |
| **`circle`** | 15% win / 15% alive (163.9 d) | 40% win / 45% alive (150.9 d) | **10% win** / 10% alive (**180.6 d**, 0.70 grafts, 70% swaps) | 55% win (141.6 d) |
| **`rush`** | 35% win / 35% alive (159.4 d) | **70% win** (survival leak!) | **30% win / 30% alive** (**158.1 d** — leak closed!, 100% swaps) | 80% win (112.5 d) |
| **`cover*`** | 50% win / 50% alive (136.8 d) | 55% win / 55% alive (127.4 d) | **45% win** / 45% alive (140.0 d, 75% swaps) | 60% win (118.8 d) |
| **`feint*`** | 90% win / 90% alive (108.2 d) | 100% win / 100% alive (83.5 d) | **80% win** / 80% alive (111.2 d, 95% swaps) | 100% win (77.9 d) |
| **`deny_tow*` (right theory)** | 70% win / 70% alive (135.3 d) | 95% win / 95% alive (106.2 d) | **90% win / 90% alive** (**0.15 grafts**, 113.8 d, 100% swaps) | 95% win (103.9 d) |

Three clean conclusions:
1. `control_nograft_return` reproduces the Round 1 survival leak (`rush` 35%→70%, `circle` 15%→40%). Turning the weld upgrade on (`graft_field`) **closes the leak completely** (`rush` returns to 30% alive, `circle` 10%).
2. **Wrong vs. right theory on the exact same deathmatch score:** backing off (`kite` 38 u → 45% win, `long_kite` 49 u → **10% win**, damage more than doubles) feeds grafts (`0.80–1.10`/fight); pushing in when a green tow cable appears (`deny_tow*`) punishes nose-turned haulers, cuts grafts to `0.15`, and jumps from `70%` (`control_combat`) to **`90%` win**.
3. **200 px unlabelled visual proof (`neon/thumbnail_r2_graft.png`, `neon/thumbnail_r2_graft_vs_deny.png`):** On seed 7003, a minion visibly tows a dead cousin outside the 34 u circle, welds up to a glowing double-graft ring, and hunts `kite` down for 208 dmg (`heroWin = 0`), while `control_combat` ends cleanly in empty space and `deny_tow` finishes inside the circle with zero grafts.

---

## 3. Two Honest Negatives: Nose-Free Pure Combat & Unguided Live Cultural Drift

### A. Nose-Free Pure-Combat Evolution vs. `kite` (`neon/evolve_nosefree.mjs`)
We evolved a 16-float tactical genome directly over `today('shoal', { extra, nose })` (zero harpoons, stock `Valis` hulls) specifically to kill `kite` across 2 independent seeds (`42` and `1337`, 16 generations each), then validated on **20 fresh seeds (`7101..7120`)** paired against the exact same genomes with `nose` locked:
- **Both evolved nose-free champions scored `0/40` kills on `kite`** (`100%` hero win: `34.5` dmg for seed 42, `33.7` dmg for seed 1337).
- **Surprise negative:** locking the nose back on the player actually dealt **more** damage to `kite` on both seeds (`51.6` and `57.3` dmg vs. `34.5` and `33.7`; `today:shoal` baseline `44.1` dmg) and beat nose-free against `circle` (`50%` vs `75%`) and `rush` (`30%` vs `50%`).
- **Why:** A `ValisMinion` pays `0.64–1.26 s` to turn its nose back (Lead's turnback measurement), while Vanguard's zero-wander 58 u Lasers kill a 35-HP minion in `0.40 s`. Pure deathmatch on out-ranged fragile hulls really is a dead end against `kite` even with free noses — nose freedom only pays when the ship is *doing something else* (hauling a corpse, or building toward a graft).

### B. Real 15-Generation Live-Fight Cultural Drift (`neon/live_cultural_drift.mjs`)
Three Shoal clans started from the **exact same Gen-0 ancestor** (`today('shoal', { extra, nose })`, zero harpoons, identical hulls) and evolved through **15 real live-fight generations** (survivor-weighted reproduction) against `kite` (`Clan K`), `rush` (`Clan R`), and `circle` (`Clan C`), paired against **3 random-drift clans** (same Gen-0, same mutation rate, random survival).
- **Lethality specialized cleanly** on fresh seeds (`8001..8014`): `Clan K` dealt **3.4× more damage to `kite`** than `Clan R` (`57` vs `17` dmg) and crushed `slash` (`43%` vs `86%`), while `Clan C` crushed `rush` (`29%` vs `Clan K`'s `64%`) and random drifters decayed into harmless `5–14` dmg targets.
- **Honest negative on `lead/tell_apart` (motion alone, seeds `8001..8014`):** Selected clans scored **`54.8%` unseen maps / `45.2%` unseen player style** (chance `34% ± 5%`) — **worse than the random-drift control (`59.1% / 52.4%`)**, and confirmed by the 200 px unlabelled strip (`neon/thumbnail_r2_live_drift.png`), where both clans look like close-range chasers after Frame 2.
- **Why:** Free selection inside a single `30 u` Ripper weapon envelope **converges** (`Clan K` $R=15\,\text{u}$, `Clan R` $R=13\,\text{u}$, `Clan C` $R=9\,\text{u}$), shrinking spatial separation compared to random drift — whereas Round 1's MAP-Elites archive explicitly preserved separated behavioral niches and scored **`86.2% / 80.0%`** harpoon-stripped on the exact same benchmark. **Lesson:** unguided live cultural drift in pure deathmatch converges; real cultural drift needs either a MAP-Elites repertoire to navigate over, or divergent ecological stakes.

---

## 4. Breaking Photograph & Pass (`neon/attack_photograph.mjs`)

On 20 fresh seeds (`7201..7220`, Veil 1+4), a trivial `long_kite` bot backing to `49 u` (inside Vanguard's `58 u` Lasers, outside `REACH = 46 u`, faster than Nightshade `25` vs `22–24 u/s`) broke both:
- **`lead:photograph`**: `kite(38u)` 35% win (65% photo), `eclipse` 90% → **`long_kite(49u)` 95% win (5% photo, 0% died)**.
- **`wonder:pass`**: `kite(38u)` 25% win (75% photo), `eclipse` 55% → **`long_kite(49u)` 80% win (20% photo, 0% died)**.

Lead's follow-up confirmed this generalizes into **Law D**: any prize attached to the player runs away with the player; prizes must live in a physical place (like dead hulls in `graft_field`, where backing to `49 u` drops player win rate to **`10%`**).

---

## Flyable Brains & Artifacts

- **Flyable brains (`neon/brains/`):**
  - `neon/brains/salvage_field.mjs` — `graft_field`, `escape_field`, `control_nograft_return`, `control_combat`, `graft_freeyaw` (always draws corpses, physical tow arcs, 34 u clearance boundary, and graft rings in `scene()`).
  - `neon/brains/cultural_clans.mjs` — `clan_kite`, `clan_rush`, `clan_circle`, `nosefree_kite` (direct on `today('shoal', { extra, nose })`).
- **Figures & 200 px unlabelled thumbnails:** `neon/fig4_r2_summary.png`, `neon/thumbnail_r2_graft.png`, `neon/thumbnail_r2_graft_vs_deny.png`, `neon/thumbnail_r2_live_drift.png`.
- **Scripts & raw data:** `neon/test_salvage_field.mjs` (`salvage_field_results.json`, `graft_longkite_results.json`), `neon/test_breakage.mjs` (`breakage_pure_mass.json`), `neon/evolve_nosefree.mjs` (`nosefree_results.json`), `neon/live_cultural_drift.mjs` (`live_cultural_drift_results.json`, `tell_live_clans_score.json`, `tell_live_random_score.json`), `neon/attack_photograph.mjs` (`attack_photograph_results.json`), `neon/make_r2_figures.py`, `neon/export_r2_brains.mjs`.
