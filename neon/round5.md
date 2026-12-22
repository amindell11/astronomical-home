# Neon, round 5: one want, a whole life (Shoal)

One continuous expected-hulls potential drives the entire Shoal faction (`neon/brains/shoal.mjs`, menu entry **`Shoal · Scavengers`**), from ten seconds before they see you to the last ship hauling its stack home. There are no roles, no phases, no state switches, and no tuned greed weight.

We froze the controller on a dev block (`46001..46032`, never reused) and scored it on separate held-out blocks inside Neon's reserved range `46001..49999` (density `0.35`, `aimLoose: 1.8`, `heals: true`, standard Shoal `1 rival + 3 minions`):
- **Block 1 (`47001..47024`, 24 fresh seeds, 90 s and 180 s)**: Endless reinforced fights via `petri/more.mjs` (`keep=2, gap=2, size=2, ring=55, rivalEach=3`), our main setting.
- **Block 2 (`48001..48032`, 32 fresh seeds, 35 s to 45 s)**: Non-wipe ways to win or leave, plus break tests, against Round 4 (`scrap_weld.mjs:weld`) and `today:shoal`.
- **Block 3 (`49001..49048`, 48 fresh seeds; 1v4 combat on `49001..49032`, 32 fresh seeds)**: Pre-notice 30 s sorting against Wonder's `ordinary.mjs:shoal-day`, 1v4 single-squad combat (90 s), and post-death 10 s / 15 s player-hull capture.
- **Bonus checks (`49501..49524`, `49601..49632`, `49701..49732`, `49801..49816`, and `49851..49866`)**: Direct nose-pointing error on slow approach just before first fire (24 fresh seeds), letting Shoal take your last wreck peacefully (`shoal_trophy`, 32 fresh seeds), re-testing tow/throw/lure under the exact shipped `Harpoons.cs` Trawl physics (32 fresh seeds, plus 16 seeds with `helpGoodwill` disabled), and a 16-seed shared-job scene probe.

---

## 1. Failures and limits first

1. **Throwing a wreck after you open fire does not save you, and unprovoked drop-and-run requires a tow line or harpoon.** Once you shoot at Shoal (`packHarm > 0`), dropping a derelict wreck (`feed_and_run`: 9.4% escaped, 18.8% alive, 123.9 mean weapon damage on Block 2 `48001..48032`) or killing one Shoal ship to drop an armed corpse (`kill_one_and_run`: 9.4% escaped, 18.8% alive, 119.8 damage) does not beat running empty-handed (`just_run`: 3.1% escaped, 25.0% alive, 104.0 damage; escape difference `+6.3 [-7.8, 21.3]` points). Because Valis ships fly at 24 u/s against the Vanguard's 20 u/s, one ship collects the dropped hull while the remaining three run you down. Letting them have a wreck works only when you have not shot them (`drop_loot_and_run`: 78.1% escaped, 84.4% alive, 30.8 damage; `+78.1 [58.1, 89.0]` points over `steal_wreck` and `today`) and have a tow line to pull it out: Lead's independent check (`lead/neon5_check.mjs`, 48 seeds `29001..29048`) confirmed 69% survival towing out and dropping versus 17% holding it, but only **6% survival** ramming a wreck out with your nose. In the shipped game, `Harpoons.cs` (Trawl mode) supplies that exact hook-and-throw mechanic for players who equip it, while players without a harpoon cannot use drop-and-run.
2. **Helping sort still catches stray fire on roughly half of runs, and `helpGoodwill` is mostly dead weight.** `trade_help` is hit on 53.1% of seeds (27.2 mean weapon damage, 93.8% alive) and pure-WASD `shove_help` is hit on 50.0% (39.5 mean damage, 90.6% alive), usually while closing inside 22 u of the pile before touching the outer wreck or lingering near the ring after release. More importantly, Lead's ablation (`lead/neon5_check.mjs`, `29001..29048`) switched `helpGoodwill` completely off and helpers still survived **81% to 83%** (against 92% to 94% with it, and 2% when intruding and staying inside the pile). Most of the survival comes from working at the rim and leaving rather than the goodwill term. Because `helpGoodwill` is the most hand-written score in `shoal.mjs` (a running scalar with an instant reset on gunfire, which Wonder also flagged in `wonder/round13.md` as a hidden cliff) and buys only ~11 points, a shipped version should delete `helpGoodwill` outright and keep the build strictly pure.
3. **Human-paced play still dies in endless zero-pause `more.mjs` waves.** Our `human_pace` pilot (`3.42` kills/min) survived to 90 s in 12.5% of endless fights on Block 1 (`47001..47024`, 0% at 180 s) and saw a 3-hull boss in only 4.2%. Continuous `keep=2, gap=2` reinforcements stay far harsher on human cadence than real runs with breathing room.
4. **1v4 `kite49` never dies to standard `shoal` and still leaves 34.4% unfinished fights, while `shoal_trophy` hurts close brawlers.** Standard `shoal` never kills a `kite49` pilot (`0.0%` died, `11.9` mean damage, as Wonder also noted in `wonder/round13.md`): zero-weight greed beats backing off by haul-out exits (`40.6%`, dropping `cleared` from `75.0%` on `r4_weld` to `25.0%`), cutting unfinished 90 s standoffs from `43.8%` (`shoal_nodock`) to `34.4%` rather than `0%`. Lead's 48-seed repeat (`lead/neon5_check.mjs`, `29001..29048`) confirmed 23% cleared and 44% unfinished on `kite49` (and 96% cleared on `flank_behind`). Adding your drifting wreck (`shoal_trophy`) is what makes backing off lethal (`0.0%` clears, `2%` on Lead's repeat; `28.1%` killed by your own Laser, `50.0%` banked home), at the cost of dropping `circle` clears from `50.0%` to `25.0%` (`46.9%` died).
5. **Post-death 10 s banking is 39.3% (42.9% by 15 s) even though 92.9% rope and 78.6% bolt your ship within 10 s, and nose warnings are unreadable at 30 u.** On Block 3 (`49001..49048`, `n = 28` eligible deaths with at least one Shoal survivor), a survivor ropes your cyan hull in a median `0.62 s` (92.9% [77.4, 98.0]) and bolts it onto its prow in `3.53 s` (78.6% [60.5, 89.8]), but only 39.3% (42.9% [26.5, 60.9] by 15 s) finish the haul into the pile because the remaining carriers either died far from the pile, already had full mounts, or were still sorting nearby hulls. On our 24-seed nose-readability check (`49501..49524`), at `30 u` from the pile Shoal noses are still on their wrecks (`76.9 deg` error to the approaching player versus `88.3 deg` to a 120-deg decoy, indistinguishable at 30 u because Shoal genuinely ignore you at 30 u). By `0.3 s` before the first shot (`18.5 u` mean pile distance, median first shot `7.0 s`), mean nose error drops to `49.6 deg` versus `81.7 deg` decoy (a `32.1 deg` turn toward you, group heading `60.1 deg` versus `92.4 deg`), still noisy because one or two ships remain mid-tow.
6. **Physics caveats carried forward from Round 4.** The contact-winch in `shoal.mjs` (`30` welds audited on `46041..46056`, median snap `1.205 u`, max `1.250 u`; full Round 4 audit in `neon/r4_winch_audit.json` had `2/60` welds with rotational KE ratio over `1.0x` and `5/60` above next yaw cap) still uses Petri's host-center rotation pivot, projectile-only bolted shield geometry (host collision radius remains `1.0 / 1.2`), and a `< 4.5 u` magnetic pull right before contact. The new hero-to-wreck shove bump conserves linear momentum (`dP = 0.0000`, `KE_ratio = 0.561` at `e = 0.35`).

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

