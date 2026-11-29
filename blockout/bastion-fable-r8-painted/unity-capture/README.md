# Generator pod in Unity (2026-11-29)

One prop put through the game's own shaders, as evidence. Nothing here is on main; the pool slot's changes were discarded after the capture.

- `../sheets/generator-in-unity.png`: the three stills and the Blender preview of the same prop.
- `capture-close.png`, `capture-z15.png`, `capture-z25.png`: the stills, 1280x720.
- `Generator/`: the FBX, the region mask and the nine materials as they were in the slot. The Shadow, Light and Ink masks are `../source/generator/layers/`.
- `evals/`: the editor snippets, in the order they ran.

## What was done

1. `scripts/export_prop_fbx.py` exported the painted source: hull meshes with `PaintUV` as UV0, a welded smooth copy of each as its contour mesh, the lamps.
2. In pool slot `agent-8`, a coordinated editor (LowMemory profile). Assets went to `Assets/Visuals/Environment/Props/Generator/`.
3. Masks imported as linear data. Six hull materials copied from `Armory Bastion Bone.mat` (so lighting settings match the Bastion armory), each given its palette colour, the three masks, and the region mask with `_PaintRegionCount` 4: red channel bone livery, green red livery, alpha the part's own colour. Contour meshes use `Outpost Contour.mat`. Lamps are copies of `Outpost Window.mat` with an orange emission.
4. An unsaved scene on the play plane: `Armory Bastion Model.prefab`, `Vanguard.prefab` (its particle and minimap renderers switched off) and the generator, tipped 25 and 20 degrees. One directional light at (35, 25, 0), intensity 1.6.
5. Rendered through a temporary orthographic camera at sizes 4, 15 and 25.

## What this is not

- Not a play-mode capture through the flight camera. It is an edit-mode still with its own camera, so there is no post-processing, bloom or game lighting rig.
- Not in a locale. The backdrop is a flat colour; a quad with the Copper Turquoise background material showed only one flat layer and was removed.
- The light direction is a guess, not the game's.
