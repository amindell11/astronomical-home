# Round six measurements

G/R/W/H in every death column means gun, rock, wreck and live hull contact. A friendly gun death is already in the gun total. H/min means hits per simulated minute. K/min counts guard kills credited to the pilot. All rates pool flight time across all attempts, including failures. A 26 s result counts the deadline. Hit rates use the complete trial, up to 90 s where available.

## Single-pylon comparison with the corrections

Every arm below has 48 starts. The setting named typical uses 18° settled wander, best10 uses 4°. Neither label establishes a human percentile on this large stationary target. These trials include friendly fire, full player engines, rock-only sight, game collision damage and all-side heals. The 240-health pylon absorbs guard rounds and cannot take friendly damage.

### Original sight prediction on 446201–248

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| typical_old_around | 48 | 48 | 33.2 | 76.3 | 65.1 | 0.0 | 0/0/0/0 | 0/0/0/0 | 0 |
| typical_old_straight | 3 | 3 | 155.1 | 59.6 | 32.3 | 4.1 | 45/0/0/0 | 20/0/0/0 | 1 |
| best10_old_around | 48 | 48 | 29.6 | 82.9 | 71.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | 0 |
| best10_old_straight | 0 | 0 | 156.7 | 42.5 | 25.3 | 3.0 | 48/0/0/0 | 12/0/0/0 | 1 |

### 18° on 447001–048

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| typical_straight_base | 8 | 8 | 149.8 | 61.5 | 30.6 | 4.1 | 40/0/0/0 | 20/0/0/0 | 0 |
| typical_straight_reach | 15 | 15 | 142.8 | 73.6 | 44.6 | 5.5 | 32/1/0/0 | 40/0/0/0 | 1 |
| typical_straight_opposite | 32 | 32 | 115.4 | 80.6 | 53.2 | 5.7 | 15/1/0/0 | 45/0/0/0 | 1 |
| typical_around_base | 48 | 48 | 28.3 | 76.5 | 65.5 | 0.1 | 0/0/0/0 | 1/0/0/0 | 0 |
| typical_around_reach | 47 | 47 | 46.6 | 77.4 | 62.8 | 0.7 | 1/0/0/0 | 5/0/0/0 | 0 |
| typical_around_opposite | 48 | 48 | 31.4 | 76.9 | 66.8 | 0.0 | 0/0/0/0 | 1/0/0/0 | 1 |

### 4° on 447001–048

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| best10_straight_base | 3 | 3 | 155.2 | 42.3 | 25.3 | 2.8 | 45/0/0/0 | 11/0/0/0 | 0 |
| best10_straight_reach | 16 | 16 | 136.4 | 57.4 | 40.9 | 3.3 | 30/2/0/0 | 23/0/0/0 | 0 |
| best10_straight_opposite | 24 | 24 | 131.2 | 63.1 | 47.8 | 3.3 | 23/1/0/0 | 25/0/0/0 | 1 |
| best10_around_base | 48 | 48 | 23.6 | 82.3 | 71.4 | 0.0 | 0/0/0/0 | 0/0/0/0 | 0 |
| best10_around_reach | 48 | 48 | 34.7 | 84.0 | 69.3 | 0.3 | 0/0/0/0 | 2/0/0/0 | 0 |
| best10_around_opposite | 48 | 48 | 26.8 | 82.8 | 71.8 | 0.0 | 0/0/0/0 | 0/0/0/0 | 0 |

The 1.7 s comparison uses the same starts within each pilot profile. Each number after the arm is the difference against ordinary coverage on that map. Intervals use 10,000 paired map resamples. Sector size means the largest gap between adjacent guard centers seen from the pylon, weighted by time with the pilot within 18 units.

| Arm | Exit points | Damage | Sector ° | Rear at crossing | Ever rear | Front pushes | Plans |
|---|---:|---:|---:|---:|---:|---:|---:|
| typical_straight_base | 0.00 [0.00, 0.00] | 0.00 [0.00, 0.00] | 306.3 | — | 0 | 2212 | 7316 |
| typical_straight_reach | 14.58 [-2.08, 31.25] | -6.96 [-17.71, 3.84] | 285.3 | — | 2 | 3129 | 9649 |
| typical_straight_opposite | 50.00 [33.33, 64.58] | -34.34 [-47.38, -20.75] | 277.2 | — | 22 | 2996 | 9284 |
| typical_around_base | 0.00 [0.00, 0.00] | 0.00 [0.00, 0.00] | 286.0 | 0 | 18 | 4059 | 9503 |
| typical_around_reach | -2.08 [-6.25, 0.00] | 18.24 [7.50, 29.26] | 262.2 | 3 | 42 | 3387 | 9883 |
| typical_around_opposite | 0.00 [0.00, 0.00] | 3.09 [-6.49, 13.41] | 257.8 | 6 | 31 | 1982 | 9363 |
| best10_straight_base | 0.00 [0.00, 0.00] | 0.00 [0.00, 0.00] | 309.1 | — | 0 | 1449 | 6241 |
| best10_straight_reach | 27.08 [12.50, 41.67] | -18.77 [-29.42, -8.67] | 268.0 | — | 9 | 3171 | 9938 |
| best10_straight_opposite | 43.75 [29.17, 58.33] | -24.03 [-33.66, -15.09] | 253.6 | — | 29 | 2328 | 9729 |
| best10_around_base | 0.00 [0.00, 0.00] | 0.00 [0.00, 0.00] | 286.5 | 0 | 23 | 3824 | 8494 |
| best10_around_reach | 0.00 [0.00, 0.00] | 11.13 [1.75, 20.33] | 273.3 | 0 | 38 | 3380 | 8888 |
| best10_around_opposite | 0.00 [0.00, 0.00] | 3.22 [-2.82, 8.84] | 261.4 | 0 | 25 | 1420 | 8477 |

