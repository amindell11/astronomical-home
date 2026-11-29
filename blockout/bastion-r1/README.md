# Bastion line pilot, massing round 1 (2026-11-28)

Step 1 of the Bastion set-dressing pilot (#1832): clay massing with lights, no faction dress. The pieces come from the P5 and P6 concepts in `concepts/r1/`, rebuilt to read as floating or mounted on asteroids rather than standing on the ground (the owner's ruling of 2026-11-28).

| Piece | Size (u) | Ship lengths | Tris |
|---|---|---|---|
| `wall-asteroid`: 8 u span bridged between two asteroids, pylons clamped into the rock | 21.7 x 7.1 x 6.8 | 10.9 with the rocks | 11,908 |
| `wall-deck`: the same span on a floating deck with stubby thruster struts | 11.2 x 3.6 x 5.8 | 5.6 | 2,316 |
| `wall-gate`, `wall-gate-open`: two gate towers, a 6 u doorway and a two-leaf door that slides into the towers | 15.8 x 3.8 x 6.6 | 7.9 | 3,192 |
| `turret-asteroid`: armoured keep with a twin-gun head, sunk into a 19 u asteroid and braced with girders | 21.8 x 19.0 x 26.3 | 10.9 | 7,642 |
| `turret-platform`: the same keep on a 19 u octagonal floating platform | 20.9 x 19.0 x 15.1 | 10.4 | 2,288 |
| `terrain-mine`: a 3.8 u asteroid chunk driven through with Bastion spikes; dashed ring is a placeholder 7 u damage radius | 6.9 x 6.5 x 4.6 | 3.4 | 3,908 |

Ship length is the Vanguard's 2 u. The armory in the game-size frames is the gate 2 drum blockout at 29 u, the footprint of the stations in the game.

## Files

- `sheets/<piece>-sheet.png`: top (what the game camera sees when the piece lies flat), tilted, reverse, edge-on, side and three tumbles; below them two true game-size 1280x720 frames, camera size 25 with the piece flat and camera size 15 with it tilted, beside the armory and the player ship.
- `sheets/bastion-r1-combined-sheet.png`: every piece tilted, then 1:1 crops at camera size 25.
- `renders/`: every render the sheets are built from.
- `blend/<piece>.blend`: one file per piece. Same layout as the outpost-kit gate 2 blockouts: a root empty, an empty per part at its pivot (`Turret head`, `Door leaf A`, `Pylon B`, `Deck` ...), one mesh per colour, outline shells in a render-only collection. The asteroids are appended copies of the game's meshes, scaled on the object. One Blender unit is one game unit.
- `scripts/bastion_blockout.py` builds and renders everything; `scripts/bastion_sheet.py` makes the sheets; `scripts/lib_gate2_stations.py` is `gate2-stations.py` from `evidence/outpost-kit`, the shared builder and materials.

## Regenerate

```
blender -b --factory-startup --python scripts/bastion_blockout.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [piece ...]
python scripts/bastion_sheet.py <out dir> <sheets dir>
```

After the owner's first hand edit of a `.blend`, that file is the source and the script must not be run over it.