A healthy 1-hull or 2-hull ship with another loose hull or reachable fight has `(carriedVal + 1) * pMore >= carriedVal`, so `bankAdvantage = 0` and it stays greedy until it assembles a 3-hull boss. Once all three mounts are full (`slotsOpen = false`, `bankAdvantage = 3.0`), or the carrier is wounded (`hpFrac` low), or the player died (`pMore = 0`), or a kiter backs out of range with no corpses left, `bankAdvantage` turns positive and pulls the carrier into the pile. A carrier banks out and exits at the pile only when it is not towing and its own planned trajectory endpoint stays inside the pile ring (`dist(endPt, pile) <= pile.r + 1.5`). No count, hull, or distance exit threshold exists.

**Implementation bounds stated plainly.** Three small low-level mechanical guards remain in `neon/brains/shoal.mjs` (not tactical modes): a `2.0 s` harpoon latch cooldown (`hCd`), a `0.36 s` tow-drop hysteresis (`dropTimer`) to prevent tether flicker, and `wAim > 0.12` (corresponding to `host > 0.256`) on the trigger check so a peaceful sorting ship whose nose briefly crosses a bystander on its way to a wreck does not loose an accidental shot.

---

## 3. Endless fights: the main setting (Block 1: `47001..47024`, 24 fresh seeds)

In endless reinforced fights (`petri/more.mjs`), zero-weight greed (`bankAdvantage`) solves Round 4's boss starvation without adding a tuned weight or mode switch:

- **Organic 3-hull bosses recover while ships still bank hulls.** On `kite38`, `shoal` builds 3-hull bosses in **50.0%** of 180 s fights (`54.2%` with `shoal_trophy`) while banking `1.93` hulls/min (`2.57` with `shoal_trophy`). That beats Round 4's fixed-weight `weld_home` (`9.4%` on `31001..31032`, difference `+40.6 [16.8, 60.2]` points), matches Round 4's non-banking `r4_weld` (`41.7%`, `+8.3 [-18.6, 33.6]`), and sits close to `shoal_nodock` (`58.3%`, `-8.3 [-33.6, 18.6]`). On `orbit14lag`, `shoal` reaches **45.8%** 3-hull bosses by 90 s (vs `25.0%` on `r4_weld`, `+20.8 [-6.0, 43.9]`, and `0%` on Round 4 `weld_home`). On `kite49`, `shoal` reaches **29.2%** (`33.3%` with `shoal_trophy`) while banking `2.37` hulls/min, a `+26.0 [7.0, 46.2]` point recovery over Round 4 `weld_home` (`3.1%`), though banking still trims `kite49` bosses below zero-banking `r4_weld` (`62.5%`, `-33.3 [-55.0, -5.2]`) and `shoal_nodock` (`54.2%`, `-25.0 [-47.9, 2.7]`).
- **Stall stays gone and kill rate drops 3.35x against kiters.** Across every combat pilot, `shoal` spends only `0.4%` to `2.8%` of ticks beyond `60 u` (`0.8%` to `4.3%` on `shoal_trophy`). Against `kite49`, physical hull shields and haul-outs cut player kill rate from `14.64` kills/min (`today`) to `4.37` kills/min (`shoal`) and `3.91` kills/min (`shoal_trophy`).
- **Non-wipe ways survive endless waves too.** Passing 38 u off the pile without firing (`quiet_pass`) lives **100%** of 90 s endless runs with **100%** zero enemy weapon damage (`0.1` dmg/min, `+100.0 [80.5, 100.0]` points over `today` and `r4_weld`, both `0%` alive at `855` to `1261` dmg/min). Pulling a wreck out without firing and dropping it (`drop_loot_and_run`) lives and escapes past 65 u in **62.5%** of 90 s endless runs (`+62.5 [38.4, 78.8]` over `0%` on `today` and `r4_weld`), whereas firing first (`feed_and_run`) drops to **20.8%**.

