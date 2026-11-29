# Bastion props round 5: wear and paint pass (2026-11-29)

The eight round 4 / 4b props with authored wear, then unwrapped and baked. No shape changes.

- `sheets/bastion-fable-r5-combined-sheet.png`: concept, worn model, game size.
- `sheets/<piece>-vs-concept.png`: concept, before wear, after wear, then top, underside, placed, game size.
- `sheets/bastion-fable-r5-vignette-vs-concept.png`: concept p8 beside the worn models.
- `textures/<piece>-atlas.png`: the baked 2048 texture for each prop.

Wear is hand-authored and flat, with no grime noise: plates worn back to dark steel at an edge or corner, dented panels, chipped bone, scorches, blast pocks, scratches, crooked bolted patch plates, and a few lanterns, tags and slack cables.

Each .blend holds the kit (separate named parts, paint projected through empties) and, in the collection "Baked (export)", one joined mesh with a single UV set and the atlas. The hero and sheet renders use the baked mesh. Lamps are not in the atlas; they stay separate emissive parts. The vignette is rendered from the kit versions.

Rebuild: `blender -b --factory-startup --python scripts/bastion_fable_r5.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend>` then `python scripts/bastion_fable_r5_sheet.py <out dir> <sheets dir> ../../concepts/r2-bastion-props/out ../bastion-fable-r4-props/renders ../bastion-fable-r4b-props/renders`.
