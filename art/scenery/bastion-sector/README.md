# Bastion sector

`bastion_sector_layout.json` is the authored Bastion ("Anvil Yard") sector map: 183 scenery placements across the 5 kit sub-folders (`Stronghold`, `Outposts`, `Structures`, `VariantsAndProps`, `WrecksAndFleet`), 96 parallax granite reef clusters across 3 depth layers, per-locale parallax tint/haze for `OxbloodDusk` and `BasaltEclipse`, and authored sites for the two outer strongpoints, the stronghold and its shield ring, both repair stations, both mod stations, the armory, and the jump gate.

Rebuild the Unity assets from the menu item **`Tools/Sectors/Rebuild Bastion sector field`** (`BastionSectorBuilder.Rebuild`).

## Placement

Each formation places its FBX at `position` with Z-axis rotation `rotation_z` (degrees, counter-clockwise in the XY flight plane) and uniform `scale`. A piece sits below the flight plane (`world Z >= 6.0`, cleared past the thickest flown hull) with no colliders, unless it is marked `"solid": true`. A solid piece sits on the flight plane at `z = 0` and becomes `FixedCover`: ships and shots stop at it. Breakable `BastionField` granite rocks provide the rest of the cover.

`strongpoints` lists the outer strongpoints in site order, and `mod_station` / `second_mod_station` open when the matching one falls, so keep each pair at least 70 units apart. `shield_ring` sets the ring's radius, bar count and bar size. Each half follows the strongpoint it faces.

## Parallax and locales

`Assets/Visuals/Environment/Scenery/Bastion/Sprites/Bastion_Parallax_01.png` through `07.png` supply the distant granite silhouettes for `BastionScenery.asset`. `locale_tints` seeds distinct granite tint and haze values for `OxbloodDusk` and `BasaltEclipse` on first creation, then tunes in the asset.
