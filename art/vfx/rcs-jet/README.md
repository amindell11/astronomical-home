# RCS jet

The manoeuvring-jet look: the engine flame drawing reshaped into a gas jet (narrow nozzle, wide wispy end).

- `tuner.html` — the live tuner page; `settings.json` — the accepted knob values.
- `bake.js` — writes `profiles.json` (per flicker frame: rim, mid and core radius and the fade along the jet) and two preview sheets.
- The jet is a solid of revolution about its axis, so one profile serves every view: side-on for strafe and turn jets, end-on to tilted for roll jets.
