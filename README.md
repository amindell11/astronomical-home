# Veil field rocks: second review (shapes, paint, real field)

Four new silhouettes, a repainted family of seven, and a review filmed in the real Veil field instead of a lineup. This is still an art study. It has no PR and changes no production file. The first review is kept below.

## Look at these first

- `veil-field-flight-cyan-typical.mp4`, `-dense.mp4`, `veil-field-flight-verdant-typical.mp4`, `-dense.mp4`: 6 s flythroughs at 25 fps, real time.
- `veil-field-{cyan,verdant}-{typical,dense}.png`: raw 1920×1080 frames from those flights.
- `veil-field-ab-cyan.png`, `veil-field-ab-verdant.png`: one frozen frame filmed twice, with the same geometry, seed and camera. A is the first study's palette strip and B is the revised paint. The raw frames are `veil-field-ab-*-basic.png` and `-revised.png`.
- `veil-field-crop-*.png`: native-pixel crops, a secondary view.

## The seven rocks

| Rock | Silhouette | Size (u) | Volume (u³) | Stands in for stock slot |
|---|---|---|---|---|
| Veil Splinter | long blade of three plates | 6.97 × 2.08 × 2.59 | 11.0 | 0 (7.9 u³) |
| Veil Wedge | calved wedge, thick heel to a lip | 5.40 × 3.49 × 3.02 | 20.4 | 8 (24.4) |
| Veil Chunk | heavy lump, deep cleft | 6.04 × 4.15 × 4.34 | 37.6 | 3 (79.5) |
| **Veil Fan** (new) | broad thin ragged shale fan; thin plates fanned from a narrow root | 5.74 × 1.17 × 5.57 | 12.0 | 1 (16.8), 5 (85.5) |
| **Veil Saddle** (new) | long block notched down in the middle, stepped at one end | 6.83 × 2.55 × 2.89 | 23.4 | 6 (31.3) |
| **Veil Lobes** (new) | two blunt lobes, offset in plan and height, pinched waist | 5.37 × 2.70 × 3.61 | 15.9 | 2 (27.2), 4 (121.8) |
| **Veil Boulder** (new) | compact equant boulder, one flank spalled | 3.53 × 3.21 × 3.28 | 16.5 | 7 (4.2), 9 (31.7) |

The existing three rebuild to exactly their first-review geometry, with the same seeds and volumes. Every rock is now re-centred on its volume centroid, so it tumbles about its mass the way a stock shape does. Unity measured the same volumes and a zero centroid on import (see the logs).

## Paint

Each rock has its own UV atlas and a 1024² painted texture (`<Rock> Paint.png`). The painter rasterises each atlas texel back to the rock's own build frame and paints it there, so every mark is placed in the rock's geology.

This review went through two paint passes:

1. **Rejected** (`veil-field-rejected-noise-paint.png`): noise-driven crust blotches, sheen gradients and ripple rings. In engine they read as shading that disagrees with the facets, the same problem the original asteroids had.
2. **Shipped here: facet-locked.** Each facet holds one flat tone: crusted outer skin, plain slate, cleavage sheen, fresh chip or dark cleft. Whether an outer facet is crusted is decided per facet, so the crust boundaries are real edges. The only marks are straight ones that follow real planes and edges. Bedding bands and seams are planes along the cleavage, so they show as straight lines where a face cuts across them. Worn light bands run along the sharp edges in long runs with gaps. Transverse cracks cross the cleavage, and a few rocks carry a straight desaturated vein or a grey nodule. Nothing varies inside a facet on its own. Each rock carries its own crust rate, band widths and contrast, wear width and inclusions, so the rocks don't all read alike. No lime is used; it stays reserved for machinery.

## How the review uses the real field

`VeilFieldFlightCyan.cs` and `VeilFieldFlightVerdant.cs` are scratch capture scenarios, also in the source zip:

- The real `GameHost` runs `SurvivalTrialRun`'s Veil row (preset `MediumField`, layout seed 12345 from the sector), pinned to the named locale. The field generator lays out, streams, spins and drifts the rocks itself. The real `ObserverCam` flight camera follows the player, the default Crimson hull at a cruise of 15.3 u/s, and frames at ortho half-height 20.99 (base zoom plus its own speed widening). No camera override is applied.
- Waves are disabled, the HUD canvases are hidden, and the player's colliders are off. The player is flown by script: velocity is set along a heading and bent away from nearby rocks.
- **Only the drawn look is swapped.** Each live `AsteroidController` keeps its stock position, rotation, scale, mass, collider and physics. Its stock renderers are turned off, and a child holds the Veil surface, drawing and contour. The rock is picked by the stock mesh slot it rolled, from the table above.
- **Mass and volume are preserved.** The child is scaled by `k = (stock slot volume / Veil rock volume)^(1/3)`, so drawn volume = stock slot volume × mass factor, the same volume the field gives the stock shape. The preset, mass factor range (0.5 to 2.5) and per-slot pick rates are untouched.

**Measured distribution** (layout over 720 × 720 u, Cyan run): about 1,610 to 1,635 rocks, 0.0031 to 0.0032 per u². Each of the ten slots gets 151 to 188 rocks; by rock, Splinter 188, Fan 327, Lobes 303, Chunk 159, Saddle 161, Boulder 330, Wedge 167. Equivalent radius runs from 0.80 to 4.16 (median 2.15, q10 1.24, q90 3.40), so both the smallest (Boulder in slot 7) and the largest (Lobes in slot 4) size classes appear. The end of each leg logs which rocks were on screen and their radii.

**Areas.** The scenario scores 68 × 38 u windows over the layout and flies one at the 55th percentile of occupied windows ("typical", 8 rocks) and one at the 92nd ("dense", 15).

## Remaining limitations

- Paint richness is moderate. The facet-locked pass fixes the "shading that ignores geometry" problem. At flight zoom, though, the bedding lines are faint and most of the read comes from flat facet tones, worn edges and veins. Per-facet tone contrast or bolder bedding is the next lever if more is wanted.
- The two runs flew different areas. Window ties are sorted without a stable order, and the layout count shifts slightly between runs (clearings around stations), so the Cyan and Verdant runs picked different windows from the same seed.
- The drawing slot (cleft ink ribbons) and the contour are carried over from the first review. The contour binds to the smoothed-normal copy here, which is still an integration decision.
- Collision stays stock (an invisible stock collider under each Veil look), and fragments wear the slot's Veil look. Neither was examined.
- Lighting is the shipped `Listening Arc Slate Paint` (DrawnSurface) with the rock texture as base map. No material asset was created.

## Sources

`veil-field-rocks-source-v2.zip` holds the `.blend`, all 28 FBXs (painted, basic, drawing and contour for each rock), the seven paint PNGs and the palette strip, `rocks.json` (measured sizes and volumes), the build script, the Blender sheet script, both scenarios, and `SHA256SUMS.txt`. Rebuild with `blender -b --factory-startup -P build_veil_field_rocks.py -- <out-dir>`. `veil-field-rocks-blender-tumbles-v2.png` is a Blender check render, not in engine.

---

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
