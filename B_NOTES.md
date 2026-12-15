# Facet

## The idea

Each hull wears a low, faceted shell cut from its own top-down outline: nine cuts around the ship, a pointed bow and a flat stern, so the shield also says which way the ship points. At rest you see only its rim, a thin pale ink line with a dark under-stroke, plus a breath of tint on the facets that face the light. The shell is real geometry, so that changes as the ship banks.

Everything else is one vocabulary:

- **Strength is how much rim is left.** Segments drop out all over the rim, never on one side, so a weak shield reads "chipped", not "open at the back". Under 30% what remains flickers.
- **Hit:** the rim swells into a crescent at the impact and plates light up and ripple out from it. Damage sets the reach. Rapid fire stays local, so it never strobes the whole shield.
- **Break:** the shell goes white-hot with ink cracks running from the last hit, holds two frames, then leaves as a dozen-odd flat, see-through shards with crisp pale edges. The outline jumps off as an interrupted ring.
- **Down:** bare hull. A stub of rim sputters now and then so "none" is never mistaken for "faint".
- **Recharge:** rim segments return one by one while light runs stern to bow. A hit stops it.
- **Full again:** one fast pass stern to bow, then back to faint.

Hit pushes in at a point, break throws everything out, recharge moves along. Front-half shields are the same mesh clipped at mid-hull. A direct missile never reaches the shield code, so nothing reacts.

## Building it in Unity

- **Mesh, editor time.** `cut_shield()` in `src/bake_assets.py` is the reference: support planes on the hull silhouette, a margin, three rings of quads, plates grouped into shards. About 80 plates and 160 triangles per hull, written once per hull as a mesh asset with the per-plate data in UV channels. One rule for every ship.
- **Shader.** `src/shield.js` holds the vertex and fragment stages and ports to HLSL line for line. Unlit, one pass, `Blend One OneMinusSrcAlpha`, `ZWrite Off`, `Cull Off`. No grab pass, no depth texture, no full-screen pass. Per-plate work runs in the vertex stage. The glow is drawn in the mesh's own skirt.
- **Driver.** A component in `ShieldUI`'s place, on the visual rig so it rolls. It sets a property block from the events `ShieldUI` already uses: `OnDamaged` with `damage.Shield > 0` writes one of six hit slots (point, start time, amount), zero shield starts the break, `OnFullyRegenerated` starts the pass. The shader ages events from start times, so C# only writes when something happens.

## Faked or not checked

- Nothing ran in Unity. The page is WebGL2, and cost in URP is argued, not measured. The page holds 60 fps with eight shielded ships on a laptop GPU.
- Ships are the current FBX files and paint, but drawn by my cut-down copy of `DrawnPaint`: no light-driven repaint, canopies faked, no engine flames, liveries matched by material name (Bulwark wears `bastion`). Two canopies are decimated.
- On-screen ship sizes (64 to 150 px) are my pick inside the brief's range. Backgrounds are procedural stand-ins. Shots, missile and hull burst are staging.
- The page has no bloom. In game the existing bloom would add to the white frames; clamp or tune there.
- Shards stay in ship space. In game the break should detach so they are left behind.
- I reviewed the motion as frame-by-frame strips pulled from the video at 1:1 (`evidence/`), not as playing video.

`ENTRY.html` plays the loop and lets you click any ship to shoot it. `ENTRY.mp4` is the same loop recorded.