## Earlier comparisons

The remaining tables predate the friendly-fire and transparent-pylon corrections. They describe their recorded sandbox configurations. Compare the corrected pylon rows above when making a decision about the game.

### Outer hatch on 445801–848

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| typical_stare | 42 | 42 | 69.9 | 26.1 | 12.2 | 1.2 | 5/1/0/0 | 13/0/0/0 | — |
| typical_around | 48 | 48 | 35.4 | 42.7 | 20.5 | 1.0 | 0/0/0/0 | 7/0/0/0 | — |
| typical_fight | 12 | 48 | 56.4 | 24.6 | 4.7 | 3.0 | 0/0/0/0 | 95/1/0/0 | — |
| typical_wrong | 31 | 37 | 4.9 | 8.0 | 4.1 | 0.5 | 0/0/0/0 | 13/0/0/0 | — |
| typical_pick | 26 | 48 | 56.3 | 31.1 | 7.4 | 3.0 | 0/0/0/0 | 60/1/0/0 | — |
| typical_straight | 48 | 48 | 45.7 | 55.7 | 19.5 | 4.5 | 0/0/0/0 | 33/0/0/0 | — |
| typical_still | 16 | 33 | 116.3 | 16.1 | 5.7 | 1.3 | 15/0/0/0 | 26/0/0/0 | — |
| typical_now | 17 | 43 | 101.9 | 25.0 | 5.6 | 3.3 | 2/1/0/0 | 85/0/0/0 | — |
| typical_strict | 40 | 40 | 77.5 | 20.2 | 11.7 | 0.4 | 7/1/0/0 | 4/0/0/0 | — |
| typical_noPrice | 15 | 15 | 137.5 | 12.3 | 5.1 | 1.1 | 32/1/0/0 | 12/0/0/0 | — |
| typical_wrongPrice | 16 | 16 | 137.0 | 12.2 | 5.0 | 1.1 | 31/1/0/0 | 12/0/0/0 | — |
| typical_back | 48 | 48 | 59.2 | 32.5 | 14.1 | 1.3 | 0/0/0/0 | 13/0/0/0 | — |
| best10_stare | 45 | 45 | 57.2 | 24.9 | 17.5 | 0.5 | 3/0/0/0 | 4/0/0/0 | — |
| best10_around | 48 | 48 | 14.9 | 42.2 | 26.3 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_fight | 30 | 48 | 30.6 | 46.3 | 7.9 | 7.3 | 0/0/0/0 | 137/0/0/0 | — |
| best10_wrong | 36 | 37 | 5.0 | 7.8 | 4.6 | 0.5 | 0/0/0/0 | 13/0/0/0 | — |
| best10_pick | 47 | 48 | 34.1 | 49.7 | 13.1 | 5.7 | 0/0/0/0 | 63/0/0/0 | — |
| best10_straight | 48 | 48 | 30.7 | 68.9 | 26.4 | 4.8 | 0/0/0/0 | 26/0/0/0 | — |
| best10_still | 39 | 41 | 88.7 | 16.9 | 11.4 | 0.5 | 7/0/0/0 | 6/0/0/0 | — |
| best10_now | 47 | 48 | 53.4 | 50.6 | 15.0 | 6.7 | 0/0/0/0 | 70/0/0/0 | — |
| best10_strict | 45 | 45 | 61.2 | 19.9 | 16.7 | 0.0 | 3/0/0/0 | 0/0/0/0 | — |
| best10_noPrice | 15 | 15 | 132.7 | 10.6 | 5.7 | 0.9 | 33/0/0/0 | 8/0/0/0 | — |
| best10_wrongPrice | 15 | 15 | 133.3 | 10.4 | 5.7 | 0.9 | 33/0/0/0 | 8/0/0/0 | — |
| best10_back | 48 | 48 | 38.8 | 25.3 | 17.3 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |

