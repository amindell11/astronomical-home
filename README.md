# Veil field rocks · sixth review (highlight A/B)

Shader-only A/B pass on the Pass 5 Veil rocks (same meshes, paint, normals, `AsteroidContour.mat`, and `FieldGraphite.mat`) addressing the drawn-on white lip dashes (`surfaceMask.g` dashes + wide `crestNdh` plateau).

Three looks compared on pose-matched dense stills, native 1:1 crops, and 5.5 s tumbling flight clips (138 frames @ 25 fps, seed 12345 on `MediumField`, ortho 20.99, Crimson at 15.4 u/s):

1. **Pass 5 (`pass5`):** Exact Pass 5 look (`VeilSatinGlintProbe.shader`, `_GlintStrength = 0.65`).
2. **Option 1 — No highlights (`no-hl`):** Pure satin (`VeilSatinGlintProbe.shader`, `_GlintStrength = 0`).
3. **Option 2 — Light-moving highlight (`moving`):** `VeilSatinMovingHlProbe.shader`, ignoring `surfaceMask.g` completely. Replaces baked dashes with a sun-facing directional Fresnel edge sheen (`pow(1 - ndv, 3.6)` × `smoothstep(0.18, 0.78, ndl)` × cleft occlusion, cool pale-lavender `(0.74, 0.76, 0.96)`, strength `0.62`) plus a restrained curved continuous specular (`pow(dot(travelNormal, halfway), 96)`, strength `0.20`, cool lavender-silver `(0.78, 0.80, 0.98)`).

| Locale | 3-way trio | Native 1:1 crop | Raw stills (1920×1080) | 5.5 s flight (Option 1 over Option 2) | Full-res flights (1920×1080) |
| --- | --- | --- | --- | --- | --- |
| Cyan Aurora dense | [Trio](hl-cyan-dense-trio.png) | [Crop](hl-cyan-dense-crop.png) | [No HL](hl-cyan-dense-still-no-hl.png) · [Moving](hl-cyan-dense-still-moving.png) | [Stacked compare](hl-cyan-dense-flight-compare.mp4) | [No HL](hl-cyan-dense-flight-no-hl.mp4) · [Moving](hl-cyan-dense-flight-moving.mp4) |
| Verdant Giant dense | [Trio](hl-verdant-dense-trio.png) | [Crop](hl-verdant-dense-crop.png) | [No HL](hl-verdant-dense-still-no-hl.png) · [Moving](hl-verdant-dense-still-moving.png) | [Stacked compare](hl-verdant-dense-flight-compare.mp4) | [No HL](hl-verdant-dense-flight-no-hl.mp4) · [Moving](hl-verdant-dense-flight-moving.mp4) |

[Scratch shaders, capture scenarios, compose script, logs and SHA-256 checksums](veil-field-rocks-source-v6-shader.zip).

---

# Veil field rocks · fifth review

The seven rocks now use midnight-indigo paint. The broad reflection moves across the cleaved plates as they tumble. Chips catch a separate silver-lavender highlight. The Fan's upper slab stays darker than Crimson.

[Concept A, concept B and the Unity render, with 2× Fan details](satin-verdant-goal-seek.png)

| Locale | Dense field | Typical field | 5.5 s dense flight | Full-resolution satin flight |
| --- | --- | --- | --- | --- |
| Cyan Aurora | [Three stills](satin-cyan-dense-stills.png) · [crop](satin-cyan-dense-crop.png) | [Three stills](satin-cyan-typical-stills.png) · [crop](satin-cyan-typical-crop.png) | [Baseline above satin](satin-cyan-dense-flight-compare.mp4) | [1920 × 1080](satin-cyan-dense-flight-new.mp4) |
| Verdant Giant | [Three stills](satin-verdant-dense-stills.png) · [crop](satin-verdant-dense-crop.png) | [Three stills](satin-verdant-typical-stills.png) · [crop](satin-verdant-typical-crop.png) | [Baseline above satin](satin-verdant-dense-flight-compare.mp4) | [1920 × 1080](satin-verdant-dense-flight-new.mp4) |

