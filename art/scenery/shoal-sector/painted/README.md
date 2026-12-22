# Shoal Homestead paint test

[30-unit comparison](renders/shoal-30u.png) · [9-unit comparison](renders/shoal-9u.png) · [Native render crops](renders/native-crops.png) · [Player-side stencil crops](renders/stencils.png) · [File inventory](changed-files.txt)

The four Blender sources use XY overhead authoring coordinates and link to the same five PNGs through relative paths. The FBXs in `Assets/Visuals/Environment/Scenery/Shoal/Homestead` each contain a centred mesh, one `PaintUV` set and a single `Shoal Homestead Paint` material slot. Map that slot to one shared material.

## DrawnPaint settings

Use `Astronomical/Drawn/Paint`, white Hull Color and white Surface Palette. Use UV scale (1, 1), offset (0, 0), clamp addressing, bilinear or trilinear filtering, mipmaps and a maximum import size of 4096. Select Default texture type for all five maps.

| PNG suffix | Shader property | Import | Intended setting |
|---|---|---|---|
| Base | `_BaseMap` | sRGB on | Painted RGB pigment. Set Base Pigment Dark Mark Strength to 0. |
| Shadow | `_PaintShadowMap` | sRGB off | Red-channel shadow mask, Shadow Depth 0.58. |
| Light | `_PaintLightMap` | sRGB off | Red-channel edge and wear mask, Painted Light 0.48. Light color sRGB #BFAE8E. |
| Ink | `_PaintInkMap` | sRGB off | Red-channel seam and rivet mask, Panel Ink 0.80. Ink color sRGB #231E1D. |
| Emission | `_EmissionMap` | sRGB off | Linear RGB mask for glass and work lamps. Emission color sRGB #FF991F, HDR intensity 0 EV, strength 0.65, Painted Indicator Blend 0. |

Use Light-Driven Hull Paint off, saturation 1, specular 0, Destruction Soot 0. For scene response, start with the wreck deck’s Ambient Strength 0.35, Cast Shadow Darkness 0.96, Shadow Plane Threshold 0.55 and Shadow Transition 0.18. The Blender sheets use a common two-sun light rig. The preview adds the RGB emission mask multiplied by linear tint (1, 0.31855, 0.01370) and strength 0.65 to the lit surface. Unity fog, contours, sector tint and exposure are for the owner’s in-game capture.

## Paint and UVs

