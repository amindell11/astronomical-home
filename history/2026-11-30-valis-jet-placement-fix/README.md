# Valis RCS jet placement fix (2026-11-30)

Before/after stills for the fix that has the Valis family's rear strafe jets ride the upper wing (ValisRival's front pair ride the lower wing) and starts roll jets at a depth baked from the visible render hull.

Every RCS socket forced lit, orthographic top-down camera. Wing poses rest, thrust and live (keystone sweep), banks 0, +35, -35.

Labels: strafe/turn jets show the silhouette gap from the jet start to the render hull in the view plane. Roll jets (`3d`) show the 3D distance from the jet start to the nearest render triangle, since they fire across the play plane. Red means more than 0.02 m.

- `before/`: origin/main 9f72618e1. One contact sheet per ship (rows bank 0/+35/-35, columns rest/thrust/live) plus the level rest still. `measure.csv` is the raw numbers.
- `after/`: the fix branch.
- `ValisJetFix.cs.txt` is the capture scenario; `sheets.py.txt` labels the stills.