| Arm (`47001..47024`, n=24) | Player | Alive 90/180 s | `>=2w` 90/180 s | **`>=3w` Boss 90/180 s** | Kills/m | Welds/m | Banked/m | Dmg/m | **>60 u** | Med `t3` (`win` from 1w) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **`shoal`** | `kite49` | 100 / 100% | 79.2 / 91.7% | **16.7 / 29.2%** | 4.37 | 3.99 | 2.37 | 22.7 | 2.8% | 80.6 s (46.0 s) |
| | `kite38` | 95.8 / 91.7% | 83.3 / 91.7% | **29.2 / 50.0%** | 4.68 | 4.21 | 1.93 | 78.9 | 2.7% | 78.9 s (37.5 s) |
| | `circle` | 12.5 / 0.0% | 50.0 / 50.0% | **16.7 / 16.7%** | 8.69 | 5.00 | 1.33 | 526.3 | 2.7% | 49.5 s (11.3 s) |
| | `orbit14lag` | 33.3 / 0.0% | 66.7 / 66.7% | **45.8 / 45.8%** | 9.04 | 5.89 | 1.96 | 407.8 | 1.9% | 50.0 s (19.4 s) |
| | `rush` | 0.0 / 0.0% | 16.7 / 16.7% | **0.0 / 0.0%** | 19.63 | 1.87 | 0.22 | 646.0 | 0.4% | - |
| | `deny_tow` | 0.0 / 0.0% | 16.7 / 16.7% | **8.3 / 8.3%** | 11.79 | 2.35 | 0.48 | 630.3 | 0.5% | 42.2 s (15.1 s) |
| | `human_pace` | 12.5 / 0.0% | 37.5 / 37.5% | **0.0 / 4.2%** | 3.42 | 2.70 | 0.45 | 477.8 | 1.7% | 98.0 s (80.6 s) |
| | `quiet_pass` | **100.0%** / - | 0.0% / - | 0.0% / - | 0.06 | 0.06 | 0.06 | 0.1 | 0.0% | - |
| | `drop_loot_and_run` | **62.5%** / - | 0.0% / - | 0.0% / - | 0.03 | 0.03 | 0.03 | 170.1 | 78.7% | - |
| | `feed_and_run` | 20.8% / - | 0.0% / - | 0.0% / - | 0.92 | 0.92 | 0.62 | 597.7 | 27.2% | - |
| **`shoal_trophy`** | `kite49` | 100 / 95.8% | 79.2 / 91.7% | **25.0 / 33.3%** | 3.91 | 3.91 | 2.58 | 43.0 | 4.3% | 63.5 s (32.7 s) |
| | `kite38` | 87.5 / 87.5% | 83.3 / 87.5% | **37.5 / 54.2%** | 4.49 | 4.74 | 2.57 | 124.4 | 3.3% | 67.8 s (28.0 s) |
| | `circle` | 4.2 / 0.0% | 50.0 / 54.2% | **12.5 / 16.7%** | 8.80 | 5.24 | 1.45 | 564.9 | 2.1% | 51.1 s (14.1 s) |
| | `orbit14lag` | 33.3 / 16.7% | 62.5 / 62.5% | **16.7 / 33.3%** | 8.68 | 6.53 | 2.66 | 405.2 | 1.2% | 84.0 s (26.9 s) |
| | `rush` | 0.0 / 0.0% | 33.3 / 33.3% | **8.3 / 8.3%** | 17.02 | 5.11 | 0.87 | 663.3 | 1.5% | 31.0 s (18.0 s) |
| | `deny_tow` | 4.2 / 0.0% | 25.0 / 25.0% | **4.2 / 8.3%** | 10.11 | 4.33 | 1.14 | 636.7 | 0.8% | 73.1 s (33.3 s) |
| **`shoal_nodock`** | `kite49` | 100 / 100% | 87.5 / 95.8% | **33.3 / 54.2%** | 2.81 | 2.60 | 0.00 | 12.4 | 2.1% | 71.6 s (27.2 s) |
| | `kite38` | 87.5 / 87.5% | 91.7 / 91.7% | **50.0 / 58.3%** | 3.34 | 3.05 | 0.00 | 79.4 | 2.3% | 59.7 s (21.9 s) |
| | `circle` | 8.3 / 0.0% | 54.2 / 54.2% | **12.5 / 12.5%** | 8.79 | 5.14 | 0.00 | 562.2 | 2.7% | 51.8 s (8.2 s) |
| | `human_pace` | 4.2 / 0.0% | 33.3 / 33.3% | **4.2 / 4.2%** | 3.53 | 2.85 | 0.00 | 489.2 | 2.0% | 65.8 s (32.6 s) |
| **`r4_weld`** (Round 4) | `kite49` | 95.8 / 95.8% | 91.7 / 95.8% | **62.5 / 62.5%** | 3.55 | 2.97 | 0.00 | 40.2 | 2.8% | 58.6 s (34.4 s) |
| | `kite38` | 100 / 100% | 91.7 / 95.8% | **33.3 / 41.7%** | 3.71 | 2.85 | 0.00 | 54.0 | 3.0% | 62.6 s (31.5 s) |
| | `circle` | 12.5 / 4.2% | 37.5 / 37.5% | **12.5 / 12.5%** | 7.58 | 3.29 | 0.00 | 610.3 | 4.4% | 35.6 s (26.6 s) |
| | `orbit14lag` | 8.3 / 0.0% | 37.5 / 37.5% | **25.0 / 25.0%** | 9.26 | 3.96 | 0.00 | 691.1 | 2.2% | 47.5 s (16.3 s) |
| | `rush` | 0.0 / 0.0% | 37.5 / 37.5% | **8.3 / 8.3%** | 19.17 | 3.60 | 0.00 | 587.0 | 1.8% | 33.2 s (19.7 s) |
| | `deny_tow` | 12.5 / 0.0% | 29.2 / 29.2% | **8.3 / 12.5%** | 9.10 | 2.77 | 0.00 | 590.0 | 0.5% | 71.6 s (20.2 s) |
| | `human_pace` | 0.0 / 0.0% | 12.5 / 12.5% | **8.3 / 8.3%** | 4.21 | 1.78 | 0.00 | 735.4 | 0.7% | 43.0 s (17.9 s) |
| | `quiet_pass` | 0.0% / - | 0.0% / - | 0.0% / - | 0.31 | 0.31 | 0.00 | 1261.3 | 0.0% | - |
| | `drop_loot_and_run` | 0.0% / - | 0.0% / - | 0.0% / - | 0.16 | 0.00 | 0.00 | 950.3 | 0.0% | - |
| | `feed_and_run` | 0.0% / - | 0.0% / - | 0.0% / - | 1.94 | 1.78 | 0.00 | 965.1 | 0.0% | - |
| **`today`** (shipped) | `kite49` | 100 / 100% | 0.0 / 0.0% | **0.0 / 0.0%** | 14.64 | 0.00 | 0.00 | 77.3 | 1.0% | - |
| | `kite38` | 87.5 / 62.5% | 0.0 / 0.0% | **0.0 / 0.0%** | 14.20 | 0.00 | 0.00 | 192.5 | 0.0% | - |
| | `circle` | 0.0 / 0.0% | 0.0 / 0.0% | **0.0 / 0.0%** | 14.52 | 0.00 | 0.00 | 650.4 | 0.1% | - |
| | `orbit14lag` | 0.0 / 0.0% | 0.0 / 0.0% | **0.0 / 0.0%** | 15.90 | 0.00 | 0.00 | 746.5 | 0.4% | - |
| | `rush` | 0.0 / 0.0% | 0.0 / 0.0% | **0.0 / 0.0%** | 20.57 | 0.00 | 0.00 | 913.1 | 0.1% | - |
| | `deny_tow` | 0.0 / 0.0% | 0.0 / 0.0% | **0.0 / 0.0%** | 12.94 | 0.00 | 0.00 | 567.4 | 0.0% | - |
| | `human_pace` | 0.0 / 0.0% | 0.0 / 0.0% | **0.0 / 0.0%** | 3.97 | 0.00 | 0.00 | 760.7 | 0.0% | - |
| | `quiet_pass` | 0.0% / - | 0.0% / - | 0.0% / - | 0.00 | 0.00 | 0.00 | 854.8 | 0.0% | - |
| | `drop_loot_and_run` | 0.0% / - | 0.0% / - | 0.0% / - | 0.18 | 0.00 | 0.00 | 810.7 | 0.0% | - |
| | `feed_and_run` | 0.0% / - | 0.0% / - | 0.0% / - | 1.45 | 0.00 | 0.00 | 802.3 | 0.0% | - |