### Provisional pylon on 446201–248

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| typical_stare | 2 | 3 | 156.5 | 2.7 | 2.2 | 0.0 | 45/0/0/0 | 0/0/0/0 | — |
| typical_old_stare | 0 | 0 | 160.2 | 0.0 | 0.0 | 0.0 | 48/0/0/0 | 0/0/0/0 | — |
| typical_around | 48 | 48 | 25.6 | 75.8 | 64.8 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |
| typical_old_around | 48 | 48 | 35.6 | 76.1 | 64.7 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |
| typical_straight | 4 | 4 | 154.8 | 59.8 | 32.2 | 4.0 | 44/0/0/0 | 19/0/0/0 | — |
| typical_old_straight | 2 | 2 | 155.6 | 59.1 | 31.4 | 3.9 | 45/1/0/0 | 18/0/0/0 | — |
| typical_fight | 9 | 48 | 50.4 | 37.3 | 17.1 | 2.8 | 0/0/0/0 | 79/0/0/0 | — |
| typical_old_fight | 4 | 48 | 80.8 | 36.2 | 14.8 | 3.3 | 0/0/0/0 | 107/1/0/0 | — |
| typical_noGuard | 48 | 48 | 3.1 | 68.9 | 68.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| typical_wrong | 3 | 7 | 0.0 | 1.5 | 1.1 | 0.1 | 0/0/0/0 | 4/0/0/0 | — |
| best10_stare | 3 | 4 | 157.6 | 5.0 | 4.3 | 0.1 | 44/0/0/0 | 2/0/0/0 | — |
| best10_old_stare | 1 | 1 | 159.2 | 1.3 | 0.9 | 0.0 | 47/0/0/0 | 0/0/0/0 | — |
| best10_around | 48 | 48 | 26.2 | 83.0 | 72.2 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_old_around | 48 | 48 | 38.9 | 82.3 | 71.2 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |
| best10_straight | 1 | 1 | 155.0 | 41.3 | 21.3 | 2.8 | 47/0/0/0 | 11/0/0/0 | — |
| best10_old_straight | 1 | 1 | 154.4 | 42.1 | 26.1 | 2.4 | 47/0/0/0 | 9/0/0/0 | — |
| best10_fight | 27 | 48 | 38.4 | 58.2 | 22.8 | 7.0 | 0/0/0/0 | 147/1/0/0 | — |
| best10_old_fight | 25 | 48 | 53.2 | 58.9 | 22.4 | 7.6 | 0/0/0/0 | 164/0/0/0 | — |
| best10_noGuard | 48 | 48 | 6.6 | 76.9 | 76.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_wrong | 5 | 7 | 0.0 | 1.4 | 1.1 | 0.0 | 0/0/0/0 | 3/0/0/0 | — |

### Provisional sight and contact controls on 446201–248

| Arm | Out at 26 s | Out at 90 s | Damage | All H/min | Target H/min | K/min | Pilot deaths | Guard deaths | Of which friendly |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| typical_around_actual | 48 | 48 | 25.6 | 75.8 | 64.8 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |
| typical_around_alone | 48 | 48 | 3.1 | 68.9 | 68.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| typical_around_silent | 48 | 48 | 6.0 | 75.8 | 64.8 | 0.1 | 0/0/0/0 | 1/0/0/0 | — |
| typical_around_noWreck | 48 | 48 | 37.8 | 76.7 | 66.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| typical_straight_actual | 4 | 4 | 154.8 | 59.8 | 32.2 | 4.0 | 44/0/0/0 | 19/0/0/0 | — |
| typical_straight_alone | 48 | 48 | 1.7 | 68.1 | 68.1 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| typical_straight_silent | 48 | 48 | 2.0 | 62.0 | 48.3 | 1.9 | 0/0/0/0 | 19/0/0/0 | — |
| typical_straight_noWreck | 0 | 0 | 159.1 | 105.7 | 56.7 | 5.8 | 48/0/0/0 | 20/0/0/0 | — |
| typical_stare_actual | 2 | 3 | 156.5 | 2.7 | 2.2 | 0.0 | 45/0/0/0 | 0/0/0/0 | — |
| typical_stare_alone | 0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| typical_stare_silent | 3 | 16 | 0.5 | 3.1 | 2.6 | 0.0 | 0/0/0/0 | 2/0/0/0 | — |
| typical_stare_noWreck | 2 | 2 | 157.4 | 101.4 | 42.3 | 8.0 | 46/0/0/0 | 34/0/0/0 | — |
| best10_around_actual | 48 | 48 | 26.2 | 83.0 | 72.2 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_around_alone | 48 | 48 | 6.6 | 76.9 | 76.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_around_silent | 48 | 48 | 5.4 | 83.0 | 72.2 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_around_noWreck | 48 | 48 | 46.3 | 84.9 | 73.9 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_straight_actual | 1 | 1 | 155.0 | 41.3 | 21.3 | 2.8 | 47/0/0/0 | 11/0/0/0 | — |
| best10_straight_alone | 48 | 48 | 1.4 | 61.7 | 61.7 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_straight_silent | 46 | 48 | 2.1 | 51.6 | 43.3 | 1.3 | 0/0/0/0 | 14/0/0/0 | — |
| best10_straight_noWreck | 1 | 1 | 158.6 | 125.7 | 90.8 | 5.7 | 46/1/0/0 | 19/0/0/0 | — |
| best10_stare_actual | 3 | 4 | 157.6 | 5.0 | 4.3 | 0.1 | 44/0/0/0 | 2/0/0/0 | — |
| best10_stare_alone | 0 | 0 | 0.0 | 0.0 | 0.0 | 0.0 | 0/0/0/0 | 0/0/0/0 | — |
| best10_stare_silent | 5 | 10 | 0.6 | 1.8 | 1.6 | 0.0 | 0/0/0/0 | 3/0/0/0 | — |
| best10_stare_noWreck | 2 | 2 | 159.1 | 120.8 | 69.9 | 8.6 | 46/0/0/0 | 35/0/0/0 | — |

