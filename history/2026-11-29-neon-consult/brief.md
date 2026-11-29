# Consult: RCS thruster jets in a top-down 3D space shooter

You are a second opinion. Be blunt. If the approach is wrong, say so and say what you would do instead.

## Game and camera
- Unity 6 URP. The camera is orthographic and looks straight down at the play plane.
- Ships bank (roll about their heading) up to 35° when strafing or turning. On average they bank 18–20° while rolling hard.
- At normal game zoom, a ship is about 60–90 px long on a 1080p screen.

## What the owner wants
- Small RCS thruster puffs: strafe, turn and reverse jets in the play plane, plus roll jets.
- The roll jets point out of the play plane, up or down along the ship's normal.
- The owner thinks the roll jets matter a lot to the feel. They should fire when rolling in and also when rolling back to centre.
  - They fire hardest at the start of a strafe, while the ship is still level.
- The jets should look hand-drawn: flat bands, a stepped 15 fps flicker, gassy and wide at the end, in the ship's faction colour.
- They must read at game zoom, where a jet is about 20–40 px.
- The owner designed the jet in a 2D canvas tuner (settings.json):
  - three nested bands: rim, mid and core
  - hand-drawn, flat-shaded, with an additive glow
  - 8 flicker frames at 15 fps
- Images:
  - preview-side.png: the tuner's side view
  - preview-roll.png: the tuner's roll view, a stand-in drawn at a 35° bank

## History of attempts (all rejected or weak)
1. **Today in game:** a flat Mesh-mode particle quad, with roll jets canted about 38° outward so they show in the plane. Reads fine, but isn't true to 3D.
2. **True-axis 2D flame quad for roll jets:** projected length is L·sin(bank), so about 7 px at the median bank. Far too short.
3. **A chain of camera-facing puffs along the true axis:** onion-ring artifacts. The owner said it isn't convincing as a tilted flame.
4. **Stencil-banded variant:** abandoned.
5. **Current (pass 1):** each tuner frame profile is turned into a 3D lathe mesh (solid of revolution) with 3 nested shells, ZWrite off, normal depth test.
   - Underside roll jets are drawn too, and the hull hides them.
   - Results are in rcs-jet-baked-poses-sheet.png ("today" on the left, "new" on the right) and the two *-vs-tuner.png comparisons.
   - Problems:
     - At level (0° bank) a roll jet points straight at the camera, so it collapses to a ~10 px dot that basically vanishes.
     - Everything reads dimmer and smaller than both the tuner and today's particles.
     - The crisp mid/core outline blurs.
     - Nozzles are buried inside the hull thickness.
   - Shader: RcsLathe.shader.txt.

Pass 2 is queued:
- 1.6× size
- brightness matched in sRGB, with no pow-2.2 alpha
- a 1 px fwidth edge between mid and core
- a bigger additive glow that spills onto the hull
- roll nozzles moved out to the hull skin

## Questions
1. Is a true-3D lathe mesh the right tool for a stylised, hand-drawn flame seen from a fixed top-down orthographic camera? Or is the whole approach wrong? If wrong, what would you build instead? Be concrete about the technique: billboards, impostors, a projected 2D sprite with a fake length, screen-space, cheating the axis, and so on.
2. How should a roll jet read at 0° bank, when it physically points at the camera? Should we cheat (a cant, a minimum projected length, an end-on sprite) or accept the dot?
3. Is pass 2 the right next step, or wasted effort?
4. Anything else we're missing about readability at 60–90 px ship size?

Output: short, numbered answers. Each one gives a recommendation, then why. Under 500 words.