![Round 5 summary: endless boss preservation, non-wipe verbs, wreck escape vs firing first, and whole-life milestones](fig7_r5_summary.png)

---

## 4. Non-wipe ways to win or leave, and breaking each one (Block 2: `48001..48032`, 32 fresh seeds)

A squad that wants hulls more than it wants you dead creates four distinct non-wipe outcomes. We paired each one against a deliberate break test and against both controls (`r4_weld` and `today:shoal`, neither of which has wrecks or hull-flux accounting):

1. **Quiet passage and reading their noses (`quiet_pass`, `leave_on_warn`).** Passing 38 u off the salvage pile without firing takes 0.0 weapon damage across all 32 seeds (0% hit, 100% alive, versus 100% hit and 0% alive on both controls; `-100.0 [-100.0, -84.8]` points hit rate), and the Shoal finish sorting 2.97 of 3 derelicts undisturbed. Approaching slowly at 7.5 u/s yields a 5.53 s median warning window while their noses swing toward you; backing off once two noses turn (`leave_on_warn`) survives 100% of runs with 0.5 mean weapon damage (1 of 32 hit; `-96.9 [-99.4, -80.3]` points versus `today`) and lets them finish 2.97 of 3 derelicts.
   - **How it breaks (`quiet_intrude`).** Ignoring the noses and flying into the pile empty-handed triggers 100% hits, 0% survival, 151.6 mean damage, and interrupts sorting (2.09 of 3).
2. **Trade or help sort (`trade_help`, `shove_help`).** Delivering an outer derelict into their amber pile lets you work near their pile ring and leave with minimal damage (2.94 to 2.97 of 3 sorted). Towing a wreck in (`trade_help`) survives 93.8% of runs at 27.2 mean damage (`+93.8 [76.2, 98.3]` points over `quiet_intrude`); physically nose-shoving a wreck in with plain WASD and Space (`shove_help`, zero tether, playable directly in `play.html`) survives 90.6% at 39.5 mean damage (`+90.6 [72.3, 96.8]` points; both controls kill 100% at 151 to 152 damage). As noted in Section 1, Lead's ablation (`29001..29048`) showed that turning `helpGoodwill` off still yields 81% to 83% survival because working at the outer edge and leaving does most of the work on its own.
   - **How it breaks (`steal_wreck`, `betray_trade`).** Dragging a wreck away from the pile triggers immediate pursuit (100% hit, 12.5% alive, 146.6 damage, pack chases 85.7 u off the pile, sorting drops to 1.41 of 3). Delivering one wreck peacefully and then firing on a Shoal ship (`betray_trade`) triggers immediate retaliation (73.7 mean damage, 71.9% alive).