The stills show pass 2, pass 4 Look B and the new material in that order. Each trio uses a single frozen Unity scene. The concept board uses the same Verdant field window. Small differences in painted silhouettes and framing are visible at 2×. The flight comparisons restore the baseline rocks' positions, rotations and velocities before the satin leg. The seed was 12345 on MediumField. The capture logs record a dense-flight ortho size of 20.99 and Crimson's speed of 15.4 u/s. Each movie contains 138 frames at 25 fps (5.52 seconds).

The first Unity capture left the Fan's upper and lower plates almost the same violet. The corrective passes cooled the lit pigment, curved the reflection across broad faces and let a narrow chipped crest catch light across a small arc of surface normals. A 13 × 13 sample at the center of the upper plate, on frames resized to 800 × 450, had median sRGB values of (37, 47, 84) in A, (67, 76, 142) in B and (34, 41, 91) in Unity. The center is close to A in value. Unity's lower lobe still looks flatter than B's, and the dark seams between the lobes are more angular than either painting.

[Blender scene, generator, FBXs, textures, scratch shader, capture scenarios and composition scripts](veil-field-rocks-source-v5.zip). The source archive includes SHA-256 checksums, Unity import metadata and the two concept references. The scenarios reuse Field Rocks Relief and Field Rocks Glisten from the earlier studies. The art source commit on agent-4 is `e2c9528ec34a894df798c3522a8e6f682ff9a7e9`. The captures use the original AsteroidContour and FieldGraphite materials.

---

# Veil field rocks: glisten, surface richness & stone-tone variety (fourth review)

Fourth art study pass on the seven carved-relief Veil field rocks from pass 2 (`f7b717ddb`). All seven silhouettes, `AsteroidContour.mat`, and `FieldGraphite.mat` are unchanged; Veil lime stays off the rocks; no production shader, material, prefab, or setting was modified.

## Look at these first

- `glisten-cyan-dense-trio.png`, `glisten-verdant-dense-trio.png`, `glisten-verdant-typical-trio.png`, `glisten-cyan-typical-trio.png`: pose-matched frozen frames (1280Ã—720 per strip), top to bottom: **Baseline (`pass2`)**, **Look A (`normal-spec`, shipped `DrawnSurface`)**, **Look B (`mineral-glint`, scratch `VeilGlistenProbe`)**.
- `glisten-cyan-dense-crop.png`, `glisten-cyan-dense-crop-b.png`, `glisten-verdant-dense-crop.png`, `glisten-verdant-dense-crop-b.png`: native-pixel 1:1 crops side by side (Baseline | Look A | Look B).
- `glisten-{cyan,verdant}-dense-flight-compare-lookA.mp4` and `glisten-{cyan,verdant}-dense-flight-compare-lookB.mp4`: 5.5 s real-time tumbling flight clips at 25 fps (1280Ã—720 stacked, pose-synced at leg start so rocks tumble in lockstep). Full-resolution 1920Ã—1080 clips are alongside (`glisten-{cyan,verdant}-dense-flight-{pass2,lookA,lookB}.mp4`).
- `glisten-{cyan,verdant}-{typical,dense}-still-{pass2,lookA,lookB}.png`: raw 1920Ã—1080 frames behind the sheets and crops.
- `glisten-blender-check.png`: Blender EEVEE tumble check (pass 2 left vs glisten right, five tumbles per rock).

## What changed

1. **Upgraded `<Rock> Paint.png` (1024Â²):**
   - Wider, higher-contrast cleavage bedding bands plus macro strata that wrap cleanly across adjoining faces in build-frame 3D space, and stepped slate-sheet contours on broad cleavage/terrace slabs (`Chunk`, `Wedge`, `Saddle`, `Fan`).
   - Curated finite pale-quartz / frosted-silver-cyan mineral veins (strictly cold blue-silver mineral, no lime) on all seven rocks, crossing 1â€“2 facets cleanly.
   - Sparse, organic dark-ink fracture flicks, step-riser creases, and finite transverse cracks scaled for ortho 20.99 flight zoom.
   - Tight pass-2 Cycles AO bake (`0.5 u` reach) retained.
