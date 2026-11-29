# Shoal wreck field, massing round 1 (2026-11-28)

Step 1 of the Shoal set dressing (#1830): clay massing in the Shoal station-dress palette, no dress pass. The language comes from concepts r1 P1 and P2 (`concepts/r1/`). The hulk landmark and the rest of the six-piece kit come later.

| Piece | Size (u) | Tris |
|---|---|---|
| `hull-free`: an 11 u slice of an old armoured warship (5.5 ship lengths, 16 u with the bare ribs past both cuts) | 15.8 x 6.8 x 5.9 | 3,096 |
| `hull-rammed`: the same section driven cut-first into an 8.5 u asteroid | 20.2 x 9.1 x 8.5 | 9,030 |
| `engine-block`: a twin-bell engine with an armoured housing and torn mounting stubs (4 ship lengths) | 9.1 x 4.9 x 3.1 | 752 |
| `pod-harpoon`: a 4 u lit work pod (2 ship lengths) with a cutting light, cabled to a harpoon in a hull section's deck | 15.8 x 11.9 x 5.9 | 3,764 |

- The wrecks are dead and dark. Only the pod carries lights: amber windows, and a white cutting light ringed by sparks.
- The cyan outline in each top view is the collider footprint: the convex outline of every solid part (rock included), with the pod and its cable left out. Big chunks are solid cover. They drift and spin slowly, so the tumbles show them from any angle.
- Colours are the Shoal station dress (`fd7-dress-colour.json`): rust `#A8714A`, dark rust `#6E4B36`, near-black `#261E1B`, worn orange trim `#E8862A`, pale plate `#D8C29A`, verdigris `#5F7468`, window `#FF9548`. Broad flat colour, no texture.
- The game-size frames show the repair station (gate 2 gimbal blockout, 29 u, same clay) and the Vanguard (2 u) for scale.

`scripts/shoal_r1.py` runs on top of `../bastion-r1/scripts/bastion_blockout.py` and `lib_gate2_stations.py` (copy all three into one folder):

```
blender -b --factory-startup --python shoal_r1.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend>
python shoal_sheet.py <out dir> <sheets dir>
```
