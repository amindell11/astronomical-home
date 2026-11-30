# Bastion set-dressing props

Sources for the eight props under `src/Asteroids3D/Assets/Visuals/Environment/Props/Bastion/`.

| Folder | Prefab |
| --- | --- |
| `buoy-a` | Approach Buoy A |
| `buoy-b` | Approach Buoy B |
| `clan-standard` | Clan Standard |
| `caltrops` | Caltrops |
| `conduit-run` | Conduit Run |
| `generator` | Generator Pod |
| `half-slab` | Half Slab |
| `relay` | Relay |

Each `.blend` is the painted source: hull meshes keyed for `art/tools/station/station_paint.py`, with their mark meshes. `bastion-prop-palette.json` holds the region colours, the livery colours and the in-game scale.

Export a prop with:

    blender -b --factory-startup <tag>/<tag>.blend --python export_prop_fbx.py -- <out.fbx> 1.5

The export bakes the 1.5 scale, adds the contour meshes, fattens the loose parts and skins them to the sway bones `SetDressingMotion` drives.

The scripts that generated these meshes are on the `evidence/set-dressing-refs` branch under `blockout/bastion-fable-r8-painted/scripts/`.