### Shared skies on 445001–048

All meetings count damage between distinct armed crews. The gun column requires an actual shot hit between Shoal and Veil. All 48 runs in a row last 180 seconds. Weapon counts include rail discharges.

| Arm | Any | S–V | S–V gun | B–S | B–V | Hit after 90 s | Veil shots | B deaths | S deaths | V deaths |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| oldSky wanted | 47 | 47 | 47 | 5 | 1 | 1 | 2273 | 6/2/0/2 | 65/8/17/13 | 125/1/10/11 |
| oldSky empty | 8 | 5 | 5 | 4 | 0 | 1 | 120 | 1/4/0/4 | 5/0/2/1 | 11/0/0/1 |
| oldSky unwanted | 8 | 5 | 5 | 3 | 0 | 1 | 118 | 1/4/0/3 | 3/0/3/1 | 10/0/0/1 |
| allSky wanted | 46 | 45 | 45 | 12 | 0 | 2 | 1700 | 8/3/0/0 | 51/12/20/14 | 135/1/2/11 |
| allSky empty | 5 | 4 | 4 | 1 | 0 | 1 | 100 | 1/1/0/2 | 2/0/4/0 | 8/0/0/0 |
| allSky unwanted | 5 | 4 | 4 | 1 | 0 | 1 | 126 | 1/1/0/2 | 2/0/4/0 | 8/0/0/0 |
| legacyGameSky wanted | 46 | 46 | 46 | 1 | 2 | 0 | 3424 | 0/10/0/0 | 76/15/0/0 | 145/0/0/0 |
| legacyGameSky empty | 6 | 5 | 5 | 2 | 0 | 1 | 164 | 1/13/0/0 | 5/1/0/0 | 10/0/0/0 |
| legacyGameSky unwanted | 6 | 5 | 5 | 2 | 0 | 1 | 141 | 1/12/0/0 | 4/1/0/0 | 9/0/0/0 |
| gameSky wanted | 47 | 46 | 46 | 4 | 0 | 1 | 2180 | 8/6/0/0 | 37/13/0/0 | 149/1/0/0 |
| gameSky empty | 2 | 1 | 1 | 1 | 0 | 1 | 70 | 1/5/0/0 | 0/1/0/0 | 2/0/0/0 |
| gameSky unwanted | 2 | 1 | 1 | 1 | 0 | 1 | 64 | 1/6/0/0 | 0/1/0/0 | 2/0/0/0 |

### Four guards facing four Shoal

All launches occurred without a player. The first two blocks use 445101–148. Lifetime uses 445301–348. Transfer uses 445601–648. Every row covers 48 maps and 60 seconds. Living shade is the additional whole-deck seconds supplied by live guards. The screen measure is the integrated weighted hostile gun rays intercepted by the guards, which also depends on enemy aim.

