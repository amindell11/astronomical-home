# Shoal tower and shuttle at crew scale

The Vanguard's glass canopy measures 0.158 units across and 0.463 units long. The previous fighter's canopy rail spanned 2.25 units. The new shuttle puts a single pilot behind glass the size of the Vanguard's, forward of a pressure bulkhead. The torn roof opens onto a bay with seven folding seats, two lockers and a boarding step. The shuttle measures 5.34 × 5.48 × 2.31 units, the size of the original fighter.

The port and starboard tower galleries have narrow walkways, doors with 0.196 × 0.410 unit openings and 0.21-unit-high handrails. A second rail runs below each handrail. The snapped face shows two decks behind the outer skin. The tower measures 7.514 × 7.721 × 4.926 units. Its largest change on any axis is 0.037 units.

[Compare both wrecks beside the shaded Vanguard](renders/crew-scale.png) · [Port gallery and crew door](renders/tower-catwalk.png) · [Pilot canopy and open bay](renders/shuttle-bay.png) · [Field at camera size 15](renders/field-15.png) · [Field at camera size 25](renders/field-25.png)

The [field scene](blend/shoal-wreck-field.blend) embeds all six wrecks and the shaded player ship at their authored scales. Each revised wreck also has its own Blender file with one collection to append.

## Rebuild

Run these commands from this directory in the set-dressing evidence checkout with Blender 5.1. The scripts read the preceding rounds' source models and materials. Supply the game checkout's Vanguard model to build the comparison renders.

```sh
blender -b -P scripts/bridge.py
blender -b -P scripts/shuttle.py
blender -b -P scripts/field.py -- /path/to/astronomical-home/art/ships/vanguard/Vanguard.blend
```
