# Shoal wreck kit, Fable round 1 (2026-11-28)

Rounds 1 and 2 (`blockout/shoal-r1/`, `shoal-r2/`) were rejected: boxy, generic, nothing like the concept. This round starts over and models three pieces straight from concept sheet 1, `concepts/r1/p2-shoal-wreck-kit-1.png`.

| Piece | Size (u) | Tris | Cover |
|---|---|---|---|
| `hull-section`: broken hull section (concept top-left) | 11.6 x 7.5 x 7.5 | 7,208 | yes |
| `engine-block`: engine block with twin nozzles (concept top-middle) | 8.3 x 6.5 x 3.9 | 2,876 | yes |
| `salvage-pod`: salvage pod with harpoon cable (concept bottom-right) | 7.7 x 9.8 x 4.0 with the cable; the pod is 5 u | 2,588 | no |

## Look at these first

- `sheets/shoal-fable-r1-combined-sheet.png`: concept row, model row at the same angle, true game size row.
- `sheets/<piece>-vs-concept.png`: the concept crop beside the model, large.
- `sheets/<piece>-sheet.png`: the gate sheet. Top, tilted, reverse, edge-on, side, three tumbles, then game size at camera 25 (flat) and 15 (tilted) beside the Vanguard and the repair station in Shoal dress.

## What was built

- **Hull section.** A barrel section of curved plates in rows: pale roof, orange band, rust side, dark skirt, verdigris on the far side. A window with two panes, an amber light slit, a hatch box on the roof with a pipe over the cut end. The other end is torn: each plate row ends in its own ragged edge, the side plating is gone back to the first ring frame, and the frames, longerons, two cross braces, a deck stub and two beams show through. The roof is bitten back on the far side so the frames also show from straight above.
- **Engine block.** Two ringed nozzles with a dull ember, a dark core, angled armour slabs (orange forward, pale and verdigris aft), a vent box with a grille, a handle frame, pipes looping round the aft corner, a torn mount at the back.
- **Salvage pod.** A faceted nose with amber ports front, top and sides, a verdigris deck with a hatch, an open winch drum, a tank, orange bumper pipes, an antenna with a lit tip, a cable and a two-barb harpoon.

Colour is flat per plate. Verdigris and rust "blotches" from the concept are separate flat patches with an ink edge, a few per piece, not texture. The wrecks carry the concept's amber lights (window slits, the nozzle ember); rounds 1 and 2 had them dark.

## Rebuild

`scripts/shoal_fable_r1.py` reads `../../bastion-r1/scripts/bastion_blockout.py` and `lib_gate2_stations.py` in place, so run it from this checkout:

```
blender -b --factory-startup --python scripts/shoal_fable_r1.py -- <out dir> <dir with Vanguard.blend> [tag ...] [quick]
python scripts/shoal_fable_sheet.py <out dir> <sheets dir> ../../concepts/r1/p2-shoal-wreck-kit-1.png
```

`quick` renders only the concept view, top and tilt.
