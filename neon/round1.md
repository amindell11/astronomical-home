# Neon — Round 1: Origins of Tactics (Evolution, Ecology, Cultural Drift)

## Three Bets (Curtain Test)

**Bet 1 — Player-Glass MPC MAP-Elites (`neon/brains/qd_elites.mjs`).**
Three squads on identical Shoal hulls fight like distinct factions — one pinches you into rocks at 12 u, one counter-rotates and sprints out while reloading, one holds a 30 u wall — because an offline search mapped diverse tactics over Petri's real MPC using only player-side geometry. Treating identical hulls as the same fight gets you killed, because a counter that beats one cell (`rush` 64% vs Cell `1,2`) drops to 0% on a neighbour (`1,1`).

**Bet 2 — Biological Cultural Drift via GP-ITE (`neon/cultural_drift.mjs`).**
Repeating one fighting habit across a sector makes later waves visibly punish it, while flying a bait style for four fights and switching on the fifth catches the faction mid-read in the wrong counter. Assuming static enemies costs you the habit tax; assuming telepathic adaptation misses that killing Shoal escapees starves their memory and feeding the Veil bad deaths poisons their prior.

**Bet 3 — Unscripted Marginal-Value & Self-Feeding Ecology (`neon/brains/salvage_marginal.mjs`).**
Every identical ship maximizes one continuous marginal sum — prize value times arrival odds minus crew loss risk — so hauling, screening, rescuing dead mates, mid-fight job swaps, and retreating fall out with zero role IDs, morale flags, or hull thresholds. Back-pedalling (`kite`) looks safe on hull damage, but lets the crew haul wrecks and dead cousins over the rim while pushing in (`rush`) breaks the tow and destroys them.

## What We Measured

All runs used updated Petri (`aimLoose=1.8, heals=true`, occluded sightings, per-ship RNG), identical `shoal` hulls (`1 rival + 3 minions`; `+4` in `tell_apart`), and three held-out bots (`cover*`, `slash*`, orbit-reverser `feint*`).

- **Diagnostic Negative (Run 1A, 9,600 fights, `neon/qd_search.mjs`):** Reactive steering without MPC lookahead overfit 2 training seeds (`viable=0` unseen). Player-side `Burst` (Gini of 0.5 s shot bins) collapsed (`r=0.22` unseen seeds, `r=-0.26` held-out bots), whereas `Crossfire` transferred cleanly (`r=0.81` unseen, `r=0.97` held-out).
- **MPC MAP-Elites (Run 1B, 6,480 search fights + 8 unseen seeds `101..108`, `neon/qd_mpc_search.mjs`, `neon/validate_mpc.mjs`):** Evolving a 30-float, 2-phase cost genome over `makePlanner` filled 14/25 cells (`evoSeed=42`) and 15/25 (`evoSeed=1337`) on `Crossfire × Range`. Variety survived unseen seeds (`CF r=0.71/0.83`, `Range r=0.88/0.87`) and held-out bots (`r=0.85–0.95`). Single-term ablations (12 seeds `101..112`) on `Cell (2,1) [s1337]` showed harpoon (`heroWin` 57%→76% without it) and rock gene (57%→63%) carried real load, 2-phase switching caught `kite`/`feint*` (92%→100% / 83%→100%), while stripping role-split (49%) or nose-unlock (53%) actually *helped* lethality vs `cover*`. Pure combat still could not break `kite` (88–100% win across all 29 cells).
- **Motion-Only Separation (`lead/tell_apart`, seeds `201..214`, `neon/test_tell_apart.mjs`):** Three archive cells (`1,1`, `1,0`, `1,2`) on identical Shoal hulls scored **79.5%** unseen maps / **74.8%** unseen player style (guessing 35% ± 4%). Stripping harpoons *raised* separation to **86.2% / 80.0%** — beating `today` (56%/48%) and Wonder's moments (72%/69%).
- **Cultural Drift (400 trials × 8 fights, `neon/cultural_drift.mjs`):** GP-ITE over the 14 `s42` cells taxed repeating `circle` (46%→72% Veil death; 57% Shoal escapee-only), `rush` (61%→88%), and held-out `cover*` (19%→36%) / `feint*` (11%→26%) with zero habit rules. Well-poisoning worked: 4× `kite` bait → fight-5 `slash` cut death to **8%** vs 17% naive / 26% adapted (`feint→slash` 12% vs 26%; `kite→rush` 69% vs 92%).
- **Unscripted Marginal Ecology (12 seeds `101..112`, same metrics, `neon/test_marginal_ecology.mjs`):**
  - `control_4` (4 fighters): `kite` #1 (92% alive, 3.8/4 kills, 86.3 dmg) > `rush` (50%, 3.5).
  - `control_2` (2 fighters): `kite` still #1 (100% alive, 2.0/2 kills, 46.8 dmg) > `rush` (83%, 1.8, 102.6 dmg) — ruling out "fewer guns."
  - `self_feeding` (0 arranged wrecks; kills spawn dead cousins): `circle` 50% alive (116.8 dmg), `rush` #1 kills (**3.8/4**, 0.08 cousins out), `kite` 2.3/4 kills (1.8 escape, 0.50 cousins out), with mid-fight swaps in **75–100%** of fights (`enemy_side`, `behind_hero`, `one_wreck` showed the same `rush > kite` flip; e.g. `enemy_side` seed 104: Rival hauls, yields to Minion at 5.0 s to screen, resumes hauling at 7.4 s).

## What Surprised Us

1. Stripping harpoons raised `tell_apart` (`74.8% → 80.0%` unseen style): tethers homogenised range, whereas pure MPC cost geometry separated factions cleanly.
2. Evolution invented counter-rotating sprint-cover + reload-relay (`Cell 4,0`) and `mate-in-nose` rock-dragging (`Cell 2,2`), yet still failed to beat `kite` (88–100%) without non-kill stakes.
3. Zero-scenery `self_feeding` kept lethal teeth (`circle` 50% alive) while driving spontaneous Rival↔Minion handoffs.

## Strongest Objection

Pre-placed salvage lowers player hull danger (5–28 dmg) as haulers turn noses away, and `self_feeding` only bites if the sector loop makes extracted cargo or escapees cost the player something (starving upgrades or teaching the next wave). Marginal value still needs six calibrated constants, and combat QD alone cannot break `kite` on out-ranged hulls.

## Most Outrageous Version That Might Still Work

One shared offline MAP-Elites archive plus one marginal-value drive per faction over its own physical currency and transmission law: Shoal haul dead cousins and only *escapees* teach the next crew; Veil upload *every death* to GP-ITE so you can poison their prior; Bastion copy only *witnessed* champions. Every fight both drops physical stakes on the field and writes the next wave's culture.
