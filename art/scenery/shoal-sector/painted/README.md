# Shoal Homestead paint test

[30-unit comparison](renders/shoal-30u.png) · [9-unit comparison](renders/shoal-9u.png) · [File inventory](changed-files.txt)

The four Blender sources use XY overhead authoring coordinates and link to the same five PNGs through relative paths. The FBXs in `Assets/Visuals/Environment/Scenery/Shoal/Homestead` each contain a centred mesh, one `PaintUV` set and a single `Shoal Homestead Paint` material slot. Map that slot to one shared material.

## DrawnPaint settings

Use `Astronomical/Drawn/Paint`, white Hull Color and white Surface Palette. Use UV scale (1, 1), offset (0, 0), clamp addressing, bilinear or trilinear filtering, mipmaps and a maximum import size of 4096. Select Default texture type for all five maps.

| PNG suffix | Shader property | Import | Intended setting |
|---|---|---|---|
| Base | `_BaseMap` | sRGB on | Painted RGB pigment. Set Base Pigment Dark Mark Strength to 0. |
| Shadow | `_PaintShadowMap` | sRGB off | Red-channel shadow mask, Shadow Depth 0.58. |
| Light | `_PaintLightMap` | sRGB off | Red-channel edge and wear mask, Painted Light 0.48. Light color sRGB #BFAE8E. |
| Ink | `_PaintInkMap` | sRGB off | Red-channel seam and rivet mask, Panel Ink 0.80. Ink color sRGB #231E1D. |
| Emission | `_EmissionMap` | sRGB off | Grayscale glass and work-lamp mask. Emission color sRGB #FFBA69, strength 1.0, Painted Indicator Blend 0. |

Use Light-Driven Hull Paint off, saturation 1, specular 0, Destruction Soot 0. For scene response, start with the wreck deck’s Ambient Strength 0.35, Cast Shadow Darkness 0.96, Shadow Plane Threshold 0.55 and Shadow Transition 0.18. The Blender sheets use a common two-sun light rig and material preview of the five channels. Unity fog, contours, sector tint and exposure are for the owner’s in-game capture.

## Paint and UVs

ImageGen produced the four-quadrant [source painting](paintings/homestead-swatches.png) from a visual reference board of the warship’s five wreck textures and Shoal Salvage Paint. The ship’s paint record guided the division between deck pigment, primer backs, dark frame and wear around machinery. [Warship paint history](https://github.com/amindell11/astronomical-home/pull/1942)

The generator groups faces by component, source material and dominant projection direction. Each group receives its own atlas rectangle. Small hardware samples a portion of a brush stroke. Broader pieces receive seams and larger colour fields. Additional strokes follow selected service joints, drum seats and torn edges. Curved panels can share pigment within a projection. The bake derives shadow, light and ink from the source painting, adds edge and contact marks, and writes the glass and fixture indicators to a separate emission channel. A five-pixel chart border reduces bleed. The same chart and placement method can be applied to more pieces and repacked as a batch.

| Piece | Triangles | Measured steel density, 5th percentile / median (px per unit) |
|---|---:|---:|
| Lantern Rock | 31,640 | 47.1 / 56.0 |
| Houseboat | 4,692 | 47.1 / 56.0 |
| Chain Ferry | 10,764 | 47.8 / 56.0 |
| Scrap Bales | 1,872 | 52.5 / 55.9 |

Chart scale is 56 pixels per unit for manufactured surfaces and 15 for rock. The values above use the square root of UV pixel area divided by geometric area, weighted by surface area. Basalt measures 12.3 / 13.8 px per unit at the 5th percentile / median. On Houseboat, 0.045% of surface area falls below 36 px per unit on oblique facets. The other three pieces meet the target on their manufactured surfaces.

## Rebuild and checks

Run Blender 5.1 in background mode with `--python-exit-code 1 -P homestead_paint.py` from this folder. The atlas painter uses Python on PATH, NumPy, Pillow and the Windows Consolas font. Then run `-P paint_views.py` with the same Blender options for the comparisons. The grey sources are the inputs.

The exporter reopens each painted source, freezes its tessellation and applies the Veil/Bastion axis basis before FBX export. Reimport checks compare the vertex positions, triangle count, UV triangle coordinates, material assignment and dimensions. Looking from Blender +Y at the reimport reproduces the authored +Z view. The maximum measured round-trip vertex displacement was 0.000002 units.

After the first comparison, the second pass lowered the amber window intensity, added bearing-seat ink and wear to the ferry, and differentiated steel straps, donor plate and primer on the bales. Houseboat still reads mostly through its window strip at game height. The bales show their layered paint best at 9 units. The west district still repeats some edge-wear motifs more often than the illustrated warship.