| Arm | Shade | Living shade | Screen | Ship s | Near s | Repeat deaths | Killer known | Gun scored | Shot at post | B deaths | S deaths |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| wallOld old | 3.45 | 2.56 | 12.38 | 34.32 | 27.32 | 0.94 | 54 | 43 | 137 | 183/0/1/4 | 34/0/0/5 |
| wallOld single | 4.00 | 3.16 | 16.12 | 38.79 | 34.28 | 0.90 | 183 | 67 | 138 | 184/0/0/4 | 32/0/0/13 |
| wallOld all | 2.62 | 1.89 | 14.44 | 26.00 | 25.19 | 0.81 | 190 | 181 | 176 | 191/0/0/1 | 39/0/0/2 |
| wallGame old | 3.43 | 2.67 | 15.21 | 34.74 | 30.10 | 1.04 | 57 | 52 | 148 | 192/0/0/0 | 41/0/0/0 |
| wallGame single | 3.61 | 2.69 | 17.03 | 38.82 | 32.65 | 0.77 | 192 | 77 | 135 | 192/0/0/0 | 34/0/0/0 |
| wallGame all | 2.61 | 1.85 | 14.83 | 26.65 | 25.50 | 0.88 | 191 | 176 | 173 | 192/0/0/0 | 47/0/0/0 |
| lifetime all | 2.60 | 1.83 | 15.71 | 26.21 | 25.15 | 1.04 | 191 | 178 | 173 | 192/0/0/0 | 50/0/0/0 |
| lifetime priced | 2.72 | 1.94 | 12.07 | 27.60 | 24.48 | 0.77 | 191 | 167 | 141 | 192/0/0/0 | 44/0/0/0 |
| lifetime plain | 2.54 | 1.80 | 14.37 | 25.22 | 24.59 | 1.23 | 192 | 181 | 178 | 192/0/0/0 | 47/0/0/0 |
| lifetime today | 1.85 | 1.29 | 3.58 | 35.81 | 8.45 | 0.00 | 185 | 0 | 27 | 185/7/0/0 | 100/0/0/0 |
| transfer usual | 2.52 | 1.77 | 15.57 | 26.17 | 25.49 | 1.15 | 192 | 184 | 180 | 192/0/0/0 | 47/0/0/0 |
| transfer priced | 2.69 | 1.98 | 13.35 | 27.98 | 24.75 | 0.69 | 191 | 151 | 140 | 192/0/0/0 | 37/0/0/0 |
| transfer reserve | 2.72 | 2.00 | 12.66 | 28.47 | 24.33 | 0.71 | 190 | 154 | 135 | 191/1/0/0 | 36/0/0/0 |
| transfer look | 2.91 | 2.19 | 12.17 | 29.76 | 25.24 | 0.52 | 191 | 146 | 127 | 191/0/0/0 | 48/0/0/0 |
| transfer fullLook | 2.63 | 1.88 | 11.88 | 26.86 | 23.43 | 0.88 | 189 | 157 | 144 | 192/0/0/0 | 38/0/0/0 |
| transfer wrongLook | 2.52 | 1.75 | 15.17 | 25.42 | 24.78 | 1.19 | 192 | 183 | 181 | 192/0/0/0 | 45/0/0/0 |

### Pilot points without firing on 445501–548

Zero pilot hits and kills per minute. First and second refer to the order of the two ends. Both hatches on the aimed end must be uncovered for half a second. Return requires one guard to reclaim its former sample after a full gap. The projectile check is a possible individual muzzle shot during that gap. A dash marks an untested comparison.

| Arm | First | Second | Either | Both | Return | Both back | Shot | Shot at both | Damage | Pilot deaths | Guard deaths |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| usual | 1 | 4 | 5 | 0 | 0 | 0 | 5 | 0 | 52.2 | 0/0/0/0 | 0/0/0/0 |
| priced | 3 | 16 | 17 | 2 | 9 | 0 | 15 | 0 | 29.5 | 0/0/0/0 | 0/0/0/0 |
| backwards | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 38.5 | 0/0/0/0 | 0/0/0/0 |
| wrongCost | 1 | 4 | 5 | 0 | 0 | 0 | 5 | 0 | 52.2 | 0/0/0/0 | 0/0/0/0 |
| reserve | 5 | 19 | 23 | 1 | 11 | 1 | — | — | 30.3 | 0/0/0/0 | 0/0/0/0 |
| look | 1 | 7 | 8 | 0 | 4 | 0 | — | — | 42.8 | 0/0/0/0 | 0/0/0/0 |
| fullLook | 1 | 5 | 5 | 1 | 3 | 0 | 5 | 1 | 42.1 | 0/0/0/0 | 0/0/0/0 |
| wrongLook | 1 | 4 | 5 | 0 | 0 | 0 | — | — | 52.2 | 0/0/0/0 | 0/0/0/0 |
| always | 22 | 0 | 22 | 0 | 11 | 0 | — | — | 30.9 | 0/0/0/0 | 0/0/0/0 |
| away | 0 | 0 | 0 | 0 | 0 | 0 | — | — | 0.0 | 0/0/0/0 | 0/0/0/0 |
| mirrorUsual | 1 | 4 | 4 | 1 | 2 | 0 | — | — | 52.1 | 0/0/0/0 | 0/0/0/0 |
| mirrorPrice | 0 | 21 | 21 | 0 | 10 | 0 | 21 | 0 | 35.4 | 0/0/0/0 | 0/0/0/0 |
| cleanUsual | 2 | 6 | 8 | 0 | 3 | 0 | — | — | 56.0 | 0/0/0/0 | 0/0/0/0 |
| cleanPrice | 0 | 17 | 17 | 0 | 12 | 0 | 17 | 0 | 42.3 | 0/0/0/0 | 0/0/0/0 |
| mutePrice | 3 | 16 | 17 | 2 | 9 | 0 | — | — | 0.0 | 0/0/0/0 | 0/0/0/0 |
| longUsual | 1 | 11 | 11 | 1 | 4 | 0 | 10 | 0 | 103.9 | 10/0/0/0 | 0/0/0/0 |
| longPrice | 22 | 38 | 42 | 18 | 16 | 1 | 39 | 16 | 53.4 | 0/0/0/0 | 0/0/0/0 |
| longWrong | 0 | 12 | 12 | 0 | 4 | 0 | 10 | 0 | 30.2 | 0/0/0/0 | 0/0/0/0 |

