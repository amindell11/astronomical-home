# Shoal wreck field, massing round 2 (2026-11-28)

Round 1 (`blockout/shoal-r1/`) read as tidy cargo boxes. This round rebuilds the wrecks so the flat top view reads as torn ship parts.

| Piece | Size (u) | Tris |
|---|---|---|
| `hull-rammed` (primary): a 14 u hull slice (7 ship lengths) driven diagonal end first into a 9 u asteroid | 23.3 x 9.7 x 9.0 | 10,118 |
| `hull-free` (secondary): the same slice drifting free | 17.0 x 7.7 x 7.0 | 4,184 |
| `engine-block`: the 8 u twin-bell engine, now torn off | 9.9 x 7.1 x 3.2 | 1,980 |
| `pod-harpoon`: the 4 u lit work pod with a thick cable and a lit anchor point, harpooned into a hull slice | 17.4 x 13.8 x 7.0 | 4,880 |

- The hull is now a shell of plates round a dark interior. The sides converge toward one end (a bow-ish plan), a keel runs underneath, and one deck plate is missing, so three ribs show from above. Torn teeth line the hole and both deck edges, and a verdigris plate peels up off one side. The fore end is a real diagonal cut (a bisect after the build) with torn plating along the cut line. The aft end is a square cut with two bare ribs and a keel stub.
- Engine: a ragged mounting face, torn stubs, a dangling conduit, and bell B cracked open (bisected), with a shard drifting beside it.
- Pod: the cable is 0.3 u thick (was 0.12), and the harpoon bite carries a lit anchor block.
- Same rules as round 1: Shoal station-dress clay, flat colour, dark wrecks with only the pod lit, a cyan collider-footprint outline in the top view (pod, cable and conduit excluded), game-size frames at camera size 25 and 15 with the Vanguard and the repair station blockout.

`scripts/shoal_r2.py` runs on top of `../shoal-r1/scripts/shoal_r1.py`, `../bastion-r1/scripts/bastion_blockout.py` and `lib_gate2_stations.py` (copy all four into one folder):

```
blender -b --factory-startup --python shoal_r2.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend>
python shoal_r2_sheet.py <out dir> <sheets dir>
```
