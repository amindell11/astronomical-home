# Shoal sector scenery

Thirty crew-scale scenery pieces for the Shoal sector of Astronomical. The kit ranges from working settlements and mine plant to loose cargo and salvaged capital-ship sections. Each named Blender source links to its group’s five shared DrawnPaint maps. Each FBX has one material slot and one UV set, `PaintUV`. One authoring unit equals one Unity unit. The player sees Blender +Z in the source and +Y after FBX reimport.

## Roster

| Texture prefix | Pieces | FBX slot | Atlas | Chart scale (px/unit) |
|---|---|---|---:|---|
| `Shoal_Homestead` | 01 Lantern Rock, 14 Houseboat, 18 Chain Ferry, 31 Scrap Bales | Shoal Homestead Paint | 4096 | 56 metal, 15 basalt |
| `Shoal_Homes` | 02 Meeting Hall, 03 Hab Rock A, 04 Hab Rock B, 05 Hab Rock C, 06 Grow Terrace, 07 Play Yard | Shoal Homes Paint | 4096 | 52 metal, 14 basalt |
| `Shoal_Mining` | 08 Headframe Rock, 09 Ore Sorter Barge, 10 Drill Rock A, 11 Drill Rock B, 12 Ore Drum String | Shoal Mining Paint | 4096 | 56 metal, 14 basalt |
| `Shoal_SmallCraft` | 13 Scrap Hauler, 15 Tug, 16 Ore Skiff, 26 Lantern String, 27 Buoy A, 28 Buoy B, 29 Crew Banner, 30 Netted Cargo | Shoal Small Craft Paint | 2048 | 56 |
| `Shoal_Wrecks` | 19 Peel-open Berth, 20 Rib-cage Hulk, 21 Hull Fragment A, 22 Hull Fragment B, 23 Hull Fragment C, 24 Hull Fragment D, 25 Tank Cluster | Shoal Wrecks Paint | 4096 | 56 |

The grey sources and authoritative dimensions and triangle counts are under [blockout](../blockout/manifest.json). The FBXs and PNGs live together in `src/Asteroids3D/Assets/Visuals/Environment/Scenery/Shoal/Homestead/`. Assign each set's slot to its shared material on import.

## DrawnPaint settings

Use `Astronomical/Drawn/Paint` with white Hull Color and Surface Palette, UV scale (1, 1), offset (0, 0), clamp addressing, trilinear filtering and mipmaps. Set the maximum import size to the delivered atlas size. All five textures use Default texture type.

| PNG suffix | Property | Color space | Setting |
|---|---|---|---|
| Base | `_BaseMap` | sRGB | Base Pigment Dark Mark Strength 0 |
| Shadow | `_PaintShadowMap` | Linear | Shadow Depth 0.58 |
| Light | `_PaintLightMap` | Linear | Painted Light 0.48, tint sRGB #BFAE8E |
| Ink | `_PaintInkMap` | Linear | Panel Ink 0.80, tint sRGB #231E1D |
| Emission | `_EmissionMap` | Linear RGB | sRGB #FF991F, 0 EV, strength 0.65, Painted Indicator Blend 0 |

Use Light-Driven Hull Paint off, saturation 1, specular 0 and Destruction Soot 0. The approved scene response uses Ambient Strength 0.35, Cast Shadow Darkness 0.96, Shadow Plane Threshold 0.55 and Shadow Transition 0.18.

## Art rules

