1. **Ditch the 3D lathe mesh. Use a 2D flipbook quad driven by a single channel-packed shader baked straight from the 2D tuner.**  
   True-3D geometry is fighting your camera. Under a fixed top-down orthographic view, a true-normal jet obeys `L·sin(bank)`—collapsing at 0° and staying stubby at 18–20° average bank. Nested transparent 3D shells also actively work against a flat, hand-drawn look via overdraw, grazing-angle blur, and sorting/depth headaches. Instead, bake the 8 tuner frames into one RGBA sprite sheet (R = core mask, G = mid mask, B = rim haze, A = glow), draw one quad per nozzle, and reconstruct crisp faction-tinted bands in-shader (`step`/`fwidth`) with alpha-blended core/mid plus additive glow. Use standard play-plane quads for strafe/turn/reverse, and a canted 2D sprite for roll (see #2).

2. **Cheat heavily—never accept the dot.**  
   Roll jets fire hardest at 0° bank to initiate a strafe, which is the exact frame the player expects crisp input feedback. Accepting a 10 px dot deletes the feel you are optimizing for. Combine two cheats: cant roll nozzles ~30–35° outward on the wingtips (physically plausible for outboard RCS pods, guaranteeing a clear lateral streak at 0°), and blend in an end-on starburst/flare at low bank with a projected length floor (`max(minLen, L·sin(bank + cant))`). Also stop trying to make occluded underside jets read behind the hull—every roll already fires a visible top-side jet on the opposite wing; at most let a faint glow peek past the hull edge.

3. **Cancel Pass 2 on the lathe; salvage its checklist for the 2D quad.**  
   Moving nozzles to the hull skin, matching sRGB brightness, enforcing a 1 px `fwidth` edge, and adding hull glow spill are all the right fixes—just applied to the wrong geometry. Running Pass 2 on a lathe only turns a 10 px dot into a brighter 16 px dot without solving orthographic foreshortening or shell blur. Move that exact checklist onto the 2D flipbook quad and you will match the tuner in one pass.

4. **Prioritize wingtip bounce light, deterministic ignition frames, and alpha-backed contrast—not more jet geometry.**  
   At 60–90 px ship size (20–40 px jets), readability lives in contrast and timing rather than 3D accuracy:
   - **Wingtip bounce light:** A sharp faction-colored flash painted onto the hull around the nozzle sells out-of-plane thrust at 0° bank better than any mesh.
   - **Fixed ignition frame:** At 15 fps, a 150–250 ms puff is only 2–4 frames; always start on a dedicated bright, wide "pop" frame rather than a random cycle offset.
   - **Alpha-blended core, additive glow:** Pure additive washes out over bright hulls or explosions; keep the white core alpha-blended and at least ~2 px wide.
   - **Axis separation:** Make roll jets slightly wider/gassier than in-plane strafe jets so both cues stay distinct in peripheral vision.
