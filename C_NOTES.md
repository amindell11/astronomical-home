# Crest

A hit pushes a dent into the shield. The rim springs back and throws two brush strokes along its edge. When it breaks, those strokes tear loose and drift apart. During recharge, two stars draw the edge back in, starting at the stern and meeting at the nose. A faint line ahead of them shows what the shield covers. On the front shield the stars start at the wingtips.

Play ENTRY.mp4 at 1440 × 810. The large Crimson mirrors the 120 px ship. Watch the 60 px ship during the volley at 2.64 s and the break at 3.97 s. All five views share the same damage and recharge clock. The labels and meter belong to the demo.

## Unity URP

Fit one narrow elliptical mesh strip to each hull's projected bounds. Follow heading on the combat plane so banking leaves the shield steady. Trim the strip to the forward 180° for the upgrade. Use one unlit transparent material, a dark undercut and a pale edge at least one pixel wide. Bake the tapered strokes and soft halos into an atlas. Feed charge and faction tint per instance. No screen copy or extra full-screen pass.

Trigger only on damage the shield absorbed. Project the contact onto the ellipse, scale the dent and brush fan by damage, and reuse up to three overlapping hits. A direct missile bypass produces no shield hit. At zero, release ten short strips and a handful of slivers for about half a second, then draw nothing. Drive the returning tips by current charge divided by capacity. On interruption, stop the tips and show the remaining shield.

## What the demo simulates

This is a silent Python render. Blender 5.1 imported the current Crimson and Bulwark FBXs. I shaded their top views with the shipped paint maps, approximated the Bulwark palette and canopy highlights, and rotated those views in plane. The nebula, engine trails, incoming shots and damage timing are staged. I checked motion in decoded game-size frames. I didn't test banking, missile bypass, interrupted recharge or GPU cost in Unity.

Run `python crest.py movie` and `python poster.py` here with Python 3, Pillow, NumPy, OpenCV, imageio-ffmpeg and Windows Segoe UI. The baked inputs are included. To rebuild them, run `geometry.py` in background Blender, then `paint.py` and `sky.py` in Python with SciPy.