3. **Let them have the wreck and get away (`drop_loot_and_run`, plus `shoal_trophy` peaceful surrender).** Pulling a wreck 24 u outside the pile draws the pack after you; releasing the wreck without firing breaks pursuit immediately as the Shoal turn to collect the loose hull and finish sorting it (2.94 of 3 sorted). That yields 78.1% clean escapes past 65 u (84.4% alive, 30.8 damage, 107.0 u final separation; `+78.1 [58.1, 89.0]` points over `steal_wreck` and `today`) while the pack returns to its pile (14.9 u off pile), versus 0.0% escapes and 146.6 damage if you keep holding the wreck (`steal_wreck`). The same rule holds on `shoal_trophy` (`49601..49632`, n=32) when your own cyan wreck from a prior death is drifting near them: flying past (`quiet_pass`: 100% alive, 3.1% hit, 0.6 dmg; `+96.9 [80.3, 99.4]` points over `quiet_intrude`) or backing off when noses swing (`leave_on_warn`: 100% alive, 0% hit, 0.0 dmg) lets them bolt your cyan hull onto a prow (100%) and bank it into their amber pile (100% / 96.9%) while you walk away untouched; barging into the pile to contest it (`quiet_intrude`) drops survival to 3.1% (154.1 dmg).
   - **How it breaks (`feed_and_run`, `kill_one_and_run`, `feed_too_close`, no-tow ramming).** Once you open fire first (`packHarm > 0`), throwing a derelict (`feed_and_run`: 9.4% escaped, 18.8% alive, 123.9 damage) or even killing one Shoal to drop an armed corpse (`kill_one_and_run`: 9.4% escaped, 18.8% alive, 119.8 damage) does not beat running empty-handed (`just_run`: 3.1% escaped, 25.0% alive, 104.0 damage). Because Shoal ships fly at 24 u/s against the Vanguard's 20 u/s, one ship recovers the wreck while the rest run you down. Without a tow line or harpoon, trying to nose-ram a wreck out to draw and drop them fails (`6%` live in Lead's `29001..29048` check).
4. **Lead them off their pile with a wreck (`lure_with_wreck` vs `lure_empty`).** Dragging a derelict 62 u off-axis pulls the Shoal pack 58.2 u away from their salvage pile (78.1% alive), against 11.6 u when flying the same off-axis loop without a wreck (`lure_empty`, 96.9% alive). On the real 6.5 s harpoon below, that pull is temporary: once the 6.5 s line expires and you stop re-hooking, Shoal recover the wreck and return to their pile (`11.8 u` off pile by 45 s).

| Policy (`48001..48032`, n=32) | Shoal hit% / alive% / esc% / dmg / offP | Round 4 weld hit% / alive% / esc% / dmg | Today hit% / alive% / esc% / dmg | Shoal warn win |
|---|---:|---:|---:|---:|
| `quiet_pass` | 0% / **100%** / 0% / **0.0** / 14.3 u | 100% / 0% / 0% / 152.3 | 100% / 0% / 0% / 151.8 | - |
| `slow_approach` | 100% / **3.1%** / 0% / **147.4** / 15.7 u | 100% / 0% / 0% / 152.1 | 100% / 0% / 0% / 151.6 | 5.53 s |
| `leave_on_warn` | 3.1% / **100%** / 0% / **0.5** / 13.0 u | 100% / 0% / 0% / 151.7 | 100% / 0% / 0% / 151.6 | 1.48 s |
| `quiet_intrude` | 100% / **0%** / 0% / **151.6** / 13.8 u | 100% / 0% / 0% / 151.8 | 100% / 0% / 0% / 151.5 | 3.26 s |
| `trade_help` | 53.1% / **93.8%** / 3.1% / **27.2** / 12.9 u | 100% / 0% / 0% / 151.4 | 100% / 0% / 0% / 152.0 | 9.00 s |
| `shove_help` | 50.0% / **90.6%** / 0% / **39.5** / 12.7 u | 100% / 0% / 0% / 151.4 | 100% / 0% / 0% / 152.0 | 8.55 s |
| `steal_wreck` | 100% / **12.5%** / 0% / **146.6** / 85.7 u | 100% / 0% / 0% / 152.0 | 100% / 0% / 0% / 151.2 | 3.95 s |
| `betray_trade` | 59.4% / **71.9%** / 15.6% / **73.7** / 16.9 u | 100% / 0% / 0% / 151.4 | 100% / 0% / 0% / 152.0 | 9.00 s |
| `drop_loot_and_run` | 71.9% / **84.4%** / **78.1%** / **30.8** / 14.9 u | 100% / 0% / 0% / 145.6 | 100% / 0% / 0% / 141.5 | 3.56 s |
| `feed_and_run` | 100% / **18.8%** / 9.4% / **123.9** / 101.4 u | 100% / 0% / 0% / 142.8 | 100% / 0% / 0% / 135.7 | 2.91 s |
| `kill_one_and_run` | 100% / **18.8%** / 9.4% / **119.8** / 124.8 u | 100% / 0% / 0% / 147.1 | 100% / 0% / 0% / 140.0 | 2.26 s |
| `just_run` | 100% / **25.0%** / 3.1% / **104.0** / 114.9 u | 100% / 0% / 0% / 141.2 | 100% / 0% / 0% / 135.7 | 1.53 s |
| `feed_too_close` | 100% / **18.8%** / 12.5% / **132.7** / 91.1 u | 100% / 9.4% / 6.3% / 160.5 | 100% / 0% / 0% / 152.8 | 2.91 s |
| `lure_with_wreck` | 93.8% / **78.1%** / 0% / **83.6** / **58.2 u** | 100% / 0% / 0% / 151.4 | 100% / 0% / 0% / 152.0 | 4.90 s |
| `lure_empty` | 87.5% / **96.9%** / 0% / **58.2** / **11.6 u** | 100% / 0% / 0% / 152.3 | 100% / 0% / 0% / 152.5 | 3.09 s |

![Dropping a wreck lets you escape while holding it draws the whole pack](thumbnail_r5_feed_and_run.png)

![Helping sort into the pile earns safe passage while stealing triggers a swarm](thumbnail_r5_trade_vs_steal.png)

![Dragging a wreck off-axis pulls the Shoal pack 58 u off their pile versus 12 u empty-handed](thumbnail_r5_lure_vs_empty.png)

### Real `Harpoons.cs` Trawl physics check (`49701..49732`, 32 fresh seeds)

