# Bastion small props, concept round 2 (2026-11-29)

The owner's verdict on the Blender-only props (`blockout/bastion-fable-r3-props/`): "clearly RTS or tower defense assets", they "need a bit more story and energy", the game must not feel too top-down, and the clan emblem should be paint, not geometry. This round redraws the same props as concepts first, with the round 3 renders as the baseline.

8 images from Codex image generation, one per prompt: seven prop sheets with three or four variants each, and one vignette. Every run got `refs/style-bastion.png` (our stations in Bastion dress), `refs/scale-combat.png` (an in-game frame for scale), and the round 3 render of that prop (`refs/r3-*.png`).

- `out/p1-approach-buoys.png` to `out/p7-slab-bits-relay.png`: the prop sheets.
- `out/p8-vignette.png`: the props round a gun buoy from a high three-quarter camera.
- `sheets/<id>-vs-baseline.png`: the round 3 render beside each concept.
- `sheets/r2-bastion-props-overall-sheet.png`: all eight pairs on one sheet.
- `prompts.json`: the full prompt and reference list per id. `tasks/*.md`: the exact packet sent to `codex exec`.

## Known drift

- Two sheets (power conduit, fuel tanks) drew a different clan emblem, a three-pronged claw, where the others use the chevron.
- The fuel tanks and the conduit came out larger and more built-up than asked: gantries, catwalks and windows that suggest a structure, not a two-ship-length prop.
- Pennant bunting appears on almost everything.
- The lamps are amber leaning yellow.

## Rebuild

```
python make_packets.py <branch checkout root>
codex exec -s workspace-write --skip-git-repo-check -i refs/style-bastion.png -i refs/scale-combat.png -i refs/r3-<prop>.png - < tasks/<id>.md
python make_sheet.py
```
