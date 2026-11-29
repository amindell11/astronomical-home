# RCS jet looks in game: today vs stub vs fan

These are gameplay captures at the flight camera's base zoom (ortho half-height 15), 1080p, 30 fps.
The ships are the player Valis (left) and a Bastion-dressed Bulwark rival (right), flown by a scripted pilot through the same sequence in each take:
idle, strafe left, strafe right, reverse, yaw left with some thrust (they bank), yaw right, forward, idle.

- `rcs-ingame-side-by-side.mp4`: the three takes side by side, centre crop, game scale.
- `rcs-ingame-closeup-2x.mp4`: the same, a 2x nearest-neighbour crop of the frame centre, stacked top to bottom (today, stub, fan).
- `rcs-ingame-{strafe,reverse,turn}-2x.png`: stills from the close-up.
- `RcsCompareScenario.cs`: the throwaway capture scenario (scratch, not on main).

How stub and fan were drawn: each RcsJet keeps today's logic (firing threshold, minimum on-time, size and opacity with demand). Its particle renderer is hidden, and a quad with the EngineFlame shader and the `art/vfx/rcs-puff/prototype` sheets is drawn instead. The quad's nozzle sits on the socket and it points down the socket's −Y. It picks a random frame at 12 fps and takes its colour from the jet's flame material. The full cell is 0.45 world units, about the length of today's puff. Opacity is applied by scaling the rim, mid and glow strength, so the white core always stays opaque. The takes are separate runs, so the two ships' positions drift slightly between them.