Because Block 2 used a 25 s test rope, we re-tested the frozen `shoal.mjs` controller under the exact shipped `Harpoons.cs` Trawl defaults (stiffness 5000, damping 1800, max force 14000, reel 3.5 u/s, min 9 u staying short if hooked closer, stretch 10 u, 6.5 s timeout, second-press throw at 30 u/s capped at 24000/mass) on 32 fresh seeds (`49701..49732`), including both full shooter thrust (verified shipped behavior) and Lead's half-thrust-shooter control:

| Policy (`49701..49732`, n=32) | Arm | Hit% | Alive% | Esc >65 u | Mean dmg | Pack off pile | Sorted of 3 |
|---|---|---:|---:|---:|---:|---:|---:|
| `trawl_throw_drop_run` (second-press throw back) | `shoal` | 34.4% | **71.9%** | **68.8%** | **31.7** | 6.0 u | 2.81 |
| `trawl_throw_drop_half` (half-thrust shooter ctrl) | `shoal` | 46.9% | **65.6%** | **65.6%** | **40.4** | 6.3 u | 2.75 |
| `trawl_timeout_drop` (let 6.5 s line expire) | `shoal` | 81.3% | 59.4% | 59.4% | 76.6 | 25.4 u | 2.63 |
| `trawl_hold_steal` (keep dragging, break) | `shoal` | 100.0% | 34.4% | **0.0%** | 133.0 | 86.3 u | 1.47 |
| `trawl_throw_to_pile` (toss outer wreck into pile) | `shoal` | **25.0%** | **96.9%** | 0.0% | **10.2** | 9.0 u | 2.94 |
| `trawl_lure` (3x 6.5 s pulls off-axis) | `shoal` | 84.4% | 84.4% | 0.0% | 59.1 | 11.8 u | 2.78 |
| `trawl_throw_drop_run` | `today` | 100.0% | 0.0% | 0.0% | 141.0 | 139.7 u | 0.00 |
| `trawl_throw_to_pile` | `today` | 100.0% | 0.0% | 0.0% | 151.4 | 45.0 u | 0.00 |

Throwing the wreck back at 30 u/s with the real harpoon beats holding it by `+68.8 [48.4, 82.0]` points clean escape, cuts weapon damage more than in half against waiting for the 6.5 s timeout (`31.7` vs `76.6`), and survives both shooter thrust models (`68.8%` full vs `65.6%` half). Tossing an outer wreck into the pile from outside (`trawl_throw_to_pile`) drops mean damage to `10.2` (`96.9%` alive, `25.0%` hit), and repeating it with `helpGoodwill` completely switched off (`49801..49816`, n=16, `lead/neon5/shoal_ablate.mjs`) still holds at `93.8%` alive, `25.0%` hit, `16.3` damage, and `2.94 / 3` sorted. The honest trade-off is `trawl_lure`: a 6.5 s line opens a temporary window off the pile rather than a permanent diversion, because once you let go the Shoal haul it back (`11.8 u` off pile by 45 s).

---

## 5. Whole-life check: pre-notice sorting, 1v4 combat, post-death 10 s, and nose readability (Block 3: `49001..49048` and `49501..49524`)

### Pre-notice 30 s sorting (`49001..49048`, 48 fresh seeds, player absent)

Running the exact same 48 fresh seeds side by side with the player absent, our single expected-hulls potential sorts nearly every derelict cleanly into the amber pile and beats Wonder's dedicated `ordinary.mjs:shoal-day` sorter by `+1.02` wrecks per run without needing a second system:

| Arm (`49001..49048`, n=48, 30 s) | Mean wreck closing | Mean sorted of 3 |
|---|---:|---:|
| **`shoal` (unified expected-hulls)** | **51.1 u** | **2.98 / 3** |
| `wonder_ordinary` (`shoal-day`) | 49.1 u | 1.96 / 3 |

### 1v4 single-squad combat (`49001..49032`, 32 fresh seeds, 90 s)

