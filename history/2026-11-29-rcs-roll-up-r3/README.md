# RCS roll jets, round 3: banded puff plume (abandoned)

Abandoned partway on 2026-11-29 around 05:56 UTC. arye switched the roll-jet look to an RCS Jet Tuner page built on the `art/vfx/engine-flame` generator with a flaring profile. This folder holds what existed when the work stopped. There is no composed pose sheet and no clip.

What round 3 tried, building on round 2 (`../2026-11-29-rcs-roll-up-r2/`):
- **One outline per band.** The puffs are drawn per band instead of per puff: every puff's rim first, then every mid, then every core. Each band pass writes its own stencil level (`RcsBand.shader`: ReadMask/WriteMask 96, Comp Greater, refs 32/64/96, render queues 3100/3101/3102). So each pixel takes each band once, and the union shows a single outline and a single core instead of round 2's stacked rings.
- **Wider and gassier.** The plume widens to 0.34 u at the end (0.11 u at the nozzle). Each puff jitters sideways by a small amount re-rolled at 12 fps, the outlines are raggeder procedural shapes, and the last puff is broken and wispy. It keeps round 2's true 3D axis, its length, and the rule that underside jets are not drawn.

## Files

- `r3chk-pose35-vanguard.png`, `r3chk-pose35-valis.png`: zoomed crops at 35° bank, roll-in pair lit, round 2 on the left and round 3 on the right.
- `r3chk-pose0.png`, `r3chk-brake35.png`: zoomed crops of the same comparison at level and at 35° with the roll-back pair lit.
- `r3chk-pose0-full.png`, `r3chk-pose35-full.png`: the full frames.
- `RcsRollUpScenario.cs`, `RcsBand.shader`, `RcsProto.shader`: the throwaway scenario and shaders as they stood.

These are from a mid-iteration run. The last fix (to the core band) was still capturing when the work stopped, so these stills predate it.
