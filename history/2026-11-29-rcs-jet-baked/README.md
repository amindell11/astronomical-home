# RCS jet from arye's tuner bake, on ships (#1785)

Source: the tuned and baked RCS jet on `claude/project-thread-bheksi` at 78b62db (`art/vfx/rcs-jet/`). Each of the 8 baked frame profiles is turned into a lathe mesh (a solid of revolution) and put on every RCS jet: roll, strafe, turn and reverse. Columns are today | new, on Vanguard and Valis.

- Roll jets fire straight along the socket axis with no cant.
- Underside roll jets are drawn the same as the rest: normal depth test, glow included, nothing forced on top. The hull hides them where it covers them.
- Bands go rim, then mid, then core, with colours and alphas from the tuner settings. Glow is two additive shells. The jet runs at 15 fps on random frames, with 0.02 s ignite and 0.18 s cutoff. Full length is about 0.64 u.

## Files

- `rcs-jet-baked-poses-sheet.png`: stills at level, 17.5°, 35° roll-in and 35° roll-back.
- `rcs-jet-baked-sweep.mp4`: a slow bank sweep from 0° to 35° and back.
- `rcs-jet-baked-closeup.mp4` and `-half-speed`: live flight with strafe holds, hard rolling, yaw left and right, and reverse.
- `rcs-jet-baked-game-zoom-crop.mp4` and `-full`: the same flight at game zoom.
- `*-vs-tuner.png`: the game beside the tuner's preview-roll and preview-side.
- `src/`: the throwaway scenario and shader as .txt files, plus the composer scripts. None of it is in the repo.

## Hull bleed

- No underside jet or glow shows through the hull in any still.
- **Valis:** its aft-right underside roll jet sticks out past the hull edge beside the tail. You can just see it level, and it's a clear short plume at 35°. That is physically correct for where the socket sits.
- **Vanguard:** the pods cover the underside jets at every pose.

## Where the game differs from the tuner

1. **Small.** At game zoom the jet is a few pixels, and about 80 px long at close-up zoom. The tuner draws it at about 150 px.
2. **Dim.** It's dimmer and less white than the tuner, and dimmer than today's particles. Three things cause it: the alpha is gamma-matched, URP tonemaps, and the light hulls wash it out (the tuner's backdrop is dark slate).
3. **Soft mid ring.** The crisp cyan ring between mid and core blurs in game. The soft edge is set in jet-length units; setting it in screen pixels would fix that.
4. **Smoother outline.** The lathe averages the left and right edges, so the tuner's asymmetric notches and wisps are lost.
5. **Flatter glow.** It's two shells rather than a real blur, so it doesn't spill over the hull.
6. **Level roll jets are near invisible.** End-on they show as a small dot, about 10 px at close-up and close to nothing at game zoom. Today's canted quads read far more.
7. **Nozzle hidden.** The sockets sit inside the hull's thickness, so the base of a banked plume is buried.