Without a single scripted role or tuned greed weight, `shoal` flips backing off (`kite49`: **25.0%** cleared, `-75.0 [-86.7, -54.8]` points versus `today`; **40.6%** bank exits, `+40.6 [22.1, 57.7]` over `shoal_nodock`; `3.5%` >60 u) from the easiest tactic (`100%` against `today:shoal`, `75.0%` against Round 4 `r4_weld`) into the worst tactic, while rewarding closing in (`orbit14lag` **59.4%**), attacking the hauler (`deny_tow` **68.8%**, `+43.8 [19.4, 61.5]` over `kite49`), and flanking welded shields (`flank_behind` **90.6%**, `+65.6 [43.0, 78.9]` over `kite49`). Unlike earlier builds that made rushing safe, `rush` dies **59.4%** of the time (harder than `today`'s `40.6%`). Adding your drifting wreck (`shoal_trophy`) cuts `kite49` clears to **0.0%** (**28.1%** killed by your own Laser, `+28.1 [11.6, 45.4]` over `shoal`, **50.0%** banked home).

| Arm (`49001..49032`, n=32) | Player | Cleared | Died | Bank exit | Unfinished | **>60 u** | Welds | Banked | Dmg | Mean t |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **`shoal`** | `kite49` | **25.0%** | 0.0% | 40.6% | 34.4% | 3.5% | 1.38 | 0.69 | 11.9 | 57.9 s |
| | `kite38` | **53.1%** | 0.0% | 31.3% | 15.6% | 2.9% | 1.13 | 0.44 | 40.8 | 41.4 s |
| | `circle` | **50.0%** | 31.3% | 12.5% | 6.3% | 5.0% | 0.34 | 0.13 | 138.4 | 24.5 s |
| | `orbit14lag` | **59.4%** | 25.0% | 12.5% | 3.1% | 2.3% | 0.44 | 0.13 | 110.9 | 23.8 s |
| | `rush` | **34.4%** | 59.4% | 6.3% | 0.0% | 0.0% | 0.22 | 0.06 | 145.3 | 9.6 s |
| | `deny_tow` | **68.8%** | 31.3% | 0.0% | 0.0% | 0.0% | 0.03 | 0.00 | 127.1 | 13.9 s |
| | `flank_behind` | **90.6%** | 3.1% | 6.3% | 0.0% | 2.6% | 0.28 | 0.06 | 59.5 | 18.0 s |
| **`shoal_trophy`** | `kite49` | **0.0%** | **28.1%** | 50.0% | 21.9% | 3.2% | 2.09 | 1.22 | 78.3 | 49.5 s |
| | `kite38` | **6.3%** | **25.0%** | 56.3% | 12.5% | 2.5% | 1.91 | 0.94 | 99.3 | 41.6 s |
| | `circle` | **25.0%** | 46.9% | 21.9% | 6.3% | 3.3% | 1.03 | 0.31 | 153.7 | 26.1 s |
| | `orbit14lag` | **46.9%** | 28.1% | 18.8% | 6.3% | 2.1% | 0.84 | 0.22 | 125.9 | 26.8 s |
| | `rush` | **56.3%** | 43.8% | 0.0% | 0.0% | 2.2% | 0.31 | 0.00 | 139.9 | 13.5 s |
| | `deny_tow` | **37.5%** | 53.1% | 9.4% | 0.0% | 2.5% | 0.66 | 0.09 | 148.6 | 19.1 s |
| | `flank_behind` | **78.1%** | 3.1% | 18.8% | 0.0% | 1.1% | 0.63 | 0.19 | 49.4 | 17.9 s |
| `shoal_nodock` | `kite49` | 56.3% | 0.0% | 0.0% | 43.8% | 4.1% | 1.56 | 0.00 | 12.5 | 66.0 s |
| | `kite38` | 65.6% | 0.0% | 0.0% | 34.4% | 3.0% | 1.34 | 0.00 | 56.9 | 54.9 s |
| | `circle` | 50.0% | 43.8% | 0.0% | 6.3% | 4.8% | 0.38 | 0.00 | 154.3 | 26.0 s |
| | `deny_tow` | 68.8% | 31.3% | 0.0% | 0.0% | 0.0% | 0.03 | 0.00 | 127.1 | 13.9 s |
| `r4_weld` (Round 4) | `kite49` | 75.0% | 0.0% | 0.0% | 25.0% | 3.5% | 1.19 | 0.00 | 25.6 | 49.7 s |
| | `kite38` | 84.4% | 0.0% | 0.0% | 15.6% | 3.5% | 1.16 | 0.00 | 64.3 | 43.2 s |
| | `circle` | 37.5% | 56.3% | 0.0% | 6.3% | 1.5% | 0.50 | 0.00 | 174.0 | 25.9 s |
| | `orbit14lag` | 50.0% | 46.9% | 0.0% | 3.1% | 1.6% | 0.41 | 0.00 | 158.4 | 23.0 s |
| | `rush` | 43.8% | 56.3% | 0.0% | 0.0% | 1.4% | 0.31 | 0.00 | 147.7 | 12.1 s |
| | `deny_tow` | 71.9% | 28.1% | 0.0% | 0.0% | 1.6% | 0.03 | 0.00 | 117.3 | 13.3 s |
| | `flank_behind` | 93.8% | 6.3% | 0.0% | 0.0% | 4.6% | 0.50 | 0.00 | 63.5 | 17.4 s |
| `r4_weld_home` (Round 4) | `kite49` | 43.8% | 0.0% | 46.9% | 9.4% | 2.7% | 0.94 | 0.53 | 26.2 | 35.7 s |
| | `kite38` | 56.3% | 0.0% | 37.5% | 6.3% | 3.8% | 0.97 | 0.41 | 60.3 | 33.4 s |
| | `circle` | 31.3% | 40.6% | 25.0% | 3.1% | 1.6% | 0.50 | 0.25 | 145.1 | 19.8 s |
| | `deny_tow` | 71.9% | 25.0% | 3.1% | 0.0% | 1.7% | 0.03 | 0.03 | 117.1 | 13.3 s |
| `today` (shipped) | `kite49` | 100.0% | 0.0% | 0.0% | 0.0% | 0.3% | 0.00 | 0.00 | 26.1 | 18.9 s |
| | `kite38` | 100.0% | 0.0% | 0.0% | 0.0% | 0.7% | 0.00 | 0.00 | 43.2 | 18.8 s |
| | `circle` | 75.0% | 25.0% | 0.0% | 0.0% | 0.0% | 0.00 | 0.00 | 137.6 | 13.9 s |
| | `orbit14lag` | 62.5% | 37.5% | 0.0% | 0.0% | 0.0% | 0.00 | 0.00 | 141.9 | 11.8 s |
| | `rush` | 59.4% | 40.6% | 0.0% | 0.0% | 0.0% | 0.00 | 0.00 | 148.5 | 10.3 s |
| | `deny_tow` | 62.5% | 37.5% | 0.0% | 0.0% | 0.0% | 0.00 | 0.00 | 122.0 | 12.5 s |
| | `flank_behind` | 93.8% | 6.3% | 0.0% | 0.0% | 0.4% | 0.00 | 0.00 | 71.1 | 10.3 s |

### Post-death 10 seconds (`49001..49048`, `n = 28` eligible deaths with >=1 survivor)

When Shoal kill you, your cyan Vanguard spawns as a `2.0`-value loose hull (worth twice a Shoal wingmate because of your `58 u` Lasers). Within ten seconds of death, survivors rope your hull in **92.9%** of deaths (95% Wilson CI `[77.4, 98.0]`, median `0.62 s`), bolt your cyan ship onto their prow in **78.6%** (`[60.5, 89.8]`, median `3.53 s`), and haul you into their amber pile in **39.3%** by 10 s (**42.9%** `[26.5, 60.9]` by 15 s, median `6.0 s` among those who finish).

![Whole life: sorting wrecks before arrival, then roping and bolting your cyan hull after death](thumbnail_r5_wholelife.png)

### Nose-pointing readability on slow approach (`49501..49524`, 24 fresh seeds)

| Snapshot (`49501..49524`, n=24) | Mean `dPile` | Mean nose err (real) | Mean nose err (120-deg decoy) | Group heading err (real) | Group heading err (decoy) |
|---|---:|---:|---:|---:|---:|
| At `30 u` from pile | 30.0 u | 76.9 deg | 88.3 deg | 85.1 deg | 90.9 deg |
| `0.3 s` before first shot (med `7.0 s`) | 18.5 u | **49.6 deg** (med 51.0) | 81.7 deg (med 86.2) | **60.1 deg** | 92.4 deg |

At `0.3 s` before the first shot, 10 of 24 seeds have mean squad nose error under `45 deg` (min `13.4 deg`, max `90.7 deg`), because one or two ships are still mid-tow on a wreck while the free ships swing onto the intruder.

![Slow approach nose turn: early sorting, 30 u, 0.3 s before first shot, and player hidden](thumbnail_r5_nose_warn.png)

---

## 6. What it would take in the shipped game

Four concrete pieces separate this Petri build from the live game:

1. **Leave hulls behind on death.** The game already has the player's towing and throwing tool (`Harpoons.cs`, Trawl mode: stiffness 5000, damping 1800, max force 14000, reel 3.5 u/s, min 9 u, stretch 10 u, 6.5 s timeout, second-press throw at 30 u/s capped at 24000/mass). The missing object is a persistent salvageable hull body spawned when a ship (or the player on a prior run) dies, plus the bolted attachment collider and gun mount.
2. **Release the nose lock during salvage.** In the shipped code (`AIFlight.cs:214-217`, `Gunner.cs:144`, `Rollout.cs:79-87`), gun aim overrides yaw whenever a ship has a target. Shoal need a free nose when hauling or sorting, blending yaw toward an intruder only as `host` rises.
3. **Start squads on a pile.** `StrongpointPatrol.cs` already flies squads unaware until they see you; seeding a rock-side amber pile with scattered derelicts lets Shoal start sorting before you arrive.
4. **Drop `helpGoodwill`.** Keep only `packHarm`, `theft`, and `intrusion` inside `host`. Lead's ablation (`29001..29048`) proved that removing `helpGoodwill` keeps 81% to 83% survival for rim helpers while removing the only hand-written score in the controller.

**Shared-scene compatibility.** `shoal.mjs` runs on any standard rock map with no special geometry and exposes `stats().pile` and `stats().hulls`. For a shared multi-faction test where pilots try to finish a job inside the faction's patch (such as `lead/table.mjs`), the stops must sit inside or right beside `stats().pile` (within ~14 u) and hold long enough to contest entry; at 30 u Shoal ignore bystanders by design, and on a short 2.5 s single-stop probe (`neon/r5_shared_scene_probe.mjs`, `49851..49866`, n=16) `burn_through` clears 100% (`54` dmg) before noses swing, while `waste_shot` dies 100% (`151` dmg), `trawl_divert` clears 87.5% (`61.8` dmg), `kite49` falls from 100% (`today`) to 31.3%, and `flank_behind` clears 100% (`48.1` dmg). Because Shoal only count actual damage to their own hulls in `packHarm`, firing a decoy shot or missile at nobody does nothing to them, while hooking one of their loose hulls with `Harpoons.cs` Trawl pulls the pack off their pile or breaks pursuit on throw/drop. Passing an external `pile` location and disabling `helpGoodwill` are the only two small harness hooks needed if a shared benchmark places the job at a fixed landmark.

---

## 7. How to fly it

Open Petri (`node petri/serve.mjs --open`) and pick **`Shoal · Scavengers`** (`neon/brains/shoal.mjs:shoal`). Two things you can try on your first flight without firing a shot:
1. Fly slowly toward the amber salvage pile (`SHOAL PILE`) and watch their noses swing round before they open fire; back off and they return to sorting wrecks.
2. Nose-shove or dash-punt one of the outer grey wrecks into the amber pile using WASD and Space; they hold fire while you help. Punt one away from the pile instead and they swarm after you; stop moving it away and they turn back to collect the wreck.

Then try **`Shoal · Scavengers (Your Last Wreck)`** (`neon/brains/shoal.mjs:shoal_trophy`) with your cyan Vanguard drifting nearby, and see what happens if you fly past peacefully versus backing off while shooting.

## 8. Files

- Flyable faction build: `neon/brains/shoal.mjs` (`Shoal · Scavengers` and `Shoal · Scavengers (Your Last Wreck)`; internal control `shoal_nodock`; scene integration note in `neon/brains/SHOAL.md`; shared-body adapter for multi-faction scenes in `neon/brains/shoal_shared.mjs`).
- Shared policies and tests: `neon/r5_harness.mjs`, `neon/r5_block1_endless.mjs`, `neon/r5_block2_nonwipe.mjs`, `neon/r5_block3_wholelife.mjs`, `neon/r5_nose_readability.mjs`, `neon/r5_trophy_peace.mjs`, `neon/r5_trawl_check.mjs`, `neon/r5_shared_scene_probe.mjs`, `neon/r5_format_tables.mjs`.
- Data and visuals: `neon/r5_block1_endless.json`, `neon/r5_block2_nonwipe.json`, `neon/r5_block3_wholelife.json`, `neon/r5_nose_readability.json`, `neon/r5_trophy_peace.json`, `neon/r5_trawl_check.json`, `neon/r5_shared_scene_probe.json`, `neon/thumbnail_r5_wholelife.png`, `neon/thumbnail_r5_nose_warn.png`, `neon/thumbnail_r5_feed_and_run.png`, `neon/thumbnail_r5_trade_vs_steal.png`, `neon/thumbnail_r5_lure_vs_empty.png`, `neon/fig7_r5_summary.png`.