2. **Baked tangent-space `<Rock> Normal.png` + linear `<Rock> Glint.png` (1024Â²):**
   - Tangent-space normals baked via exact per-triangle UV tangent basis (`T = +dP/du`, `B = +dP/dv`, MikkTSpace-matched to Unity `CalculateMikk` + `DrawnWorldNormal`) with seam-free convex edge micro-bevels, stepped cleavage ledges, crystalline vein bevels, and broad matte crust pitting (no sub-pixel shimmer).
   - Linear glint mask by facet role: `0.85â€“1.0` fresh chips/nicks/chamfers and mineral veins, `0.45â€“0.80` cleavage plates/terraces modulated along slate grain, `0.05â€“0.15` weathered outer crust, `0.0â€“0.15` cross-breaks and clefts, attenuated by AO and fracture ink.
3. **Field-level stone-tone variety (3 subtle Listening Cliff variants):**
   - Deterministic per-instance `_BaseColor` tint across deep charcoal-slate `(0.90, 0.91, 0.96)`, core Veil slate `(1.00, 1.00, 1.00)`, and frosty pale-slate `(1.07, 1.08, 1.13)`.

## The three looks

1. **Baseline (`pass2`):** `Field Rocks Relief` assets, pass-2 paint, shipped `DrawnSurface` (`_UseRelief = 0`, `_SpecularStrength = 0.05`, deep `_ShadowColor (0.34, 0.35, 0.50)`), uniform tint.
2. **Look A (`normal-spec` â€” zero shader changes):** Upgraded paint + baked `_BumpMap` (`_UseRelief = 1`, `_BumpScale = 0.82`) + `_SpecularStrength = 0.30` on shipped `DrawnSurface` + 3 stone-tone tints.
   - *Tuning note:* First capture at `_SpecularStrength = 0.50` blew broad facets out to chalk white under `CyanAurora`/`VerdantGiant`'s `1.15` linear sun; lowering to `0.30` keeps slate hue intact on most faces, though unmasked specular still glazes dark weathered outer crust into flat grey whenever a crusted face aligns with the half-vector (visible on the giant `Veil Fan` in `glisten-verdant-dense-crop.png` and right-side `Veil Fan` in `glisten-cyan-dense-crop-b.png`).
3. **Look B (`mineral-glint` â€” scratch shader probe `Astronomical/Scratch/VeilGlistenProbe`):** Same paint, normal maps, `_BumpScale = 0.82`, and 3 stone-tone tints, routing specular through `_GlintMap` (`_GlintStrength = 0.48`, `_GlintPower = 72`, cold ice-blue `_GlintColor (0.76, 0.86, 1.00)`, tight stepped highlight) plus a subtle cool grazing Fresnel rim (`_RimColor (0.50, 0.62, 0.90)`, `_RimStrength = 0.46`, `_RimPower = 2.6`, attenuated by baked darkness so inner clefts stay black).
   - *Trade-off observed:* Masking completely stops weathered crust from washing out into grey glare while letting fresh edges, chamfers, cleavage ledges, and quartz veins catch crisp travelling glints. On direct half-vector alignment, crusted facets read slightly darker than pass 2 because pass 2's flat `0.05` unmasked specular was quietly lifting those dark faces grey.

## Measured (whole 1920Ã—1080 frame, luma)

| Frame | mean (pass2 â†’ Look A / Look B) | p99 (pass2 â†’ Look A / Look B) | mean edge gradient (pass2 â†’ Look A / Look B) |
|---|---|---|---|
| Cyan typical | 0.0671 â†’ 0.0716 / 0.0713 | 0.5378 â†’ 0.5997 / 0.5792 | 0.00444 â†’ 0.00503 (+13%) / 0.00515 (+16%) |
| Cyan dense | 0.1143 â†’ 0.1226 / 0.1201 | 0.6148 â†’ 0.6558 / 0.6582 | 0.00736 â†’ 0.00916 (+24%) / 0.00914 (+24%) |
| Verdant typical | 0.1316 â†’ 0.1355 / 0.1349 | 0.6232 â†’ 0.6299 / 0.6283 | 0.00624 â†’ 0.00678 (+9%) / 0.00663 (+6%) |
| Verdant dense | 0.1311 â†’ 0.1541 / 0.1378 | 0.6352 â†’ 0.7374 / 0.6928 | 0.00777 â†’ 0.00932 (+20%) / 0.00893 (+15%) |

