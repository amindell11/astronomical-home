# Veil sector

`veil_sector_layout.json` is the authored Veil sector map: 152 fly-over scenery placements across `RockKit`, `HardwareKit`, `Organs`, and `Cables`, 96 parallax slate clusters across 3 depth layers, per-locale parallax tint/haze for `CyanAurora` and `VerdantGiant`, 4 organ clearings, and authored sites for both repair stations, both mod stations, the armory, and the jump gate.

Rebuild the Unity assets from the menu item **`Tools/Sectors/Rebuild Veil sector field`** (`VeilSectorBuilder.Rebuild`).

## Placement

Each formation places its FBX at `position` with Z-axis rotation `rotation_z` (degrees, counter-clockwise in the XY flight plane) and uniform `scale`. Every piece sits below the flight plane (`world Z >= 6.0`, cleared past the thickest flown hull) with no colliders or `FixedCover`; breakable `VeilField` slate rocks provide the flight-plane cover.

## Parallax and locales

`Assets/Visuals/Environment/Scenery/Veil/Sprites/` supplies the seven distant slate silhouettes for `VeilScenery.asset`. `locale_tints` seeds distinct slate tint and haze values for `CyanAurora` and `VerdantGiant` on first creation, then tunes in the asset.
