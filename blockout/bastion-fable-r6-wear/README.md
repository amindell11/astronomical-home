# Bastion props round 6: bold wear (2026-11-29)

Round 5's wear (`blockout/bastion-fable-r5-wear/`) was too timid to read at game size. This round goes bold. Shapes are unchanged except for snapped caltrop spikes, a hole burnt through the banner and large patch plates.

- `sheets/bastion-fable-r6-combined-sheet.png`: concept, model, game size for all eight.
- `sheets/<piece>-vs-concept.png`: concept, round 5, round 6, then straight down, underside, tilted as placed, game size.
- `sheets/bastion-fable-r6-vignette-vs-concept.png`: concept p8 beside the scene built from the baked props.
- `textures/<piece>-atlas.png`: the re-baked 2048 texture per prop.

## What changed against round 5

- About seven hull plates in ten carry wear: paint worn back to dark steel along an edge or corner, a dent, a plate burnt black, a plate of bare steel, or a bone replacement plate.
- Scorches, pocks and patch plates are about half as large again. The half slab has a big crooked steel plate on the front and a bone one behind; the generator and relay have extra patches and scorches.
- Caltrops: one spike in three is bare steel and one in three is snapped to a scorched stub.
- Clan standard: a hole is burnt through the cloth mesh, with a soot ring, a stain and a stitched patch in its paint.
- Still no grime noise: every mark is a flat authored shape. Lamps are orange-amber.

## Bake

Each .blend holds the kit (separate named parts, paint projected through empties) and, in "Baked (export)", one joined mesh with one UV set and the atlas. All sheet renders use the baked mesh. Lamps stay separate emissive parts. In the vignette the eight props are instances of their baked meshes; the round 2 gun buoy and dock, the fuel tanks and the feed conduit are unbaked kit.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r6.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [tag ...] [vignette]
python scripts/bastion_fable_r6_sheet.py <out dir> <sheets dir> ../../concepts/r2-bastion-props/out ../bastion-fable-r5-wear/renders ../bastion-fable-r5-wear/renders
```

`scripts/bastion_fable_r5b.py` is an intermediate step that round 6 runs on top of; it in turn runs on `../../bastion-fable-r5-wear/scripts/bastion_fable_r5.py`.
