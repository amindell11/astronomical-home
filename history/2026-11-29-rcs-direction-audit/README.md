# RCS direction audit (2026-11-29)

arye: "thrusters in some spots point the wrong directions … on most of the player ships", and "the vali/shoal variants all have a thruster floating between their inner and outer wingtips". This folder holds the audit of every RCS socket on the 14 chassis on current main, and a proposed set of moves for arye to approve before any PR.

## Files

- `rcs-audit-before-labelled.png`: top view of each hull outline at 2x. Every socket is labelled, with an arrow for its flame direction over 0.6 u. Red means the flame crosses the hull within that length, the nozzle floats off the hull, or the nozzle is buried more than 4 cm inside. Circles are roll jets.
- `rcs-audit-after-labelled.png`: the same view with every socket at its proposed spot.
- `rcs-audit-before-after-lit.png`: all 14 hulls in the neutral lineup with every jet lit at full push (long stub). The top half is main as it is; the bottom half has the proposed moves, unlabelled.
- `rcs-audit-report.txt`: every red socket by chassis and name, with its reason and its proposed position (prefab-root units).
- `audit.cs`, `drawaudit.py`, `applymoves.cs`: the throwaway scripts (an editor eval, the sheet renderer, and the move script used on a scratch slot).

## Root cause

1. **No socket points the wrong way for its role.** I read all 140 sockets on the 14 chassis. Every side jet's flame points outboard on its own side (Left jets left, Right jets right). Every BowForward jet's flame points forward. Every roll jet pushes straight along ±Z. The rotations all come from the shared ShipBaseRig: chassis prefabs override socket positions only, and no rotation was lost or left behind by a drag.
2. **Roll jets fire straight into or out of the screen.** From the top camera that direction can't be drawn, so the prototype drew them outboard. But their sockets sit inside the hull outline, so those flames cut across the hull and read as pointing the wrong way. That's 4 per ship, so it shows on every hull.
3. **Placement ignored the flame path.** The sockets were placed by position only, first by `RcsPlacement`'s band-and-nudge rule and then by hand. Some nozzles sit behind another part of the hull, so the flame crosses it. That covers the Crimson stern pair, the Bulwark stern pair, the NightshadeElite BowForward pair, and the Valis family's stern and roll jets. On the Valis family the stern jets sit in the gap between the inner and outer wingtips, which is arye's floating thruster.
4. **Many nozzles are slightly off the edge.** They sit 0.03 to 0.25 u inside the hull, or off it. These are the round-2 nudges.

## Proposed fix

For each socket I picked the nearest spot on the hull edge where the flame runs clear of the hull for 0.6 u. It stays on the same side, and at the same end of the ship (bow stays forward of the middle, stern aft). Roll jets also keep their height along the ship within 0.1 u, so the fore/aft stagger survives. Rotations are unchanged.

`rcs-audit-report.txt` lists each move. Two roll sockets on ValisElite (RollLeftTop and RollRightTop) have no clear spot within 0.6 u and need a hand placement.

The audit uses a flat outline, so on hulls with layered parts (the Valis wings) a flame can still look like it crosses a part that is actually above or below it. Those need arye's eye on the 'after' half.

Open question for arye: how should roll jets read from above? The options are an outboard spurt from the flank edge (shown here), or a short puff aimed at the camera.
