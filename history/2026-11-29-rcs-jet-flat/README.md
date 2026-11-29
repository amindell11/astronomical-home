# Flat-card RCS jet with turning cues, stills (#1785)

Columns: today | lathe pass 2 | flat tilt 0 | flat tilt 30. Roll-jet tilt is measured from vertical, outward.

## How the flat jet is drawn

- One camera-facing card per jet, laid along the jet axis on screen, made from arye's RcsJet_Bands flipbook (0755011).
- Turning cues use phi, the angle between the jet axis and the camera line:
  - length is L·sin(phi), width unchanged, no floor
  - the end cap is a union of ellipses along the axis, each squashed by cos(phi) along it
  - band opacity is multiplied by (1 + 0.8·cos(phi))
- Bands have crisp ~1 px fwidth edges and sRGB colour, with no HDR boost.
- Glow is small and gaussian.
- Each ignition starts on a pop frame: the fullest frame at 1.15×.
- A small hull flash sits at the nozzle.
- Nozzles sit on the hull skin, measured by ray tests against the rendered meshes:
  - Valis top roll sockets: 0.00 u
  - Valis bottom roll sockets: 0.07–0.08 u

## Files

- `rcs-jet-flat-poses-tilt0.png`, `rcs-jet-flat-poses-tilt30.png`, `rcs-jet-flat-poses-all.png`: pose sheets.
- `rcs-jet-flat-pose*.png`: per-pose stills.
- `rcs-jet-flat-game-pose0*.png`, `rcs-jet-flat-game-pose35*.png`: game zoom, with 3× blow-ups.
- `*-vs-tuner.png`: tuner comparisons.

## Findings

- At close-up the end cap reads as turning: concentric rings when level, and a round end opening as the ship banks. At game zoom the cue is subtle.
- Nothing bleeds through the hull. At tilt 30 the underside aft jets show past the wing and pod edges even when level; that is real geometry.
- Brightness is about level with today at close-up. At game zoom today reads whiter, because the flat core is 1–2 px and the cyan swamps it.
- The rim haze is heavier than the tuner's.
- The pop frame is not visible in stills.
