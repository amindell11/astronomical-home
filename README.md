# Veil field rocks: first art review

Three loose rocks for the Veil sector's field, made to look like they broke off the Listening Cliff. Source direction: #1831 (December 1 art review) and the approved Listening Arc sector painting. This is an art study for owner review. It has no PR and changes no production file.

## The three rocks

| Rock | Silhouette | Size (u) | Cells | Faces | Hull volume (u³) | Equivalent radius |
|---|---|---|---|---|---|---|
| Veil Splinter | long tapering blade of three plates, snapped butt end | 6.97 × 2.59 × 2.08 | 7 | 319 | 11.0 | 1.38 |
| Veil Wedge | calved wedge, thick heel to a sharp lip, profile toward the camera at rest | 5.40 × 3.02 × 3.49 | 4 | 169 | 20.4 | 1.69 |
| Veil Chunk | heavy broken lump, a deep cleft half-splitting it | 6.04 × 4.34 × 4.15 | 6 | 233 | 37.6 | 2.08 |

Sizes are the Blender export, and they match what Unity logged for the imported meshes in the capture (`[rocks] … world size`, identity tumble). Hull volume adds up each cell's convex hull, which slightly overcounts where cells touch.

**Against the stock field:** `SpawnSettings` base volumes run 4.2 to 121.8 u³, an equivalent radius of 1.00 to 3.08. Mass factor 0.5 to 2.5 scales that by 0.79 to 1.36, so live rocks range from about 0.8 to 4.2. All three Veil rocks sit in the middle of that range at mass 1. The lineup's right column shows the smallest, median and largest stock shapes at mass 1 for comparison.

## How they're built

`build_veil_field_rocks.py` is one headless Blender script in the same shape as the cliff's `build_listening_arc_props.py`. It does not add a general generator. Each rock starts as a convex envelope with hand-placed vertices. One set of parallel cleavage planes splits it into plates, and one or two oblique joints break it across. This is the cliff's "long fractures, staggered cross breaks" logic carried over. Each cell's rim is pulled back from the planes it was split on while an inset contact patch stays in place, so neighbours meet in a closed V cleft with no see-through gap. Cells then slide a little along the cleavage, lose one or two corners to chips, and pick up three to five shallow nicks on their rims. The nicks are what catch the light as chipped highlights.

The paint is a 64×32 palette strip PNG, the same technique as `Listening Cliff Paint.png`. Each face's UV indexes one swatch by role: plate face (four slate tones), cleavage sheen, cross-break, chip, and cleft. The cliff bakes its light into the paint. Field rocks tumble, so this palette carries no light direction and leaves shading to `DrawnSurface`. The values are set a step darker than the cliff's lit tops so that, once lit, both read in the same navy-to-lavender range.

Exports per rock, all in the rock's own frame (+Z toward the camera at rest):
- `<Rock>.fbx`: the painted surface, flat normals, one material slot.
- `<Rock> Drawing.fbx`: tapered ink ribbons on the long cleft lips, for `DrawnAsteroidAppearance`'s drawing slot.
- `<Rock> Contour.fbx`: the surface with smoothed normals. `DrawnContour` pushes the shell out along vertex normals, so flat normals would crack it at every edge.

## What the images are

- `veil-rocks-lineup-cyan.png`, `veil-rocks-lineup-verdant.png`: **Unity Game View captures** (CaptureScenario, native game view, 1920×1080, High Fidelity), labelled. Veil sector from `SurvivalTrialRun`, locale pinned to Cyan Aurora / Verdant Giant, stock field hidden. The diagnostic camera centres on a Vanguard at ortho half-height 15, which is the Vanguard's base flight zoom (`FlightCamera.zoom` 15; the Vanguard's top speed equals the reference speed). Three rows give three tumbles per rock. The cliff is a copy of the Listening Cliff's painted Far Face from `task/veil-listening-arc` at `61af2003b`, imported into this slot's untracked Assets for the run only.
- `veil-rocks-raw-*.png`: the same frames without labels. `veil-rocks-provenance-*.json`: the capture's provenance.
- `veil-rocks-crop-*.png`: native-pixel crops of the same frames, not scaled.
- `veil-rocks-compare-locales.png`: both captures side by side at half size.
- `veil-rocks-blender-tumbles.png`: a **Blender EEVEE check render**, not in engine, with six tumbles per rock under one sun.

Rock materials in the capture: a runtime copy of `Listening Arc Slate Paint.mat` (DrawnSurface) with the rock palette as base map, `FieldGraphite.mat` on the drawings, `AsteroidContour.mat` on the contour meshes. No material asset was created.

## Sources

`veil-field-rocks-source.zip` holds the `.blend` with the palette packed, the nine FBXs, the palette PNG, the build, render and sheet scripts, both capture scenarios, and `SHA256SUMS.txt`. The `.blend` was reopened headless. It holds three surfaces, three drawings and the packed 64×32 palette. Rebuild with:

```
blender -b --factory-startup -P build_veil_field_rocks.py -- <out-dir>
```

The build is seeded and deterministic. FBX bytes differ between runs only by export timestamp.

## Open for the owner

- **Contour.** The cliff has no contour, and the stock field does. The rocks wear the field's contour here because that is the field's contract. The cliff and the rocks share fill colours, not line weight.
- **Contour mesh slot.** `DrawnAsteroidAppearance` binds the contour to the surface mesh. These rocks need the smoothed-normal copy instead. That's an integration decision, not made here.
- **Clefts.** At flight zoom the long clefts read as dark seams and contour lines inside the silhouette. The drawing ribbons add little at this size.
- **Chunk.** At rest the chunk still reads a bit rounded. Its third tumble, the split plates, is the strongest view of it.

Not done in this review: production collision, volume or covering-sphere bakes, fragmentation, spawn wiring, and any change to the relay, cliff, other props, the stock field or spawn settings.
