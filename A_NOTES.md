# Aegis Veil — Shield Design Notes

## The Idea

Replace the flat 2D circular UI arc with **Aegis Veil**, a **2.5D hull-fitted graphic force carapace** built in the game's ink-and-light visual language:

- **Full (Idle):** A faint, low-profile aerodynamic 3D shell auto-fitted to each ship's hull bounds. The center over the ship stays ~95% clear so the hull, outline, and facing stay sharp; an open stern exhaust notch lets thruster flames breathe. The grazing rim uses a **dual-contrast graphic stack** — vivid faction band, razor pale-white catch lip, and a thin dark-ink outer anchor contour — so every faction tint (`#82BFC2`, `#2BD2F7`, `#FE861A`, `#A8F63B`) reads over both dark space and bright cyan/orange Shoal nebulae. Slow diagonal flat-brush sheen streaks glide across the curvature as the ship rolls, flanked by faint detached prow caliper hairlines.
- **Hit & Integrity Stress:** Up to 4 simultaneous impacts drive a vertex-shader elastic inward dent, localized diagonal translucent refraction streaks, counter-propagating perimeter ripples, and a tangential flat-brush deflection crescent + glancing needle sparks with restrained local bloom. A soft-knee luminance cap keeps rapid 10Hz fire colorful instead of whiteout. Below 55% shield, notches open along the rim; below 25%, taut fracture flickers warn of imminent break. Direct missile hits bypass the shield completely without triggering any reaction.
- **Break & Down:** A 2-frame blazing Voronoi fracture freeze-frame snaps across the full carapace, followed by a violent radial shatter of 12–15 ink-backed flat-brush ribbons and an expanding interrupted shock-ring, leaving the hull starkly exposed while Down.
- **Recharge & Full Again:** Twin bright diamond caliper needles sweep symmetrically nose-to-tail (or nose-to-wingtips on Front-Only), knitting the translucent carapace behind them so exact charge % reads at a glance over 2s or 19s. Any damage mid-recharge snaps the partial arc backward with a crisp fracture recoil. Reaching 100% triggers a stern clasp spark and a swift stern-to-nose sheen wave settling quietly into Full.
- **Front-Only (Headstrong):** Clips the same shell along a swept angular chevron plane across the midsection, forming a reinforced 180° prow canopy anchored by geometric caliper wingtips.

## How It Builds in Unity 6 URP

Zero full-screen passes, zero RenderTextures, and **1–2 draw calls per shielded ship** (SRP Batcher / `MaterialPropertyBlock` friendly):

1. **Shell Pass (`src/ShieldAegisVeil.shader` + `src/ShieldAegisController.cs`):** One shared low-poly parametric super-ellipsoid mesh (~384 tris, zero per-ship authoring) parented to `ShipVisualRig`, auto-scaled once in `Bind(in ShipView)` from `rig.Silhouette` bounds. Uses `Blend SrcAlpha OneMinusSrcAlpha`, `ZWrite Off`, `Queue=Transparent+5`. Same 4-slot hit ring-buffer pattern already used in `BulwarkRamBrace.shader`, plus a hue-preserving highlight shoulder so `#FE861A` stays orange instead of clipping yellow.
2. **Flat-Brush Overlay Pass:** One shared pooled URP billboard/mesh `ParticleSystem` (or flipbook using `KeystoneFlipbook.shader`) driven by `ShieldAegisController` for impact crescents, tangential needle sparks, break ribbon shards, shock-ring arcs, and recharge caliper nodes — tinted via vertex color from `ShipLivery.ShieldRing`.

## Faked or Unchecked

- **Rendered in WebGL2, not a live Unity Editor build:** `ENTRY.html` embeds the real 3D `Vanguard.fbx`, `Bulwark.fbx`, and `Valis.fbx` meshes (exported via Blender 5.1, with Vanguard's 43k canopy decimated to ~3.2k tris) and their real `Paint/` maps (`Shadow`, `Light`, `Ink`, `Emission`), shaded with a close WebGL2 match of `DrawnPaint` + `DrawnContour`. Unity-side `ShieldAegisVeil.shader` and `ShieldAegisController.cs` are written to match the WebGL2 math 1-to-1 but were **not compiled or profiled inside Unity**.
- **2D overlay compositing:** In `ENTRY.html`, flat-brush crescents, shatter ribbons, caliper nodes, and local impact glow render on a synced Canvas2D overlay rather than a Unity `ParticleSystem` quad batch.
- **Nebula background:** Procedurally approximated from `shoal_wide.jpg` and `cannon_beats.png` rather than sampling Unity's `Nebula.shader` assets directly.
- **Frame-rate stress:** Verified visually with 4 simultaneous shielded ships in WebGL2; real GPU frame-time cost with 10+ shielded ships in Unity URP at fullscreen still needs an in-Editor profiler check.
- **Nano Banana 3:** Attempted concept generation returned API `402` (prepayment credits depleted), so 0 images were generated; all visuals and `POSTER.png` are rendered directly by the real-time WebGL2 shader.