ImageGen produced the four-quadrant [source painting](paintings/homestead-swatches.png) from a visual reference board of the warship’s five wreck textures and Shoal Salvage Paint. The ship’s paint record guided the division between deck pigment, primer backs, dark frame and wear around machinery. [Warship paint history](https://github.com/amindell11/astronomical-home/pull/1942)

The generator groups faces by component, source material and dominant projection direction. Each group receives its own atlas rectangle. Small hardware samples a portion of a brush stroke. Broader pieces receive seams and larger colour fields. Additional strokes follow selected service joints, drum seats and torn edges. Curved panels can share pigment within a projection. The bake samples calm fields from the original painting. Projected model edges anchor wear and seam ink. Visibility rays locate overlapping roofs, fittings and deck contact lines. Each glass face gets a dark base, frames, a gradient and a separate RGB emission mask with lit, dim and dark panes. Upward charts carrying lettering orient the image rows toward the player and reserve visible surface for the stencil. A five-pixel chart border reduces bleed. The same chart and placement method can be applied to more pieces and repacked as a batch.

| Piece | Triangles | Measured steel density, 5th percentile / median (px per unit) |
|---|---:|---:|
| Lantern Rock | 31,640 | 47.1 / 56.0 |
| Houseboat | 4,692 | 47.1 / 56.0 |
| Chain Ferry | 10,764 | 47.8 / 56.0 |
| Scrap Bales | 1,872 | 52.5 / 55.9 |

Chart scale is 56 pixels per unit for manufactured surfaces and 15 for rock. The values above use the square root of UV pixel area divided by geometric area, weighted by surface area. Basalt measures 12.3 / 13.8 px per unit at the 5th percentile / median. On Houseboat, 0.045% of surface area falls below 36 px per unit on oblique facets. The other three pieces meet the target on their manufactured surfaces.

## Paint rules for the remaining 26 pieces

- Keep decks and walkways dark iron or brown. Separate adjoining homes with worn sage, warm tan, primer or grey-teal. Keep donor blues near grey in both locale lights.
- Give a large plate one patch of wear where something bears on it. Show primer at hatch rims and exposed corners, polish along walking routes and strap crowns, and darker residue below tanks, vents and engine fittings. Leave uninterrupted pigment between these areas.
- Bake manufactured surfaces at four times the final chart resolution and downsample all five maps together. At 56 px/unit a primary contact is roughly 2–3 texels wide and a secondary seam 1–2. Taper the width along a smooth centreline. Check a circular rim and an oblique edge at native render resolution.
- Start windows in dark brown-amber. Grade each pane toward a darker sill, interrupt a few with a blind or a furnishing, and keep lit, dim and dark interiors. Use the separate additive emission mask and keep bright pigment out of the glass base.

- For basalt, choose connected ledges across neighbouring faces. Use neutral slate for most of the mass, warm olive-grey on about one fifth to one quarter, and darker colours on inward-facing cuts. Bias warm runs toward upward ledges and the inner rim. Grade each major plane, rub the high edge, and ink only a pronounced change of slope. Carry bedding across adjoining faces in world space. Place dust at the actual terrace footprint.
- Divide large decks at load-bearing edges, removable covers and machinery seats. Use straight butt joints and cross joints, restrained plate-to-plate value changes, and rows of fasteners tied to those joints. Reserve one working area for rubbing or grease. Smaller floats need at most one joint or wear strip.

## Rebuild and checks

Run Blender 5.1 in background mode with `--python-exit-code 1 -P homestead_paint.py` from this folder. For the Lantern Rock stone and the Chain Ferry deck, drum and floats, append `-- --stone-and-winch` to update four maps on the existing atlas and preserve stencil pixels. For a complete paint bake on the existing charts, append `-- --maps-only` to write just the PNGs. The atlas painter uses Python on PATH, NumPy, SciPy, Pillow and the Windows Consolas font. Then run `-P paint_views.py` with the same Blender options for the comparisons. The grey sources are the inputs.

The exporter reopens each painted source, freezes its tessellation and applies the Veil/Bastion axis basis before FBX export. Reimport checks compare the vertex positions, triangle count, UV triangle coordinates, material assignment and dimensions. Looking from Blender +Y at the reimport reproduces the authored +Z view. The maximum measured round-trip vertex displacement was 0.000002 units.

## Round nine review

The Coral Sunset and Copper Turquoise captures guided the changes. The west terraces now use dark iron and brown, with sage, tan, primer and faded blue housing. The southeast basalt streak has been removed. The ferry carries a faded C2 on its divided gearbox panel, with a worn ring, oxide face and a separate hub. The freighter has a dark drive section, cool bunk section and lighter stores. The bales have two different sets of offcuts under the binding bands.

After the first additive-light comparison, the revision warmed the amber, strengthened the rubbed drum band and separated the values of the two main bales. At 30 units, mean display luma over the prop silhouettes fell from 54.9 to 49.0 for Lantern Rock, 89.8 to 82.3 for Houseboat, 78.1 to 73.3 for Chain Ferry and 84.0 to 75.6 for Scrap Bales on a 0–255 scale. The warship used the same camera scale and light in both comparisons.

Seven stencil crops were rendered looking at the reimported meshes from the player’s side. The camera roll follows the baseline of each stencil. The old and revised FBXs agree exactly on world vertex positions, winding, triangle indices and split normals. The 4096 atlas, PaintUV layer and material slot are preserved. Scrap Bales uses its already-imported FBX byte-for-byte.

Houseboat’s 14 is small and falls in shadow on the courier bunk. Fine scratches and the difference between individual dim panes largely disappear at game height. The two locale captures predate these fixes. The revised additive comparison was made in Blender.

## Round ten review

The revised paint keeps wear at service points and gives the west district distinct traffic routes, inset grating and darker plate divisions. The donor bunkhouse and freighter cab use grey-teal. Upward basalt facets receive a small lift and a soft crest light. The bale bands and torn ends expose steel through the primer.

The native crops show the smoothed drum ring, gearbox seam and roof contacts. C2 now sits on exposed plate below the service cover. A 17 by 13 grid of player-side sightlines cleared the stencil and its margin on the reimported ferry. In the matched 30-unit render, mean display luma changed by +2.1 for Lantern Rock, −2.8 for Houseboat, −0.5 for Chain Ferry and +1.1 for Scrap Bales on a 0–255 scale. The existing four Blender sources and four FBXs remained byte-identical throughout the paint pass.

## Round eleven review

2,963 of 13,545 basalt faces carry the warm olive-grey, in connected groups of at least five faces. Two dipping beds cross the southeast shoulder. The winch cover and adjoining hull plating use five fitted plate fields apiece. The chain entry and contact ring have local wear, and the drum web carries radial joints. The guide hood and transfer pallet each have one lighter joint.

The 30- and 9-unit sheets include the painted Bastion hangar and Shoal capital warship, the western settlement and the southeast lobe. Each float was also photographed at 9 units for the native crops. A before/after pixel comparison protects the other 3,076 atlas charts, the two affected stencil rectangles and the full emission image.
