# Bastion props in game, round 2: flicker, float, sway

Capture-only round. Nothing here is merged; the Unity changes sit as a local commit in pool slot agent-8.

## What to watch

| File | What it shows |
| --- | --- |
| `float-and-sway-still-camera.mp4` | Still camera, all eight props. Float, cable and chain sway, cloth flutter. |
| `closeup-row-after.mp4` / `closeup-row-before.mp4` | Ship flies along a row of the eight props, camera half-height 5. Before is the round-1 models. |
| `bastion-props-r2-camera15.mp4`, `bastion-props-r2-camera25.mp4` | The round-1 cluster beside the Bastion armory and asteroids, at the two game zooms. |
| `stills/closeup-before-top-after-bottom.png` | Same frame of the same slow pan, old models above, new below. |

All clips play at the simulated 50 frames a second. The round-1 clips were assembled at the capture's wall-clock timing, which on this machine is 5 to 8 frames a second, so they played slow and juddery. That alone can read as flicker.

## Flicker

Measured, not found:
- Holes: none. Every exported mesh is closed (`unity/audit_fbx.py`).
- Two faces in the same place: 5 triangles across all eight props.
- Inside-out faces: the audit flagged two per cloth, the source meshes have none. False alarm from the audit on cloth whose strips share edges.
- Shadows: the same pan with the props' shadows off pops the same amount (`scenario/BastionPropsPan15NoShadow.cs`).
- Paint masks: imported like the stations' (mipmapped, linear).
- Slow turn under a still camera: surfaces hold steady.

What is left is edge crawl on parts under about 2 pixels wide. The props carry far more of those than the armory or the asteroids: cables at 0.15 units across, cloth tongues, chain links, masts.

Fix, in the model export (`scripts/export_prop_fbx.py`): every loose part is fattened by 0.03 units along its surface normal, which takes a cable from 0.15 to 0.21 units across (2.3 px at camera 25 on this 960 px capture, 4.5 px at 1080p). Paint UVs are untouched, so no repaint.

Not changed: plate seams, lamp slits, the rigid masts and fins. `URP-Balanced.asset` has MSAA off; that is a project setting and was left alone.

## Float

`SetDressingMotion` on each prefab root moves the model under it about its placed pose: a slow wander in position and tilt, seeded from where the prop stands so no two move in step. The wander is the same maths the stations use (`StationMotion`), which could not be reused directly because it requires a station body above it.

## Sway and flutter

The export skins each loose part to four bones. A vertex's weight comes from its distance to the rigid body, so an end fixed to the body stays put, the middle of a slack cable moves most, and a flag moves most at its tip. The component moves the four bones in turn, which sends a wave down the part. No shader change.

Loose parts: buoy A pennant and cables; buoy B banner, cables and tags; clan standard banner and ropes; caltrop chain; conduit lantern drop; generator cable coil; relay cables. The half slab has none.

Knobs are on one shared asset, `Assets/Settings/Game/SetDressingMotionFeel.asset`: drift distance, tilt and pace; sway amount, cap, pace and lag.

## Not checked

- Captures run on the editor's low-memory quality level, not the quality a player gets.
- 960 x 540 capture, so a pixel here is twice a 1080p pixel.
- Hand-placed cluster in the tuning sector, not a real Bastion sector.
- One capture run hung in play mode with no error and was killed; the rerun passed. Cause unknown.
- No tests written for the component. Skinned renderers cost more than static ones; not profiled.
