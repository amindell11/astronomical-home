# Bastion props round 4b: buoy A's pennant and the half slab (2026-11-29)

Two rebuilds after the owner's pins on the round 4 combined sheet: buoy A's flag ("this flag sucks", "i just dont like that one striped flag") and the half slab's face ("this wall sucks"). Everything else in `blockout/bastion-fable-r4-props/` stands.

- `sheets/buoy-a-before-after.png`, `sheets/half-slab-before-after.png`: concept, round 4, round 4b, then the new version straight down, underside, tilted as placed and at game size.

## What changed

- **Buoy A's pennant.** The candy-striped strip is gone. It is a ragged red cloth pennant on a short crossbar with a slack line, drooping, rippled enough that the folds change the shading, torn into three tongues at the fly end, with two bone bars painted on. It is shorter than before.
- **Half slab.** It was one flat red panel between two pylons. It is now a thick dark core bitten along the top, with separate armour plates layered on both faces (red, oxblood, bone), each with its own broken outline, so the core and the plate edges show. Bone cap pieces sit on the unbroken parts of the top. The end blocks are chunkier and no longer match: one has a heavy collar, the other a smaller block stacked on it. Three slack cables hang underneath beside the pipe and lamps.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r4b.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> buoy-a half-slab
python scripts/bastion_fable_r4b_sheet.py <out dir> <sheets dir> ../../concepts/r2-bastion-props/out ../bastion-fable-r4-props/renders
```

Runs on top of `../../bastion-fable-r4-props/scripts/bastion_fable_r4.py`. Pass the two tags; a run with no tags would also try to render the round 4 vignette.
