# RCS puff (prototype)

Candidate looks for the RCS jets in the engine flame's style (#1785). This is a work in progress: arye has narrowed the sketches to `stub` (a short BD2 flame) and `fan` (a three-lobed spurt).

| File | Role |
|---|---|
| `puff.py` | Procedural sketch shapes (`stub`, `puff`, `fan`, `burst`) and a preview renderer. |
| `bake_rcs.py` | Writes band-mask flipbooks for `stub` and `fan` into `prototype/`. |
| `prototype/Rcs_<kind>_Bands.png` | A 4×2 flipbook of 128×128 frames, with the nozzle at the top centre of each frame and the flame pointing down. R, G and B are nested rim, mid and core coverage, the same layout as `EngineFlame_Bands.png`. |
| `prototype/Rcs_<kind>_Glow.png` | The same layout, holding blurred rim coverage. |
| `long.py` | Round 2: long, skinny `stub` and `fan` (arye, 2026-11-29: the first versions were too small to see). It writes `prototype-long/`. |
| `prototype-long/Rcs_<kind>_Bands.png`, `_Glow.png` | A 4×2 flipbook of 64×256 frames (1:4). The flame starts at the frame's top edge, so the quad's top edge belongs at the nozzle. |
