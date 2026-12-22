# Wonder — round 10

**Failures first.** The first slow-vane design (four saturating front sectors) failed its fresh block: long-kite won 92% and the Veil almost never finished a picture, so it was replaced rather than retuned on those seeds. The shipped replacement wins its intended comparisons, but death-frame credit is large enough that "long exposure" is partly a tax on killing seeing cameras. In the matrix, no Bastion cell ever produced a Recovered-intact verdict: every Bastion "success" below is denial by timeout, crew kills, or a broken disabled hull, not a rescue. The ghost charge is dropped per instruction; nothing here revives it.

## 1. The vane, slowed (`brains/vane2.mjs`)

Keep from the photograph: two views, rock/hero sightline breaks, they leave when they have it. Change what a picture is:

- **Long exposure:** NEED 24 (was 4.5) of best-pair time at the fixed vane, with the usual decay when no pair qualifies.
- **Last frame:** a ship killed while it can currently see the vane banks a quarter of the picture (6 units). A ship killed while its view is rock- or hero-eclipsed banks nothing. Scene drawing flashes the dying camera, so the tax is visible, not a hidden ledger.
- Subject, reach, planner pair pay, and hero-hull eclipsing are otherwise the round-9 vane. `vane2-noshade` removes hero eclipsing as the ablation.

The discarded sector-panorama iteration is recorded because it was measured: after correcting its sectors to the vane's visible front semicircle, on fresh seeds 14001–14024 it photographed long-kite only 8% and shade 0%, with the Veil usually eliminated before four sectors could fill.

Final build, fresh seeds **15001–15024**, 24 fights/cell, density 0.35 (`measure_vane.mjs`):

| player | player win | photographed | player killed | mean duration |
|---|---:|---:|---:|---:|
| shade (station 5 u off subject) | **92%** | 0% | 4% | 23.6 s |
| cover (station 1.5 u off subject) | 88% | 4% | 8% | 19.1 s |
| circle | 67% | 33% | 0% | 12.9 s |
| eclipse | 63% | 33% | 4% | 10.0 s |
| rush | 54% | 4% | 42% | 23.0 s |
| kite 38 | 42% | 58% | 0% | 14.5 s |
| long-kite 49 | 17% | 83% | 0% | 14.4 s |

Ablation on the same seeds: with hero eclipsing removed, shade falls to 63% wins and cover to 42%, while long-kite is unchanged at 17%. So the parked hull is doing causal work, and "I parked my own ship in the camera's way" is currently the winning sentence. Circling is **not** a free picture for them here (33% photographed, mostly because the circle kills cameras, some of which feed frames). The remaining smell is scale: 14–19 units of death-frame credit are banked per fight before decay, against a 24-unit picture. If that ratio feels wrong in flight, the honest next knob is the death-frame fraction, not NEED.

## 2. Different-answer matrix (`brains/complete.mjs`, `measure_matrix.mjs`)

Complete factions are wrappers: the objective brain owns ships in their own gun range or on objective work; the hunted chase owns only far, free ships (Bastion ship near the cargo, Shoal ship towing, and Veil ship within subject reach are never overridden). Bastion objective is the relic haul, Shoal is the newest scrap-weld brain, Veil is vane2 above.

Policies: stock rush/circle/slash/kite, copied 49 u long-kite, plus two objective-aware policies defined in the measure script — attack-the-carrier (nearest pusher / active hauler / current camera pair, at 11 u) and guard-the-thing (station at the objective: block-and-shove point for the cargo, nearest dead cousin, shade point for the vane). Objective-aware bots never target the Bastion cargo itself; stock bots can, and Bastion verdicts in the JSON expose that.

Seeds **20001–20020**, 20 fights/cell, 90 s cap. Primary metric matches the prize-in-a-place check: **player alive and enemy objective not achieved**. Enemy objective is Bastion-took-it-home, Shoal haul delivery > 0, or the vane verdict.

| policy | Bastion | Shoal | Veil |
|---|---:|---:|---:|
| rush | **50%** | 20% | 50% |
| circle | 35% | 20% | 75% |
| slash | 40% | 10% | 70% |
| kite 38 | 40% | 45% | 35% |
| kite 49 | 5% | 5% | 40% |
| attack-the-carrier | 35% | **80%** | 65% |
| guard-the-thing | 45% | 35% | **85%** |

**Answers.** Best policy differs by faction: rush (Bastion, narrowly over guard), attack-the-carrier (Shoal, by 35 points), guard-the-thing (Veil, by 10 over circle). No policy wins everywhere. The most portable is attack-the-carrier (35/80/65; worst cell 35%, never last in a column) — if one habit survives contact with all three, it is *go for the ship doing the job*, which is at least a different habit from backing off. Kite 49 is the clearest universal loser outside Veil (5/5/40).

Caveats that bound the claim: the chase layer's contribution is not isolated (no objective-only control in this matrix); teams and native scenarios differ by faction; and Bastion denial never meant rescue. Per-faction JSON with deaths, clears, timeouts, damage, kills, and verdict counts sits beside the measure script.

## 3. Ten losses (`losses.md`)

Ranked in the side file, most hated first: a wingmate's pod carried off alive; a piece of your own hull worn as a shield; your companion's voice used as a lure; your entry vector learned; your colours flown by the champion; a safe rock grafted lit; a marked quarter with ballast; your previous self's black box under tow; the short way through, re-keyed; your name, shortened with contempt. Each states its fairness condition. The shared rule: a loss the enemy must physically carry into the next fight makes revenge; a loss recorded in a ledger makes a reload.

## Files

- Slow vane: `brains/vane2.mjs`, `measure_vane.mjs`.
- Matrix: `brains/complete.mjs`, `measure_matrix.mjs`, `matrix_bastion.json`, `matrix_shoal.json`, `matrix_veil.json`.
- Losses: `losses.md`.
- Seed blocks used this round and not reused for tuning after evaluation: sector-vane fresh 14001–14024; final vane 15001–15024 (development 13001–13016); matrix 20001–20020.
