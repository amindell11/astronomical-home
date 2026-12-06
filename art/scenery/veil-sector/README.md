# Veil sector

`VeilSectorField.blend` is the packed, approved sector. The exporter reads its evaluated collection instances, including the berth material overrides. Run from the worktree root with Blender 5.1 and Python 3.13 builds of Pillow and Shapely 2.1.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.1/blender.exe' -b --factory-startup --python-exit-code 1 `
  -P art/scenery/veil-sector/export_veil_sector_unity.py -- `
  --packages 'C:/Users/amind/Miniconda3/Lib/site-packages' `
  --diagram 'scratch/veil-export/export_layout_check.png'
```

## Placement

Place each visual and its collision FBX at the manifest's `position`, with identity rotation and unit scale. The exporter bakes the authored yaw and tilt into the meshes. Blender east and north map to Unity +X and +Y. Blender +Z maps to Unity âˆ’Z, toward the flight camera. The SW origin adds (135, 111) to source XY. The relay uses its original tilted crown pivot. Its collision pieces still cross world Z = 0.

Each collision FBX has named, closed convex meshes. Set up one convex MeshCollider per mesh. The pieces approximate the rock or relay cross-section at flight height and extend from world Z = âˆ’4 to +4. Eight service tethers dip below the plane between their cleats. The two relay power lines follow their approved 3D paths. Both tether meshes are visual only.

`small_floating_rocks` lists loose pieces whose centers lie outside static collision. Their `radius` encloses the projected source mesh, `scale` holds the source XYZ dimensions used with normalized rock stock, and `rot_z` is in degrees. `solid_clearance` measures from the center to the nearest collider. A circle larger than that distance would overlap the rock face. Station clearances use the same center-to-collider measure.

## Paint and parallax

All visuals reference the shared `Veil Paint.mat` in `Assets/Visuals/Environment/Scenery/Veil/Solid`. Its 2048 px textures feed DrawnPaint's pigment, red-channel ink, and RGB emission inputs. The ship livery keeps its original UVs within the atlas. Dormant berth hulls sample unlit paint. The small docked hulls and canopies use reduced geometry.

Each parallax layer includes cluster centers, radii, counts, size ranges, and follow depth for `SectorScenery.clusters`. It also includes the individual authored rock positions, sprite choices and rolls for fixed placement. Use one placement method per layer. The seven sprites share the near-layer palette. The manifest supplies scenery tint and haze for depth shading, plus the original palette for each layer.
