# Shoal scenery paint

| Atlas | Pieces | Material slot | Chart scale, metal / basalt |
|---|---|---|---|
| `Shoal_Homestead` | Lantern Rock, Houseboat, Chain Ferry, Scrap Bales | `Shoal Homestead Paint` | 56 / 15 px per unit |
| `Shoal_Homes` | Meeting Hall, Hab Rocks A–C, Grow Terrace, Play Yard | `Shoal Homes Paint` | 52 / 14 px per unit |
| `Shoal_Mining` | Headframe Rock, Ore Sorter Barge, Drill Rocks A and B, Ore Drum String | `Shoal Mining Paint` | 56 / 14 px per unit |
| `Shoal_SmallCraft` | Scrap Hauler, Tug, Ore Skiff, Lantern String, Buoys A and B, Crew Banner, Netted Cargo | `Shoal Small Craft Paint` | 56 px per unit throughout |

Each set uses five maps. Small Craft fits in 2048 × 2048. Homestead, Homes and Mining use 4096 × 4096. A painted Blender file retains the named grey meshes in authoring coordinates and links to its maps with relative paths. Its centred FBX has one `PaintUV` set and one material slot. The exported player side faces +Y on Blender FBX reimport. The owner assigns the shared material in Unity.

[Approved Homestead at game height](renders/shoal-30u.png) · [Homes in Coral Sunset](renders/homes/CoralSunset-30u.png) · [Homes in Copper Turquoise](renders/homes/CopperTurquoise-30u.png) · [Homes measurements and frozen-file hashes](renders/homes/verification.md) · [Terrace audit of all 30 pieces](renders/homes/terrace-audit.md)

## DrawnPaint material

Use `Astronomical/Drawn/Paint`, white Hull Color and Surface Palette, UV scale (1, 1), offset (0, 0), clamp addressing, trilinear filtering, mipmaps and a maximum import size of 4096. Use Default texture type.

| Map | Shader property | Import | Setting |
|---|---|---|---|
| Base | `_BaseMap` | sRGB | Base Pigment Dark Mark Strength 0 |
| Shadow | `_PaintShadowMap` | Linear | Shadow Depth 0.58 |
| Light | `_PaintLightMap` | Linear | Painted Light 0.48, tint sRGB #BFAE8E |
| Ink | `_PaintInkMap` | Linear | Panel Ink 0.80, tint sRGB #231E1D |
| Emission | `_EmissionMap` | Linear RGB | Tint sRGB #FF991F, 0 EV, strength 0.65, Painted Indicator Blend 0 |

Use Light-Driven Hull Paint off, saturation 1, specular 0 and Destruction Soot 0. Match the approved scene response with Ambient Strength 0.35, Cast Shadow Darkness 0.96, Shadow Plane Threshold 0.55 and Shadow Transition 0.18.

## Painting rules

