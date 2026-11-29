# RCS roll jets, round 2: a puff plume (#1785)

Follows arye's 2026-11-29 05:35 UTC notes on round 1 (`../2026-11-29-rcs-roll-up/`):
- Remove the underside thruster we shouldn't be able to see.
- Make the flame closer to the original particle: hand-drawn, but diffuse and gassy, and wide at the end instead of narrowing to a point.
- Keep the small glow.
- Make the tilted roll flame believable as the same flame.

Columns: **today** | **round 1** (axial-billboard flame + small glow, unchanged) | **round 2** (puff plume). Rows: Vanguard, Valis. Strafe and corner jets in rounds 1 and 2 are the round-2 long stub from `../2026-11-29-rcs-ingame-long/`. Only the roll jets differ.

## Files

- `rcs-rollup-r2-poses-sheet.png`: posed, jets forced to full push. Level, 17.5° and 35° with the roll-in pair lit, then 35° with the roll-back pair lit. The same tiles one by one: `rcs-rollup-r2-{pose0,pose17,pose35,brake35}.png`.
- `rcs-rollup-r2-sweep.mp4`: a slow posed bank sweep, 0° to 35° with the roll-in pair lit, then 35° back to 0° with the roll-back pair lit (5 s each way at 30 fps). Use it to judge the glow-to-plume transition.
- `rcs-rollup-r2-closeup.mp4`, `rcs-rollup-r2-closeup-half-speed.mp4`: the same ships flown live through the round-1 strafe and hard-roll sequence.
- `rcs-rollup-r2-game-zoom-crop.mp4` (1:1 pixels) and `rcs-rollup-r2-game-zoom-full.mp4`: the same flight at the flight camera's base zoom (ortho half-height 15).
- `bank-*.csv`, `RcsRollUpScenario.cs`, `RcsProto.shader` (engine-flame shader plus `_Fade` and `_CoreAlpha`), `compose.py`: data and throwaway tooling.

## How the round-2 roll jet is built

- Six camera-facing hand-drawn gas puffs are spaced along the true jet axis (socket −Y, no cant), the same way the original particles worked.
- Puff diameter grows from 0.11 u at the nozzle to 0.24 u at the end. Opacity falls to 45%, and the white core band fades out over the first 60% of the chain.
- The puffs span 0.52 u along the axis, so the full-length plume reaches about 0.64 u including the end puff. Size scales with push as before: length with push, width with its square root.
- Puff flipbook: eight procedural frames of ragged nested rim, mid and core bands. Each puff picks a new frame 12 times a second.
- End-on, the puffs stack into one round glow the size of the wide end. Banked, they spread into a short cone L·sin(bank) long with unchanged width. There is no crossfade and no separate glow or puff.
- Underside roll jets (flame pointing away from the camera) are not drawn at all, glow included.
- Depth is real, with no lift toward the camera. Valis's level glow is partly hidden under its wing root.

## What this does not claim

Scripted pilot, not a playtest. The overlapping puffs show faint stacked rim edges ("onion rings") at close zoom. Fewer, more ragged puffs, or puffs drawn without the rim band, would soften that.
