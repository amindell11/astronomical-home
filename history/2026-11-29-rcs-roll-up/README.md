# RCS roll jets fired straight up and down (#1785)

arye's ruling, 2026-11-29: the roll jets use the same long, skinny flame as the strafe jets, fired straight up or down along the jet axis, so they show mostly while the ship is banked. arye then added a camera-facing puff so a jet still reads when it points at the camera, and asked for the underside flame to be drawn in true depth (hidden where the hull would hide it, poking out where it would) so socket placement can be tuned per ship afterwards.

Columns in every still and clip: **today** (main, roll flames canted ~38° outboard) | **flame + small glow** | **flame + puff**. Rows: Vanguard, Valis. The non-roll jets in the two new columns are the round-2 long stub (`history/2026-11-29-rcs-ingame-long`).

## Files

- `rcs-rollup-poses-sheet.png`: posed close-ups, ships held at a set bank with jets forced to full push. Level (0°), mid-bank (17.5°) and max bank (35°) with the roll-in pair lit, then 35° with the roll-back pair lit (the pair that fires when the ship returns to centre). The same tiles one by one: `rcs-rollup-{pose0,pose17,pose35,brake35}.png`.
- `rcs-rollup-closeup.mp4` (real time) and `rcs-rollup-closeup-half-speed.mp4`: the same ships flown live by a scripted pilot. Strafe right held 1.6 s, release, strafe left held 1.6 s, release, ten 0.4 s hard roll reversals, release.
- `rcs-rollup-game-zoom-crop.mp4`: the same flight at the flight camera's base zoom (ortho half-height 15), cropped to the ships at 1:1 pixels. `rcs-rollup-game-zoom-full.mp4`: the whole 1080p frame at half size.
- `bank-closeup.csv`, `bank-game-zoom.csv`: per frame, each ship's bank angle and how many roll jets are lit.
- `RcsRollUpScenario.cs`, `RcsProto.shader`, `compose.py`: the throwaway scenario, the flame shader with a fade knob (the engine-flame shader plus `_Fade`), and the still/clip composer.

## How the new roll flame is drawn

- The flame axis is exactly the socket's −Y. The canted `RcsJet` child is hidden; nothing in the prefab changed.
- It is an axial billboard: the quad's long side stays on the jet axis, and the quad turns about that axis to face the camera. Its projected length is L·sin(angle between the axis and the view), with L = 0.62 u, the strafe jets' full length.
- It fades out as that projected length passes through 15% of full (10%–20% band), which is a bank of about 9°.
- A camera-facing glow sits at the nozzle and is always drawn while the jet is lit, lifted 0.25 u toward the camera so its own hull doesn't hide it. In the puff column it is a 0.42 u lobed burst at level that shrinks to the 0.24 u glow by half the flame's length.
- Depth is real: the flame of an underside jet is hidden by the hull wherever the hull covers it.

## Measurements

- Camera: orthographic, looking straight down the play-plane normal (Main Camera prefab: `orthographic: 1`, 90° about X; the capture view logged 0° tilt). So projected length is exactly L·sin(bank).
- Max bank: 35° on every combat hull (`ShipBase.prefab` `maxBankAngle: 35`). Holding full strafe, Vanguard overshoots to 37° and settles at 35°; Valis settles at 35° with no overshoot.
- Typical bank during hard rolling (0.4 s reversals): mean |bank| 18° (Vanguard) and 20° (Valis).
- When the roll jets are lit:
  - Rolling in from level: Vanguard from about 2° to 37°, Valis from about 7° to 28°.
  - Rolling back to centre: Vanguard on 73 of 163 frames, from 33° down to about 0°. Valis on 23 of 163, from about 28° down to 7°: its gentler push drops under the 25% firing threshold sooner.
  - Hard rolling: lit on 199 of 200 frames (Vanguard) and 144 of 200 (Valis). The median bank while lit is 18° and 16°, a projected flame of about 30% of full, about 7 px at base zoom in 1080p.
- Direction: rolling in, both lit flames project outboard, past the flanks. Rolling back, they project inboard: the near-side flame lies across the top of the hull and the underside one is mostly hidden.

## What this does not claim

Scripted pilot, not a playtest. Posed stills force all of one pair to full push, which live flight rarely holds. The puff texture is procedural and still reads a little like a starburst.
