# Shoal wreck props at fighter scale

[Open the six-prop Blender lineup](blend/shoal-prop-lineup.blend) to orbit the models together. Each white Vanguard is 2 units long. Both comparison sheets use the same number of pixels per unit across all six panels. Spans use the longest axis of the complete model, including loose pieces.

[Oblique comparison](renders/fighter-scale.jpg) · [Overhead comparison](renders/fighter-scale-overhead.jpg) · [Original paintings](../concepts/props/shoal-props.jpg)

| Model | Blender scene | Fitted view |
| --- | --- | --- |
| Folded radiator | [Open](blend/radiator.blend) | [Render](renders/radiator.png) |
| Jammed cargo lift | [Open](blend/lift.blend) | [Render](renders/lift.png) |
| Broken mirror cradle | [Open](blend/mirror.blend) | [Render](renders/mirror.png) |
| Lifeboat rack | [Open](blend/lifeboats.blend) | [Render](renders/lifeboats.png) |
| Salvage capstan | [Open](blend/capstan.blend) | [Render](renders/capstan.png) |
| Coolant receiver | [Open](blend/receiver.blend) | [Render](renders/receiver.png) |

Each individual file contains an editable prop collection and a separate fighter reference. Append the named prop collection to place it in another Blender scene.

To rebuild one model from this directory, run `blender -b -P scripts/build.py -- mirror` with Blender 5.1, substituting the name of any model script. Once all six have been built, run `blender -b -P scripts/lineup.py` for the combined scene and `python scripts/sheet.py` for the comparison sheets.

## Hangar bay and turbine

The [flight-scale scene](blend/flight-scale.blend) and its [render](renders/flight-scale.png) show the pair around one unscaled Vanguard. The overhead orthographic view spans 53.33 by 30 units at 16:9, matching FlightCamera.asset at base zoom. The hangar spans 17.4% of this frame width and the turbine spans 19.1%. Run scripts/flight-scale.py in Blender after rebuilding both models.

The [common-scale comparison](renders/hangar-turbine-scale.jpg) shows both approved designs beside the same Vanguard. The [overhead view](renders/hangar-turbine-overhead.jpg) uses the same scale across both panels.

| Model | Longest dimension | Blender scene | Render |
| --- | --- | --- | --- |
| Hangar bay | 9.90 units (5.0 Vanguard lengths) | [Open](blend/hangar.blend) | [Fighter approaching the threshold](renders/hangar-approach.png) |
| Turbine and generator | 12.92 units (6.5 Vanguard lengths) | [Open](blend/turbine.blend) | [Oblique](renders/turbine.png) |

The compact hangar has a straight, clear passage 4.30 units wide and 1.72 high from its mouth to its torn stern. The fighter measures 1.30 units across the wings. Rebuild these models with the same build script using `hangar` or `turbine`. Running `blender -b -P scripts/hangar-clearance.py` checks the passage against the solid meshes and renders the approach. The [approved paintings](../concepts/props/revision-3/review.jpg) also show the chain ferry, which was dropped during review.