## Sources

`veil-field-rocks-source-v4.zip` holds the updated `build_veil_field_rocks.py`, `Veil Field Rocks.blend`, all 7 rocks' FBXs, `Paint Flat.png`, `Paint.png`, `Normal.png`, `Glint.png`, `rocks.json`, `VeilGlistenProbe.shader`, both capture scenarios (`VeilGlistenCyan.cs`, `VeilGlistenVerdant.cs`), `compose_glisten.py`, and `SHA256SUMS.txt`.

---

# Veil field rocks: carved relief (third review)

The owner picked option 4 from the depth probe (`depth/`: baked occlusion plus a deeper shadow colour) and asked to go further. This revision carves the relief into the geometry of all seven rocks and measures it against option 4 in the real Veil field. It's still an art study: no PR, and no production file or setting changes.

## Look at these first

- `relief-{cyan,verdant}-{typical,dense}-pair.png`: one frozen frame filmed twice. Same seed, same instance poses, same flight camera. Option 4 is on top and the new relief below. The plate geometry differs between them by design, and the visual volume per rock is the same.
- `relief-cyan-dense-crop.png`, `relief-verdant-dense-crop.png`, `relief-verdant-dense-crop-b.png`: native-pixel crops of the same rocks. Top to bottom: option 4, bold pass 1, corrective pass 2.
- `relief-{cyan,verdant}-{typical,dense}-flight-compare.mp4`: 5 s of normal flight at 25 fps in real time. Option 4 is on top, relief below, and each half is scaled to 1280×720. Each look also has a full-resolution clip, `-flight-option4.mp4` and `-flight-relief.mp4`.
- `relief-*-still-{option4,pass1,pass2}.png`: the raw 1920×1080 frames behind the pairs and crops.

## What changed (all geometry, plus a tighter occlusion bake)

- **Stepped columns.** The joints cut each rock into columns. Each column's outer face (top and bottom) steps down by its own height, along a plane tilted 6–16° off the cleavage. Every joint now shows a riser, and the terraces face slightly apart, so they catch the light at different moments as the rock tumbles. Nothing moves apart, so no gap opens.
- **Plate overhangs.** Whole plates slide past each other in the cleavage plane, which leaves ledges along the rims. Contacts slide along their own plane, so they stay shut.
- **Chamfered lips.** On a few of the long sharp outer edges, a flat chamfer 0.12–0.34 u wide is cut. These are real planes that flash as they turn into the light. Cleft lips stay sharp.
- **Deeper V grooves.** Long grooves are 0.44 deep (option 4: 0.34) and joints 0.30 (option 4: 0.20).
- **Occlusion concentrated on recesses.** The occlusion is still baked from each rock's own mesh, now over a 0.5 u reach (option 4: 1.1) and through a steep curve. Open faces keep full value; only groove floors, the feet of risers and the undersides of overhangs fall to the contact dark.
- **Paint follows the cuts.** Chamfers and terraces are fresh stone. Groove walls are dark slate, and the occlusion takes only the floor of each V to near black. The crusted skin is one step lighter, so exposed faces hold against a dark sky.
- **Treatment varies by silhouette.** Chunk gets the heaviest steps and widest chamfers. Wedge gets a deep heel step and chamfered heel edges. Splinter gets tall joint steps and sliding plates. Fan gets wide plate fanning with only shallow steps (its plates are thin). Saddle gets stepped block ends. Boulder gets one stepped flank beside its spall scars. Lobes stays rounded, with no chamfers: just a deeper waist and an occasional flat scar.

The material, shader, scene lighting and contour are unchanged. Both looks use the shipped `Listening Arc Slate Paint` material with option 4's deeper `_ShadowColor`.

## The two passes

