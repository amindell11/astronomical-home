# Shoal salvage and yard steel

The first Shoal props, repainted to match the kit in [painted](../painted/README.md), plus the steelwork for the dock, gantries and work sites. Everything shares one 4096 DrawnPaint sheet, `Shoal_Salvage_*`, at 56 px/unit.

| Folder under `Assets/Visuals/Environment/Scenery/Shoal/` | Holds |
|---|---|
| `Salvage/` | 23 wrecks and machines, and the shared sheet |
| `Solid/` | The same meshes for solid and rock-site use. The `Collision` meshes are not touched |
| `Yard Steel/` | 14 modelled pieces: crane house, booms and hoist, slipway girders and carriage, clamps, power pack, girders, gangway and pipes |

The original salvage models come out of git history, so silhouettes and references hold. The rework removes their inflated black outline copies and stuck-on marks, gives each part one material family, and paints it from the player's view.

```text
bash build.sh <empty work folder>
```

It needs Blender 5.1 (set `BLENDER` to override the path) and Python with NumPy, SciPy, OpenCV and Pillow.

| Step | Script |
|---|---|
| Read the original meshes | `extract.py` |
| Drop outline copies and marks, rebuild the capstan cable | `refit.py` |
| Find each part's visible area and family | `gbuf.py`, `classify.py` |
| Model the yard steel | `yard.py`, named in `yard.json` |
| Paint, pack, export, write materials | `paint.py`, `pack.py`, `export.py`, `mats.py` |

Coats, the share of odd donor plates and stencils are the tables at the top of `paint.py`.
