# Valis RCS jet placement (2026-11-30)

Origin/main at 6dcfa7982 (after #1863). Every RCS socket forced lit, orthographic top-down camera, Valis family spawned through the session's UnitService. Wing poses come from `WingVisuals.Apply`: rest, thrust, and live (keystone sweep). Banks: 0, +35, -35.

Each label shows `silhouette gap / 3D gap` in metres, measured from the jet's start (the card origin) to the rendered hull triangles. The silhouette gap is measured in the view plane; the 3D gap is to the nearest render triangle. Red means the start floats.

- `01`: Valis before, wings at rest, level.
- `02`: Valis before, 3 wing poses x 3 banks.
- `03`: Valis before vs three runtime-only proposals:
  - `narrow`: Stern sockets moved onto the fixed hull.
  - `structural`: Stern sockets reparented to the upper wing bones.
  - `renderskin`: roll-jet skin depth measured against the render mesh instead of the hitbox.
- `04`, `05`: the same checks on ValisElite, ValisRival and ValisMinion.
- `measure.csv`, `proposals.csv`: the raw numbers. `ValisJetPlacement.cs.txt` is the scenario that produced them.

Floater: SternLeft/SternRight sit at the trailing edge of the upper wing in its thrust pose, on `Thruster/Rcs` (fixed hull). At rest and in the live sweep the wing moves away and the jet starts 0.20 to 0.24 m off the hull (Valis). The figures are 0.33 m on Elite and 0.15 m on Rival. Minion has no moving wings and is fine.