1. **Pass 1 (bold)** used deeper grooves (0.50 long, 0.34 joint, 0.50 waist), a 0.75 u occlusion reach, and groove walls painted flat cleft-black. At flight size it showed the steps clearly but failed in two ways. Groove walls that turned toward the camera went solid black. The worst case was a whole facet on the slot-4 Lobes (scaled about 2×), which merged into the sky. The wider occlusion also pooled into soft smudges on open faces. The cause was the paint rule: any facet touching a groove contact point was painted cleft-black, and the deeper grooves made those facets broad and exposed. It is filmed in the stills (`-still-pass1.png`) and the crops.
2. **Pass 2 (this revision)** keeps all the carving. Groove walls get the dark slate tone and only the occlusion takes the floor of each V dark. The occlusion is tighter, the grooves a little shallower, and the Lobes nodule smaller. The pairs, flights and source are this pass.

## Measured (whole 1920×1080 frame, luma)

| Frame | mean, option 4 → pass 2 | mean edge gradient, option 4 → pass 2 |
|---|---|---|
| Cyan typical | 0.097 → 0.101 | 0.00407 → 0.00430 (+6%) |
| Cyan dense | 0.071 → 0.078 | 0.00568 → 0.00628 (+11%) |
| Verdant typical | 0.129 → 0.131 | 0.00592 → 0.00594 (0%) |
| Verdant dense | 0.136 → 0.140 | 0.00794 → 0.00827 (+4%) |

No global dimming: the mean never drops. Most of each frame is sky, so these numbers are a tripwire, not the judgement. The crops are the judgement.

## Same field, same scale

`scenarios/VeilReliefCyan.cs` and `VeilReliefVerdant.cs` (in the source zip) are scratch capture scenarios built on the earlier flight setup:

- The real `GameHost` runs `SurvivalTrialRun`'s Veil row (preset `MediumField`, seed 12345) pinned to the locale.
- The real `ObserverCam` frames the default Crimson at 15.3 u/s cruise, ortho 20.99.
- Waves are held off, the HUD is hidden and the player's colliders are off.
- Only each rock's drawn look is swapped, per stock mesh slot. The look is scaled to `(stock slot volume / Veil rock volume)^(1/3)` from that look's own measured mesh volume. Option 4 and relief therefore draw the same volume per instance even though the relief meshes lost material to the carving: for example Chunk is 37.6 → 30.6 u³ and Fan is 12.0 → 11.4 u³. See `veil-relief-*.log`.
- Window ties now sort stably. Each run re-surveys the layout and picks its own typical and dense windows (8 and 14 to 15 rocks in 68×38 u), so Cyan and Verdant fly different windows.

## Limitations

- **Flights are not pose-matched.** Each look's leg starts from the same point and heading, but the field keeps tumbling between legs and the scripted steering reacts to the rocks, so the paths drift apart within a couple of seconds. Only the frozen pairs share instance poses.
- **Some exposed groove walls still read as dark patches.** At flight zoom on small rocks, a few groove walls seen face-on read as dark notches rather than slopes. The Saddle's lower block and some Boulders show this most (`relief-verdant-dense-crop.png`). They sit on real recess geometry, but a narrower groove inset on the smallest slots would soften them.
- **The deepest parts of the big rocks are dark.** The largest Lobes and Chunk instances (r ≈ 3.5–4.1) have large shadow-side regions in dark navy. The contour keeps the silhouette readable, but on the darkest sky the inner shadow side reads as one mass.
- **Collision is stock** (an invisible stock collider under each look). Fragments, the contour mesh slot and the drawing ribbons are carried over and were not re-examined.
- **The Blender sheet is only a geometry check.** `relief-blender-check.png` alternates option 4 and pass 2 in five tumbles under one sun. It isn't lit like the game.

## Sources

`veil-field-rocks-source-v3.zip` holds:

- the build script (also on `task/veil-field-rocks` at `f7b717ddb`)
- `pass2/`: the `.blend` with packed paints, all FBXs, paints and `rocks.json`
- `pass1/`: FBXs, paints and `rocks.json`
- both scenarios
- `tools/compose.py` (pairs, crops, luma stats) and `tools/compare_sheet.py`
- `SHA256SUMS.txt`

Rebuild with `blender -b --factory-startup -P build_veil_field_rocks.py -- <out-dir>`. Pass 1's numbers are listed above.

---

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
