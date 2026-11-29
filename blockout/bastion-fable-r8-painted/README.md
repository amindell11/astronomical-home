# Bastion props, painted: round 8 (2026-11-29)

All eight props taken through the station paint recipe that the generator pilot (`blockout/bastion-fable-r7-paint-pilot/`) tested, in its middle form: the paint layers, livery as a region, no scorches.

- `sheets/bastion-fable-r8-combined-sheet-1.png`, `-2.png`: round 6 beside round 8 at hero size, round 8 tilted as placed, then true game size at camera 25 and 15.
- `sheets/bastion-fable-r8-vignette-vs-r6.png`: the vignette, round 6 beside round 8.
- `bastion-prop-palette.json`: the palette, with honest region names.
- `source/<prop>/<prop>.blend`: the prop with its `PaintUV` atlas and mark meshes. `source/<prop>/layers/`: `Shadow.png`, `Light.png`, `Ink.png`, `Region_bone.png`, and `Region_red.png` for buoy B.

## The recipe

- **Colour is flat.** Each mesh is one palette region: red, oxblood, bone, dull bone, steel, dark steel. Plates that round 6 swapped to bare steel or a bone spare, or burnt black, are simply meshes in another region.
- **Livery is a region mask.** Chevrons, tally marks, the tag stripes, the pennant bars and both banners' paint are `Region_bone.png`; buoy B's banner is bone cloth with red paint, in `Region_red.png`.
- **Shadow and Light** come from the brush tile; **Ink** from the diagonal hatching (Bastion strength 0.14) plus patch bolts and the dark tally on buoy A's fin.
- **Dropped from round 6:** scorches, pocks, scratches, chips, worn plate edges and dents.
- **Kept as geometry:** the crooked patch plates, snapped caltrop spikes, the burn hole in the standard's banner, lanterns, cables and tags.

## How it was made

`station_uv` and `station_paint` from the main checkout, unchanged, on each prop's `.blend` in a temp folder.

- The station tools know six fixed colour names. `painted_build.py` tags each mesh with the name the palette file lists for its region (`station_key`) and writes the tool's `outpost-colour.json` from the palette, so the borrowed names stay inside the adapter.
- The station tool has no region masks. Each region mask is a second run of `station_paint` on a copy whose only mark meshes are that livery, with hatch 0; its Ink output is the coverage.
- Cloth paint follows the ripples: the marks are small prisms laid over the cloth surface on both sides.

Texel density at 2048 runs from 140 per unit (half slab) to 238 (clan standard).

## Limits

- The renders are Blender composites using the formula in `station_paint`'s preview, under the stand-in cel ramp and outline. They are not the game's drawn shader.
- In the vignette the round 2 gun buoy and dock, the fuel tanks and the feed conduit are unpainted kit.
- The region-mask step is a workaround; the station tool would need region support for this to be a pipeline.

## Rebuild

```
bash scripts/run_paint.sh <work dir> <dir with Vanguard.blend and Asteroid1-10.blend> <repo checkout>
blender -b --factory-startup --python scripts/painted_render.py -- <work dir>/renders <dir with Vanguard.blend> <work dir>
python scripts/painted_sheet.py <work dir>/renders ../bastion-fable-r6-wear/renders ../bastion-fable-r6-wear/sheets/bastion-fable-r6-vignette.png <sheets dir>
```