- **Silhouette and value.** Keep the broad planes quiet. Place warm tan, worn sage, primer and faded grey-teal housing above darker iron decks. Compare occupied shells against Lantern Rock in both locale lights. A shared hall can read through an entrance accent and better-kept surfaces. Give neighbouring households different main coats and different balances of warm and cool stone.
- **Deck construction.** Run straight cross joints and butt joints from load-bearing edges to removable covers or machinery seats. Give adjacent plates modest value differences and put fasteners alongside their joints. Carry foot wear along an actual access route. Reserve grating for service paths, grease for moving contacts and rubbed steel for strap crowns or load seats.
- **Ink and wear.** Sample the calm fields of the [source painting](paintings/homestead-swatches.png). Place one worn area on a large plate at an exposed corner, hatch, vent, threshold or fitting. Primary contacts span about 2–3 final texels at 56 px/unit, secondary lines about 1–2. Bake manufactured charts at four times their final resolution, then downsample the five maps together. Inspect curves and diagonal edges at native view size. [Warship paint reference](https://github.com/amindell11/astronomical-home/pull/1942)
- **Stone.** Use connected slate and olive-grey runs. Favour upward benches and inner rims for the warmer material, and inward cuts for the darker tone. The household's geology can shift the warm fraction. Grade each major plane, rub its high edge, ink pronounced breaks and carry strata across adjoining faces in world space. Place dust or soot at the terrace footprint. Keep inhabited modules brighter than their rock.
- **Glazing and planting.** Paint occupied glazing deep brown-amber with a soft gradient, a darker sill and a frame. Vary the rooms between lit, dim and dark. Add a blind or a furnishing in only a few panes. Use warm additive emission. Grow glazing shows muted leaf clusters and planting channels through subdued reflections; the separate work lamps carry the glow.
- **Markings.** Reserve exposed player-facing surface for the full lettering and a margin. Orient UV image rows for the viewing side and read the stencil on a reimport. On the play sling, weather the court markings onto the cords and put small chalk drawings on collar plates; preserve the open holes.

- Before painting a mining or habitation bench, inspect the saved meshes along both lips of the cut. The old quarry recipe emitted drill sockets, loose spoil and partly buried nose pieces. Keep a fitting when its shape, material and attachment identify its job at game height. Cross-check the cut faces of overlapping rocks because a shared Boolean cutter can leave two skins at precisely the same depth. Preserve the visible plane and its UVs when trimming the covered skin. [Affected sources and exact cleanup](renders/homes/terrace-audit.md)
- For a communal deck, fit stock to thresholds, hatch ends, shoulder caps and service aisles. Change value between adjacent plates and put contact and foot wear on the path that connects the entrance, benches, stage and games area. Keep the seating and galley warmer. Give a public sign enough open plate for the whole word and set its player-side baseline square to its own deck. The HALL baseline follows the forward hold floor, while W4 follows its slanted wharf.
- Court markings are pigment with a crisp edge. Break the paint with local chips and scuffs. On a net, colour the length of the actual cord and carry the stroke over the crossing strand at each knot. Put drawings and faded donor colours on the collar plates. Vary plant density at bed and clump scale and leave a worked section showing cut stems.

## Mining

[Coral Sunset at 30 units](renders/mining/CoralSunset-30u.png) · [Copper Turquoise at 9 units](renders/mining/CopperTurquoise-9u.png) · [Winder, shaft and chute](renders/mining/headframe.png) · [Export checks and frozen-file hashes](renders/mining/verification.md)

Use the same oxide-brown ore with ochre fracture faces through the cut, core rack, screen, discharge belts and drum mouths. Larger fragments accumulate behind the coarse flights; fines gather against the side skirts. Let the loaded centre wear back to bare steel. Group grease at bearing seats and rust around loaded joints. Limit safety mustard to moving equipment and hazard guards. The shaft collar, guides and winder need their own values at game height. Keep fresh cut rock lighter than the outer basalt.

The three cleaned grey mining sources and the manifest are the production inputs. If they are regenerated from the original quarry recipe, run `mining_benches.py` in Blender background mode before UV collection. It removes the named quarry dressing and clips only overlapping surfaces across intersecting basalt bodies. The clipping plan uses Shapely 2.1 or later in the system Python.

## Small craft and filler

[Coral Sunset at 30 units](renders/small-craft/CoralSunset-30u.png) · [Copper Turquoise at 9 units](renders/small-craft/CopperTurquoise-9u.png) · [Lamps and net at native game height](renders/small-craft/game-detail.png) · [Export checks and frozen-file hashes](renders/small-craft/verification.md)

Give each object a readable split before adding close wear. A ship can separate cab, load and drive by value. Use different donor coats and exposed cut steel on the hauler beams. The tug takes its strongest abrasion on its pushing pads and its mustard paint on towing equipment. Ore Skiff uses the mining pigment and ochre fracture faces.

Keep lens Base dark and control each work light through its RGB emission mask. Buoy A has a guarded, working Fresnel beacon. Buoy B has a directional aerial and recorder. The cloth field, stitched patch, worn hems and homemade crew mark are painted onto the existing stiff banner support. Let the cargo sling geometry define the diamond pattern. Check its broad rope value against the underlying bundles at two camera offsets. If rebuilding the small craft from earlier grey layouts, run `mining_benches.py -- --small-craft` in Blender background mode to replay the narrow contact cleanup.

## Group builds

Run from this directory with Blender 5.1 and Python on PATH. The atlas painter uses NumPy, SciPy, Pillow and the Windows Consolas font. Select the group explicitly.

```text
blender -b --factory-startup --python-exit-code 1 -P homestead_paint.py -- --group homes
blender -b --factory-startup --python-exit-code 1 -P paint_views.py -- --group homes
```

The group selects the manifest IDs, texture prefix and FBX slot in [paint_groups.py](paint_groups.py). Build and review Mining with `--group mining`. Build and review the ships and filler with `--group smallcraft`. This key writes `Shoal_SmallCraft` maps and the `renders/small-craft/` sheets. The remaining group key is `wrecks`. Each has its own atlas. The separate `homestead` key identifies the approved four-piece set.

The generator projects faces by material and dominant axis, packs the chart rectangles with five-texel gutters, and lowers the manufactured chart scale uniformly if needed. Use `--homes-finishes` with the Homes group to retouch the hall, crops and play sling in their existing UV rectangles. For the straight HALL stencil and the shoulder coatings alone, `--group homes --hall-correction` updates the existing textures without saving a source or exporting a mesh. The Homes atlas retains five-texel gutters and the vacant charts of deleted bench dressing. A complete build packs fresh rectangles from the grey sources. Use `--maps-only` only when that packing matches the source UVs. Homestead also supports `--stone-and-winch` for its selective four-map pass.

The exporter reopens the painted sources and freezes their triangulation. Its reimport checks vertex positions, triangle and UV triangle counts, UV coordinates, dimensions, axes and material assignment against the source and manifest. The group reviews compare 30-unit and 9-unit fields beside the warship, Bastion hangar and Lantern Rock. Blender uses the locale light directions, colours and relative strengths, with exposure and fill approximated from the approved captures. The backdrop uses the locale sky paintings. Unity applies the final cel lighting, fog and post-processing.
