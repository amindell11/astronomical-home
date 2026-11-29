# Bastion line kit, Fable round 2: free-floating variants (2026-11-29)

The owner asked for variants of the round 1 pieces that float on their own, and that look "meant to float and not just a ground asset thats not attached to anything". The asteroid versions in `blockout/bastion-fable-r1/` stay; these are alternatives.

| Piece | What it is now | Size (u) | Tris |
|---|---|---|---|
| `turret-float` | gun buoy | 11.3 x 7.9 x 8.8 | 2,876 |
| `shield-node-float` | orb cage | 11.9 x 6.4 x 6.9 with the placeholder beam | 3,284 |
| `garrison-dock-float` | carrier pod | 11.6 x 6.4 x 8.1 | 2,332 |

## Look at these first

- `sheets/bastion-fable-r2-combined-sheet.png`: concept, round 1 on its asteroid, the floating variant, its underside seen straight up, then true game size.
- `sheets/<piece>-vs-concept.png`: concept, asteroid version and floating version side by side, large.
- `sheets/<piece>-sheet.png`: the gate sheet (the turret's shows three aims), then game size at camera 25 and 15.

## What changed against round 1

- **Turret.** The keep's footing blocks and flat base are gone. The hull is a double cone with a dark belt carrying station-keeping lights, four thruster pods on short arms, and below it a reactor bulb with a lit band, a keel boom with a light and a small sensor dish. The gun head is the same part, still flat at ship height on the `Turret head` pivot.
- **Shield-link node.** No base at all. Three armoured ring arcs sit on a thin hoop in the play plane, with claws above and below the orb, so it is the same from top and bottom. The arcs leave three gaps for beams to leave in the plane. Small thruster pods and lights sit at the arc ends.
- **Garrison dock.** The rock clamps are gone. Under the hangar is a tapered keel hull with a spine, bone strakes, belly lights, two engines aft, thruster pods at the corners and a sensor boom. The launch bay, tongue and roof chevron are unchanged.
- **Cover slab and terrain mine.** Unchanged. The slab is already chamfered and identical top and bottom with no feet; the mine is a ball.

## Rebuild

```
blender -b --factory-startup --python scripts/bastion_fable_r2.py -- <out dir> <dir with Vanguard.blend and Asteroid1-10.blend> [tag ...] [quick]
python scripts/bastion_fable_r2_sheet.py <out dir> <sheets dir> ../../concepts/r1/p6-bastion-line-kit-1.png ../bastion-fable-r1/renders
```

Runs on top of `../../bastion-fable-r1/scripts/bastion_fable_r1.py`, which this round touched only to split out `turret_head`, give `claw` a path argument and give `garrison_dock` a `floating` switch.
