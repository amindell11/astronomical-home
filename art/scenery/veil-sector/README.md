# Veil sector

`veil_sector_layout.json` defines 176 fly-over formations across `RockKit`, `HardwareKit`, `Organs`, and `Cables`. It also defines 96 parallax slate clusters across three depth layers, four organ clearings, and the sites for both repair stations, both mod stations, the armory, and the jump gate.

Rebuild the Unity assets from the menu item **`Tools/Sectors/Rebuild Veil sector field`** (`VeilSectorBuilder.Rebuild`).

## Placement

Station sites, the jump gate, organ centers, and untethered formations sit twice as far from the player start. Each of the four organ landmarks moves together with its tethered formations. Twelve pairs of rock-kit formations fill gaps between the landmarks.

Each formation places its FBX at `position` with Z-axis rotation `rotation_z` (degrees, counter-clockwise in the XY flight plane) and uniform `scale`. Every piece sits below the flight plane (`world Z >= 6.0`, cleared past the thickest flown hull) with no colliders or `FixedCover`; breakable `VeilField` slate rocks provide the flight-plane cover.

## Parallax and locales

`Assets/Visuals/Environment/Scenery/Veil/Sprites/` supplies the seven distant slate silhouettes for `VeilScenery.asset`. `locale_tints` seeds distinct slate tint and haze values for `CyanAurora` and `VerdantGiant` on first creation, then tunes in the asset.
