# Apsis

`Apsis.blend` holds the editable split-ring hull, live X mirrors, four sockets and packed reference views. `lock.json` records the geometry fingerprint. Each wing has five separate plates on a continuous rail.

`PaintUV` uses a 4096-square atlas. The source charts occupy the lower half and the Mirror modifiers reflect them into the upper half. The visible canopy joins across the centreline. Signed paint space gives each side its own brush and lighting.

`palettes.json` defines eight linear-sRGB regions. `ship_paint` uses `paint.json` and the Crimson brush tile to draw the plate shadows, bright rims and inset ink. The aqua lenses and engine core share the emission mask. The canopy reflection is painted into `layers/Light.png` and `layers/Shadow.png`. Keep `layers/baseline/` alongside the masks so the reflection survives another bake.

`breakup.json` sets motion for nine sections. Core holds the spine and engine housing. Cockpit and Engine separate along the centreline. On each side, ForeArc carries the talon and two forward plates, AftArc carries the vented plate and fin, and Pod carries the rail, braces and light pod.