### Independent launcher on 445901–948

Shots and kills by the pilot were zero. The launcher threw the light hull on a diagonal except in heavy rows. All 48 attempts count. Clean requires an unchanged free trajectory until the whole hull clears the deck, within 1.2 units at crossing, while the pilot lives.

| Arm | Clean | Through with contact allowed | Damage | Pilot deaths | Guard deaths |
|---|---:|---:|---:|---:|---:|
| relaySoft look | 25 | 32 | 50.0 | 0/0/0/0 | 0/0/0/0 |
| relaySoft other | 26 | 31 | 53.8 | 0/0/0/0 | 0/0/0/0 |
| relaySoft away | 10 | 13 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relaySoft stop | 28 | 30 | 39.6 | 0/0/0/0 | 0/0/0/0 |
| relaySoft early | 10 | 12 | 26.0 | 0/0/0/0 | 0/0/0/0 |
| relaySoft old | 1 | 6 | 86.3 | 2/0/0/0 | 0/0/0/0 |
| relaySoft oldOther | 11 | 15 | 87.5 | 7/0/0/0 | 0/0/0/0 |
| relaySoft wrong | 10 | 13 | 4.7 | 0/0/0/0 | 0/0/0/0 |
| relaySoft wrongOther | 10 | 13 | 4.1 | 0/0/0/0 | 0/0/0/0 |
| relaySoft fixed | 27 | 30 | 56.0 | 1/0/0/0 | 0/0/0/0 |
| relaySoft unopposed | 48 | 48 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relaySoft heavy | 3 | 7 | 44.4 | 0/0/0/0 | 0/0/0/0 |
| relaySoft heavyAway | 2 | 4 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relaySoft heavyOther | 7 | 15 | 43.3 | 0/0/0/0 | 0/0/0/0 |
| relayRock look | 25 | 32 | 50.0 | 0/0/0/0 | 0/0/0/0 |
| relayRock other | 26 | 31 | 53.8 | 0/0/0/0 | 0/0/0/0 |
| relayRock away | 10 | 13 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relayRock stop | 28 | 30 | 39.6 | 0/0/0/0 | 0/0/0/0 |
| relayRock early | 10 | 12 | 26.0 | 0/0/0/0 | 0/0/0/0 |
| relayRock old | 1 | 6 | 86.3 | 2/0/0/0 | 0/0/0/0 |
| relayRock oldOther | 11 | 15 | 87.5 | 7/0/0/0 | 0/0/0/0 |
| relayRock wrong | 10 | 13 | 4.7 | 0/0/0/0 | 0/0/0/0 |
| relayRock wrongOther | 10 | 13 | 4.1 | 0/0/0/0 | 0/0/0/0 |
| relayRock fixed | 27 | 30 | 56.0 | 1/0/0/0 | 0/0/0/0 |
| relayRock unopposed | 48 | 48 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relayRock heavy | 3 | 7 | 44.4 | 0/0/0/0 | 0/0/0/0 |
| relayRock heavyAway | 2 | 4 | 0.0 | 0/0/0/0 | 0/0/0/0 |
| relayRock heavyOther | 7 | 15 | 43.3 | 0/0/0/0 | 0/0/0/0 |

### Inside the wall on 446101–148

The pilot never fires. All hit and kill rates are zero. The two-second pause starts behind the line, except atRest which starts at the deck. The coasting controls cut thrust immediately after the first crossing. Removed guards are excluded from death counts.

