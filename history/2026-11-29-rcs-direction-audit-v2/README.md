# RCS direction audit v2 (2026-11-29)

arye sent crops of the Vanguard and a Valis/Shoal variant from the round-2 all-lit sheet. Both were asymmetrical, with flames pointing into the hull.

## What caused it

The jets weren't placed wrong. The prototype drew them wrong.

The flipbook overlay in round 2 draws each roll jet outboard, because a roll jet's real flame points straight into or out of the screen. It decided which side counted as outboard by checking the socket's x against `socket.root`. In the neutral lineup that root is the whole lineup row, not the ship. Every ship right of the row's middle drew both roll pairs to the right, and every ship left of it drew both to the left. One flank's roll flames therefore cut across the hull, and the ship looked lopsided. The in-flight takes had the same flaw, measured against the session's root.

The fix measures outboard against each ship's own visual rig. Both halves of these stills use it.

## The placement hypothesis (checked, not the cause)

The coordinator's hypothesis was that a Left-named socket had been dragged to the right flank, or a Bow socket aft. `placement-table.md` checks all 140 sockets: their side against their name, their end against their name, mirror symmetry within 1 cm on x, y and z, and whether the flame clears the hull.

- Every socket is on the side and at the end its name implies.
- Every Left/Right pair is mirrored on x and y. Crimson's and Vanguard's roll pairs differ by 1–2 cm in depth (z), which changes which side draws over the hull where they overlap.
- The real placement failures are flames that cross the hull:
  - the Bulwark and Crimson stern pairs
  - the NightshadeElite BowForward pair
  - the Valis family's stern pairs, which sit in the gap between the inner and outer wingtips, plus some of their roll and bow jets

## Proposed fix (scratch only)

`applymoves-mirrored.cs` mirrors each pair from its better side: the side whose spot puts the nozzle on the hull edge with the flame clear. Both sides get the same depth. Sockets stay on their named side and end, the roll stagger is kept, and nothing is rotated. The Valis/Shoal stern jets move onto the outer wing edge.

## Files

- `rcs-v2-before-after-lit-2x.png`: all 14 hulls, every jet at full push (long stub), 2x. The top half is main; the bottom half has the proposed moves.
- `rcs-v2-before-lit-2x.png` and `rcs-v2-after-lit-2x.png`: the two halves on their own.
- `<Ship>-before-4x.png` and `<Ship>-after-4x.png`: Vanguard and each Valis/Shoal variant at 4x.
- `placement-table.md`: the per-socket table.
- `RcsCompareScenario.cs`: the scenario with the fixed overlay.
