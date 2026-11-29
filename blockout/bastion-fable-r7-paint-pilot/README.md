# Generator pod paint pilot, round 7 (2026-11-29)

One prop, the generator pod, taken through the station paint recipe to see what the real paint layers add over the stand-in look of rounds 4 to 6.

- `sheets/generator-paint-pilot.png`: round 6 beside the pilot without added wear and with it, at hero size, tilted as placed, and at game size (camera 25). The bottom row shows the mask textures.

## What the station recipe is

Read from `art/tools/station/README.md` and the gate 4 notes on `evidence/outpost-kit`. It is simpler than the ship paint stage:

- Colour is flat, one palette colour per mesh, chosen by a `key` on the mesh.
- `station_uv` unwraps every hull mesh into one `PaintUV` atlas.
- `station_paint` bakes three masks: Shadow and Light from a brush tile, and Ink from diagonal hatching plus any "mark" meshes floating just off the hull.
- There are no per-plate sweeps, no inset ink lines and no region masks. Those belong to the ship recipe.

## Did the tools run on a prop

Yes, unchanged, from the main checkout, against a `.blend` in a temp folder. Nothing blocked them. They needed three things:

1. Each hull mesh tagged with one of the six hull keys. The prop has six hull colours, so each key stands for one (`bone` red, `canvas` oxblood, `ochre` bone white, `blue` dull bone, `slate` dark steel, `brick` steel). Those names are the stations' and do not describe the colours.
2. An `outpost-colour.json` in a folder above the source with those six colours, the ink colour, and the brush and hatch strengths (0.86 and Bastion's 0.14).
3. At least one mesh keyed `mark`.

`station_uv` reported 149 texels per unit at 2048, 60% atlas fill, 317 islands.

## How the livery and wear went in

- **Livery (chevrons, tally marks): a region mask.** The station tool has no region support, so the mask was made by running `station_paint` a second time on a copy whose only marks are the chevrons and tally strokes, with hatch 0. Its Ink output is the coverage (`source/layers-region/Region.png`). The render mixes the bone colour in through it, the way the drawn shader's region masks do.
- **Wear: marks baked into Ink.** Scorches, pocks, worn plate edges and patch bolts are thin mark meshes, the same mechanism as the stations' hash marks. `source/layers/Ink.png` has them; `source/layers-clean/Ink.png` has only the hatching and bolts.
- Plates round 6 had swapped to bare steel or bone stay swapped, as palette regions.

## Limits

- The pilot renders are Blender composites using the formula in `station_paint`'s own preview, under the stand-in cel ramp and outline. They are not the game's drawn shader. The masks are the real deliverable; the look needs checking in Unity.
- The region mask step is a workaround. A prop pipeline would need region support in the station tool, or the ship tool's.
- Ink is one colour, near black, so a scorch baked into Ink is a solid black shape.

## Rebuild

```
blender -b --factory-startup --python scripts/pilot_build.py -- <pilot dir> <dir with Vanguard.blend and Asteroid1-10.blend>
blender -b --factory-startup --python-exit-code 1 -P <repo>/art/tools/station/station_uv.py -- --station <pilot dir>/generator.blend
blender -b --factory-startup --python scripts/pilot_variants.py -- <pilot dir>
blender -b --factory-startup --python-exit-code 1 -P <repo>/art/tools/station/station_paint.py -- --station <pilot dir>/<region|clean|worn>/generator.blend --out <dir> --hatch <0 for region, 0.14 otherwise>
blender -b --factory-startup --python scripts/pilot_render.py -- <out dir> <dir with Vanguard.blend> <pilot dir>
python scripts/pilot_sheet.py <pilot dir> ../bastion-fable-r6-wear/renders <out png>
```

`<pilot dir>` needs the `outpost-colour.json` from `source/`.