| Arm | In | Out | Reclosed | Guard at turn | Lost in | Lost holding | Lost out | Pilot deaths | Guard deaths |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| returnLeg end_live | 48 | 48 | 6 | 14 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_coast | 48 | 48 | 1 | 13 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_removed | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_mute | 48 | 48 | 6 | 14 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_drift | 48 | 48 | 1 | 13 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_gone | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_unpriced | 48 | 48 | 0 | 7 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg end_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_live | 48 | 48 | 2 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_coast | 48 | 48 | 2 | 42 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_removed | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_mute | 48 | 48 | 2 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_drift | 48 | 48 | 2 | 42 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_gone | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| returnLeg mid_unpriced | 46 | 46 | 4 | 46 | 2 | 0 | 0 | 2/0/0/0 | 0/0/0/0 |
| returnLeg mid_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking end_live | 46 | 46 | 4 | 26 | 2 | 0 | 0 | 2/0/0/0 | 0/0/0/0 |
| braking end_coast | 46 | 46 | 3 | 26 | 2 | 0 | 0 | 2/0/0/0 | 0/0/0/0 |
| braking end_removed | 46 | 46 | 0 | 0 | 2 | 0 | 0 | 2/0/0/0 | 0/0/0/0 |
| braking end_mute | 48 | 48 | 4 | 27 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking end_drift | 48 | 48 | 3 | 28 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking end_gone | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking end_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking end_unpriced | 44 | 44 | 1 | 11 | 4 | 0 | 0 | 4/0/0/0 | 0/0/0/0 |
| braking end_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking mid_live | 17 | 17 | 1 | 16 | 31 | 0 | 0 | 31/0/0/0 | 0/0/0/0 |
| braking mid_coast | 18 | 17 | 0 | 16 | 30 | 0 | 1 | 31/0/0/0 | 0/0/0/0 |
| braking mid_removed | 18 | 18 | 0 | 0 | 30 | 0 | 0 | 30/0/0/0 | 0/0/0/0 |
| braking mid_mute | 44 | 44 | 3 | 38 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking mid_drift | 44 | 44 | 0 | 38 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking mid_gone | 44 | 44 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking mid_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| braking mid_unpriced | 9 | 9 | 0 | 8 | 39 | 0 | 0 | 39/0/0/0 | 0/0/0/0 |
| braking mid_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_live | 48 | 48 | 0 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_coast | 48 | 48 | 0 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_removed | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_mute | 48 | 48 | 0 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_drift | 48 | 48 | 0 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_gone | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_unpriced | 48 | 48 | 0 | 48 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest end_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_live | 48 | 48 | 0 | 21 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_coast | 48 | 48 | 0 | 2 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_removed | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_mute | 48 | 48 | 0 | 21 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_drift | 48 | 48 | 0 | 2 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_gone | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_empty | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_unpriced | 48 | 48 | 0 | 21 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |
| atRest mid_bare | 48 | 48 | 0 | 0 | 0 | 0 | 0 | 0/0/0/0 | 0/0/0/0 |

### Matching earlier Trawl flights

Exactly 64 maps per row. Stay uses 438301–364. Hit uses 438501–564. Old denotes the original bump law. Game denotes soft wrecks and rock denotes a damaging wreck. Hit counts by cause refer to the pilot receiving damage. Target hits cause no ship damage in this earlier experiment.

