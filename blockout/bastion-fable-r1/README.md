# Bastion line kit, Fable round 1 (2026-11-29)

Five pieces in the part language of concept sheet `concepts/r1/p6-bastion-line-kit-1.png` (bone pylons, oxblood panels, dark steel blocks), re-cut for the rulings on #1832: nothing ground-built, pieces float or sit on one of the game's asteroids, the turret's guns lie in the play plane, no walls. Windows are warm, not red. No gold or brass.

| Piece | Concept it draws on | Size (u) | Tris |
|---|---|---|---|
| `turret`: asteroid turret on Asteroid5 (9 u) | turret tower | 11.5 x 9.0 x 10.7 | 7,918 |
| `shield-node`: shield-link emitter on Asteroid3 (7.5 u) | shield emitter | 11.9 x 7.5 x 11.0 with the placeholder beam | 5,594 |
| `cover-slab`: floating cover slab | wall segment | 6.7 x 2.3 x 3.2 | 1,000 |
| `garrison-dock`: hangar pod on Asteroid9 (11 u) | gate | 12.3 x 11.0 x 14.3 | 4,922 |
| `terrain-mine`: spiked ball | spiked mine | 5.7 across the spikes | 1,400 |

## Look at these first

- `sheets/bastion-fable-r1-combined-sheet.png`: concept row, model row, true game size row.
- `sheets/<piece>-vs-concept.png`: the concept crop beside the model, large.
- `sheets/<piece>-sheet.png`: the gate sheet, then game size at camera 25 (flat) and 15 (tilted) beside the Vanguard and the armory blockout in Bastion red. The turret sheet shows three aims from above (0, 120, 235).

## What was built

- **Turret.** An eight-sided keep sunk into the rock: red facets, bone ribs on the edges, dark blocks biting into the rock, a dark oxblood collar (round 2's bright collar is gone). The head sits on the play plane with the barrels at ship height and turns on the `Turret head` empty: bone cheeks, red top block, dark mantlet, twin barrels with oxblood muzzles.
- **Shield-link node.** A ring of six bone blocks on a dark footing, three red claws with bone faces, and a glowing orb at ship height with a ring round it. The claws sit at 60, 180 and 300 degrees so a beam can leave between them. The beam is a flat placeholder part named `Shield beam (placeholder)`.
- **Cover slab.** Three bone pylons and two red panels in a shallow chevron, chamfered top and bottom because it floats. No feet.
- **Garrison dock.** A hangar with an open launch bay at ship height: red side walls, bone pylons at the mouth, a lit lintel, guide lights, a parked ship, a launch tongue, a roof with a bone chevron pointing out of the bay, a control blister, dark clamps into the rock.
- **Terrain mine.** A panelled bone ball with red plates, thirteen red spikes with bone tips on dark collars, hot orange slits and a lit eye on top. The dashed ring is a placeholder 7 u damage radius (top view only).

Each sub-part is its own named empty with one mesh per colour under it, for kitbashing.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r1.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [tag ...] [quick]
python scripts/bastion_fable_sheet.py <out dir> <sheets dir> ../../concepts/r1/p6-bastion-line-kit-1.png
```

`bastion_fable_r1.py` runs on top of `../../shoal-fable-r1/scripts/shoal_fable_r1.py`, which runs on `../../bastion-r1/scripts/`.