- **Game scale.** Judge the overhead outline and value split at a 30-unit vertical field. Use 9 units for joins, wear and lettering. Check both locale lights beside a finished Shoal piece. Keep housings brighter than their decks, with subdued sage, warm tan, primer and grey-teal donor coats. Offset a few donor pieces in an otherwise consistent run.
- **Construction.** Give a large surface fitted plates and a calm centre. Run straight butt and cross joints to a frame, opening or removable cover. Place fasteners and contact ink at those joints. Polish working routes and load seats and put grime below the machinery that produces it. Avoid repeating one wear motif across independent plates.
- **Linework.** Collect the surface charts from the geometry and fit long, inclined side faces along their own axes. Keep five final texels of gutter. Bake manufactured surfaces at four times their final chart resolution and downsample the maps together. Primary contacts span about 2–3 texels at 56 px/unit and secondary lines about 1–2. Use a soft light just inside a hard recess. [Source painting](paintings/homestead-swatches.png)
- **Stone and ore.** Keep slate and warmer olive-grey in connected runs of ledges. Grade large planes, darken hollows, rub high edges and ink only major breaks. Carry strata across facets in world space. Show dust at the actual deck or plant footprint. Ore is rust-red with ochre fracture faces. Coarse fragments lodge behind flights, fines gather at skirts and the sliding lane rubs to steel.
- **Crew equipment.** Keep domestic glass dark brown-amber in Base. Vary the gradient, frame, blind and occupancy. Use additive emission for lamps and windows. Expose enough real glass to the player-side camera. Tint only the active reflector. Keep signs on open surfaces and check the whole stencil on the reimported FBX. HALL reads square to its forward hold plate.
- **Small props.** Use the real sling to describe the cargo net. Keep crate panels free of a baked diamond contact pattern. Distinguish loads through lids, fabric, straps and values. Put short running stitches on cloth patch edges and concentrate fraying at one damaged hem. Check lamp output and rope stability at native game height.
- **Wrecks.** Keep the intact coat on the broad outer sheet. Show exposed primer, a narrow intermittent steel lip and local oxide running back from the actual break. Leave dark mechanical spaces and brown frame webs behind the skin. Use lighter rubbed flanges, bolted splices and load contacts to keep the rib and keel legible. Separate active dock paths and amber launch panes from the old shell. Let a broken stripe end at the geometry. [Capital warship paint reference](https://github.com/amindell11/astronomical-home/pull/1942)

## Build and review

Run Blender 5.1 from this folder. Python on PATH needs NumPy, SciPy and Pillow. The scripts use the Windows Consolas and Segoe UI fonts. Use the group keys `homestead`, `homes`, `mining`, `smallcraft` and `wrecks`.

```text
blender -b --factory-startup --python-exit-code 1 -P homestead_paint.py -- --group wrecks
blender -b --factory-startup --python-exit-code 1 -P paint_views.py -- --group wrecks
```

A full group build reads its grey sources, packs a shared atlas, writes the painted sources and maps, then exports and reimports each FBX. Checks cover world size, player-facing axes, triangle count, UV triangle coordinates and material assignment. Group selection and asset names live in [paint_groups.py](paint_groups.py).

Use `--maps-only` with the group to check fresh packing against the saved UVs before writing maps. Pair it with `--stone-and-winch` to run that check for the Homestead retouch. For surgical edits on an existing layout, Homestead supports `--stone-and-winch`, Homes supports `--homes-finishes` and `--hall-correction`, and Small Craft supports `--craft-repairs`. The last command preserves the existing lamp UVs, clears the redundant housing emission, and repaints the cloth and crates. A full build may repack charts after a geometry edit. Use the checked-in grey sources for the raised worklight heads and cleaned ledges.

If earlier grey layouts are generated again, inspect sockets, spoil, buried lips and both skins at cutters and fittings. Run `blender -b --factory-startup --python-exit-code 1 -P mining_benches.py` for the three mining rocks. Append `-- --small-craft` or `-- --wrecks` for those groups. It trims covered portions only, validates the result before replacing the source and updates the manifest. Its planning step uses Shapely 2.1 or later in system Python. [Habitat bench audit and cleanup record](renders/homes/terrace-audit.md)

## Variants

[variants.py](variants.py) rearranges painted parts into sibling pieces, so two neighbours need not be the same model. Parts keep their UVs and share the group's atlas; nothing is repainted. Sizes and triangle counts are in [variants.json](variants.json).

| Group | Variants | Use |
|---|---|---|
| `smallcraft` | Tow Cable | Tow and mooring line, 14 units long. Scale it along its length only, and end it on something at both ends |
| `smallcraft` | Ore Skiff Empty, Ore Skiff Box, Scrap Hauler Empty, Scrap Hauler Boxes, Cargo Stack, Freight Container | Craft before and after loading, and mixed cargo |
| `mining` | Open Carrier | Bare frame: a jetty, or a rack to strap stock to |
| `mining` | Ore Carrier A, B, C | Single ore wagons with different loads. Couple them into trains |
| `homestead` | Houseboat Rust, Sage, Tan, Scrap Barge, Scrap Bale, Scrap Bale Row | Lantern Rock homes or bales on the houseboat hull, and part-used bales |
| `wrecks` | Tank, Tank Pair | Part-used tank stock |
| `homes` | Grow Terrace B, C | Growing gear on the Hab Rock A and C stones |

```text
blender -b --factory-startup --python-exit-code 1 -P variants.py -- --group mining
```

Rebuild a group's variants after repacking its atlas or changing one of its painted sources.

## Inspection sheets

The sheets use orthographic Blender previews. The two locale rigs approximate the in-game directional lights, shadow response and exposure. Unity supplies the final fog and post-processing.

| Set | Game height | Close view and checks |
|---|---|---|
| Homestead | [Overhead](renders/shoal-30u.png) | [Warship and Bastion comparison](renders/shoal-9u.png) |
| Homes | [Coral Sunset](renders/homes/CoralSunset-30u.png) | [Copper Turquoise](renders/homes/CopperTurquoise-9u.png), [geometry and markings](renders/homes/verification.md) |
| Mining | [Coral Sunset](renders/mining/CoralSunset-30u.png) | [Copper Turquoise](renders/mining/CopperTurquoise-9u.png), [native wear](renders/mining/native-details.png), [headframe](renders/mining/headframe.png), [checks](renders/mining/verification.md) |
| Small Craft | [Coral Sunset](renders/small-craft/CoralSunset-30u.png) | [Copper Turquoise](renders/small-craft/CopperTurquoise-9u.png), [lamp and net proof](renders/small-craft/game-detail.png), [checks](renders/small-craft/verification.md) |
| Wrecks | [Coral Sunset](renders/wrecks/CoralSunset-30u.png) | [Copper Turquoise](renders/wrecks/CopperTurquoise-9u.png), [hulk anatomy](renders/wrecks/hulk.png), [final verification](renders/wrecks/verification.md) |