| Arm | Out | Damage | H/min | K/min | Pilot hits G/R/W/H | Pilot deaths | Guard deaths |
|---|---:|---:|---:|---:|---:|---:|---:|
| stay_plug_old | 21 | 141.4 | 0.0 | 0.0 | 905/1/45/284 | 40/0/0/3 | 0/0/0/0 |
| stay_loose_old | 11 | 149.9 | 0.0 | 0.0 | 924/0/0/303 | 46/0/0/7 | 0/0/0/0 |
| stay_fake_old | 0 | 156.1 | 0.0 | 0.0 | 752/0/77/260 | 57/0/0/7 | 0/0/0/0 |
| stay_straight_old | 0 | 155.0 | 0.0 | 0.0 | 708/0/66/276 | 60/0/0/4 | 0/0/0/0 |
| stay_reverse_old | 59 | 55.8 | 0.0 | 0.0 | 300/9/52/263 | 0/0/0/0 | 0/0/0/0 |
| stay_reverseStraight_old | 64 | 39.3 | 0.0 | 0.0 | 291/6/21/203 | 0/0/0/0 | 0/0/0/0 |
| hit_plug_old | 47 | 102.8 | 19.6 | 0.0 | 468/1/27/189 | 13/0/0/4 | 0/0/0/0 |
| hit_loose_old | 20 | 138.9 | 14.6 | 0.0 | 803/0/0/299 | 36/0/0/8 | 0/0/0/0 |
| hit_sham_old | 4 | 153.8 | 10.1 | 0.0 | 724/0/89/217 | 50/0/2/8 | 0/0/0/0 |
| hit_straight_old | 7 | 152.4 | 14.5 | 0.0 | 615/0/76/277 | 49/0/1/7 | 0/0/0/0 |
| hit_turn_old | 31 | 118.3 | 11.0 | 0.0 | 835/0/122/248 | 28/0/0/5 | 0/0/0/0 |
| hit_corner_old | 47 | 97.9 | 11.4 | 0.0 | 1091/0/4/228 | 15/0/0/2 | 0/0/0/0 |
| hit_around_old | 50 | 79.0 | 13.9 | 0.0 | 831/0/1/176 | 13/0/0/1 | 0/0/0/0 |
| hit_noFetch_old | 23 | 136.4 | 21.2 | 0.0 | 725/0/8/197 | 32/0/0/9 | 0/0/0/0 |
| hit_hold_old | 45 | 72.1 | 20.9 | 0.0 | 595/1/10/65 | 16/0/0/3 | 0/0/0/0 |
| stay_plug_game | 38 | 114.9 | 0.0 | 0.0 | 1134/1/0/0 | 26/0/0/0 | 0/0/0/0 |
| stay_loose_game | 24 | 130.5 | 0.0 | 0.0 | 1270/0/0/0 | 40/0/0/0 | 0/0/0/0 |
| stay_fake_game | 1 | 156.0 | 0.0 | 0.0 | 1183/0/0/0 | 63/0/0/0 | 0/0/0/0 |
| stay_straight_game | 1 | 154.5 | 0.0 | 0.0 | 1169/0/0/0 | 63/0/0/0 | 0/0/0/0 |
| stay_reverse_game | 59 | 34.0 | 0.0 | 0.0 | 300/9/0/0 | 0/0/0/0 | 0/0/0/0 |
| stay_reverseStraight_game | 64 | 28.8 | 0.0 | 0.0 | 291/6/0/0 | 0/0/0/0 | 0/0/0/0 |
| hit_plug_game | 55 | 58.6 | 18.5 | 0.0 | 593/1/0/0 | 9/0/0/0 | 0/0/0/0 |
| hit_loose_game | 34 | 115.0 | 14.0 | 0.0 | 1180/0/0/0 | 30/0/0/0 | 0/0/0/0 |
| hit_sham_game | 24 | 137.3 | 14.1 | 0.0 | 1161/0/0/0 | 40/0/0/0 | 0/0/0/0 |
| hit_straight_game | 22 | 135.1 | 16.2 | 0.0 | 1068/0/0/0 | 42/0/0/0 | 0/0/0/0 |
| hit_turn_game | 40 | 101.0 | 10.7 | 0.0 | 989/0/0/0 | 23/0/0/0 | 0/0/0/0 |
| hit_corner_game | 52 | 84.6 | 11.1 | 0.0 | 1155/1/0/0 | 11/1/0/0 | 0/0/0/0 |
| hit_around_game | 56 | 63.4 | 13.4 | 0.0 | 909/0/0/0 | 8/0/0/0 | 0/0/0/0 |
| hit_noFetch_game | 35 | 115.2 | 20.0 | 0.0 | 980/0/0/0 | 29/0/0/0 | 0/0/0/0 |
| hit_hold_game | 46 | 65.8 | 20.4 | 0.0 | 607/1/0/0 | 18/0/0/0 | 0/0/0/0 |
| stay_plug_rock | 36 | 119.1 | 0.0 | 0.0 | 1089/1/44/0 | 28/0/0/0 | 0/0/0/0 |
| stay_loose_rock | 24 | 130.5 | 0.0 | 0.0 | 1270/0/0/0 | 40/0/0/0 | 0/0/0/0 |
| stay_fake_rock | 0 | 155.5 | 0.0 | 0.0 | 907/0/77/0 | 64/0/0/0 | 0/0/0/0 |
| stay_straight_rock | 0 | 156.2 | 0.0 | 0.0 | 900/0/66/0 | 64/0/0/0 | 0/0/0/0 |
| stay_reverse_rock | 59 | 40.4 | 0.0 | 0.0 | 300/9/43/0 | 0/0/0/0 | 0/0/0/0 |
| stay_reverseStraight_rock | 64 | 30.5 | 0.0 | 0.0 | 291/6/16/0 | 0/0/0/0 | 0/0/0/0 |
| hit_plug_rock | 55 | 63.3 | 18.9 | 0.0 | 565/1/28/0 | 9/0/0/0 | 0/0/0/0 |
| hit_loose_rock | 34 | 115.0 | 14.0 | 0.0 | 1180/0/0/0 | 30/0/0/0 | 0/0/0/0 |
| hit_sham_rock | 10 | 151.3 | 11.8 | 0.0 | 927/0/92/0 | 51/0/3/0 | 0/0/0/0 |
| hit_straight_rock | 10 | 149.5 | 14.9 | 0.0 | 813/0/81/0 | 50/0/4/0 | 0/0/0/0 |
| hit_turn_rock | 35 | 115.4 | 10.7 | 0.0 | 932/0/110/0 | 27/0/1/0 | 0/0/0/0 |
| hit_corner_rock | 52 | 84.5 | 11.2 | 0.0 | 1152/1/2/0 | 11/1/0/0 | 0/0/0/0 |
| hit_around_rock | 56 | 63.4 | 13.4 | 0.0 | 909/0/1/0 | 8/0/0/0 | 0/0/0/0 |
| hit_noFetch_rock | 34 | 116.6 | 20.6 | 0.0 | 963/0/8/0 | 30/0/0/0 | 0/0/0/0 |
| hit_hold_rock | 46 | 66.7 | 20.5 | 0.0 | 602/1/9/0 | 18/0/0/0 | 0/0/0/0 |

