# Bastion props from concepts, Fable round 4 (2026-11-29)

The picked variants from `concepts/r2-bastion-props/out/` (commit 580d39a), modelled with each concept as the target for silhouette. The Blender-only baseline stays in `blockout/bastion-fable-r3-props/`.

| Piece | Concept | Size (u) | Tris | Painted parts |
|---|---|---|---|---|
| `buoy-a` | p1 top-left | 3.7 x 3.2 x 4.3 with pennant | 1,436 | 3 |
| `buoy-b` | p1 bottom-right | 4.1 x 1.9 x 4.0 with boom | 1,472 | 2 |
| `clan-standard` | p2 top-left | 7.6 x 1.6 x 3.6 | 1,788 | 1 |
| `caltrops` | p3 bottom-left | 7.8 x 5.6 x 3.3 the group | 1,504 | 3 |
| `conduit-run` | p4 top-left | 5.5 x 1.5 x 2.7 | 1,372 | 3 |
| `generator` | p5 top-left | 4.9 x 4.2 x 4.0 | 1,952 | 3 |
| `half-slab` | p7 top-left | 6.2 x 1.5 x 3.0 | 800 | 3 |
| `relay` | p7 bottom-right | 4.3 x 4.1 x 4.5 | 1,976 | 1 |

## Look at these first

- `sheets/bastion-fable-r4-combined-sheet.png`: concept, model, true game size for all eight.
- `sheets/<piece>-vs-concept.png`: concept left, model right, then straight down, underside, tilted as placed, and game size.
- `sheets/bastion-fable-r4-vignette-vs-concept.png`: concept p8 beside the same scene built from these models and the round 2 gun buoy and dock, at a high three-quarter camera.

## Paint, not geometry

The chevron, tally marks, stripes and both banners are generated images (`paint-*` in each .blend), projected onto the plate or cloth that carries them. Each painted part has its own material and a small projector empty; the projection is object-space, not UV-baked, so an export to the game still needs a UV bake. The claw emblem from two concept sheets is dropped; the chevron is used everywhere.

Bunting is kept to three pieces: the pennant on buoy A, the banner on buoy B and the standard. Lamps are orange-amber (`#FFA550`), windows a little paler.

The cloth is a posed mesh: a rippled body with one torn tongue per strip at the fly end.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r4.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [tag ...] [vignette] [quick]
python scripts/bastion_fable_r4_sheet.py <out dir> <sheets dir> ../../concepts/r2-bastion-props/out
```

Runs on top of `../../bastion-fable-r3-props/scripts/bastion_fable_r3.py`.
