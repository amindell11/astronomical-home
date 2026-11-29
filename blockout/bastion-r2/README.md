# Bastion asteroid turret, massing round 2 (2026-11-28)

The round 1 asteroid turret (`blockout/bastion-r1/`) redone on the owner's notes: Bastion red clay with no brass, the girder braces gone, about half the size, and the gun flat in the play plane.

- The gun head sits on the play plane (barrels at z = 0.1 u) and turns about the camera axis on the `Turret head` pivot empty. Each sheet shows the top view at aims of 0, 120 and 235 degrees.
- The head spans 9 u from counterweight to muzzle (4.5 ship lengths). The mount, an octagonal collar, is sunk into a 9 u asteroid. Whole piece: about 10.4 x 9 u.
- Three rocks under the same head: A is `Asteroid5`, B is `Asteroid3`, C is `Asteroid9`, all scaled to 9 u.
- Colours are the Bastion red-hull station dress (`fd7-dress-colour.json`): red `#7A2734`, oxblood `#561A26`, dark steel `#241F22`, off-white `#EBCB9E`, window `#D7E6FF`. The armory blockout in the game-size frames wears the same clay.

`sheets/turret-rock-{a,b,c}-sheet.png`, `sheets/bastion-r2-combined-sheet.png`, `renders/`, `blend/turret-rock-*.blend`.
`scripts/bastion_r2.py` runs on top of `../bastion-r1/scripts/bastion_blockout.py` (copy both into one folder with `lib_gate2_stations.py`):

```
blender -b --factory-startup --python bastion_r2.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend>
python bastion_r2_sheet.py <out dir> <sheets dir>
```
