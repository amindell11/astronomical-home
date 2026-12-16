# Veil sector

`veil_sector_layout.json` defines 200 fly-over formations across `RockKit`, `HardwareKit`, `Organs`, `Cables`, and `Wayfinding`. It also defines 130 slate clusters and 20 fixed silhouettes across five parallax depths, four organ clearings, and the sites for both repair stations, both mod stations, the armory, and the jump gate.

Rebuild the Unity assets from the menu item **`Tools/Sectors/Rebuild Veil sector field`** (`VeilSectorBuilder.Rebuild`).

## Placement

The northern route passes Joining Cradle and Sleeper Spine. The southern route splits around the Listening Arc. The Central Rift connects the mod stations. Move each organ together with its tethered formations.

Each formation places its FBX at `position` with Z-axis rotation `rotation_z` (degrees, counter-clockwise in the XY flight plane) and uniform `scale`. Every piece sits below the flight plane (`world Z >= 6.0`, cleared past the thickest flown hull) with no colliders or `FixedCover`.

The sector prefab stores physical terrain separately. `Terrain` holds breakable `VeilField` rocks. `Ridges` holds permanent `FixedCover` at Z zero with a convex mesh collider on each RockKit slab and embedded HardwareKit piece. The field rebuild leaves both groups in place.

Run `wayfinding/export_veil_wayfinding_unity.py` in Blender to bake the twin guide rails. Keep the RockKit and HardwareKit meshes used by permanent cover readable for collision footprints. The foreground materials write the contour mask. The fly-over materials leave it clear. Each permanent assembly has a single radar silhouette. Only the radar meshes use the minimap's Find pass. It preserves Veil's material colours where the environment pass overrides them. This keeps permanent shelves at about 60% onscreen brightness and breakable rocks dimmer.

## Parallax and locales

Run `render_parallax.py` in background Blender to regenerate the neutral value maps. Unity imports them as linear single sprites with mipmaps. The seven `Sprites/Slate *.png` files form the random rock pool. Only named placements in `parallax_wrecks` use the six images in `Silhouettes/`. The Cleft Shelf pivot sits on the broken end and the Collector Rib Rack pivot sits on the spine so their edges clear the guide rails.

`appears_over` gives the intended camera position at reference zoom. Store that point times `1 - depth` in each cluster's `center` or fixed silhouette's `position`. A cluster's array index affects the seeded offsets. Check the launch, both departures, the bypass split and Listening Arc at seed 117 after changing order or spread.

The rebuild writes the default tint and haze and both `locale_tints` pairs from the manifest into `VeilScenery.asset`. Tune these colours in the manifest so the next rebuild keeps them.
