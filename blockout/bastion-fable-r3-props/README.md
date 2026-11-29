# Bastion small props, Fable round 3 (2026-11-29)

Small pieces to guide level design, designed straight in Blender with no concept art, in the part language of rounds 1 and 2. All float. They are plain props: the owner ruled that gameplay rules come later.

| Piece | What it is | Size (u) | Tris |
|---|---|---|---|
| `approach-buoys` | a red and a bone lane marker, lamp top and bottom | 1.9 across each | 1,456 the pair |
| `clan-standard` | lit hub, boom, rigid swallowtail banner plate lying in the play plane | 4.9 x 2.1 | 536 |
| `caltrops` | four-spike obstacles: one alone and a group of three | 2.2 down to 1.5 each | 1,136 |
| `power-conduit` | a 4 u straight and a quarter bend, with clamp collars | pipe 0.44 thick | 512 |
| `generator-pod` | drum with glowing shoulder panels, red caps, bone ribs, four sockets | 4.5 | 1,844 |
| `fuel-tanks` | three banded capsule tanks strapped round a spine, hot lamp | 3.8 x 2.4 | 808 |
| `slab-bits` | half slab and a lone pylon, cut from the cover slab | 3.7 and 1.9 | 940 |
| `relay-pylon` | the orb cage at about half size, two arcs, beam passes through | 3.7 without the beam | 1,552 |

## Look at these first

- `sheets/bastion-fable-r3-layout-vignette.png`: top-down at camera size 25. A lane of buoys leads in, standards mark the edges, caltrops funnel, a generator feeds the gun buoy through a conduit, tanks sit by the dock.
- `sheets/bastion-fable-r3-combined-sheet.png`: three-quarter view, top view and true game size for all eight.
- `sheets/<piece>-sheet.png`: gate sheet with underside and tumbles, then game size at camera 25 and 15 beside the Vanguard and the round 2 gun buoy.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r3.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [tag ...] [quick]
python scripts/bastion_fable_r3_sheet.py <out dir> <sheets dir>
```

Runs on top of `../../bastion-fable-r2/scripts/bastion_fable_r2.py`. The vignette renders only on a full run with no tags.
