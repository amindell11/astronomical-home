# Shoal wreck field

The snapped bridge tower, girder cluster and gutted fighter complete the [six-piece wreck concept](../../concepts/r1/p2-shoal-wreck-kit-1.png). Append the sole collection from any of their files in `blend/` to place that part as a unit. The field scene contains all six wrecks as independently movable collection instances. The teal ship is the two-unit Vanguard, included for scale.

[Compare the three additions with the concept](renders/shoal-parts.png) · [Field at camera size 15](renders/field-15.png) · [Field at camera size 25](renders/field-25.png) · [Open the field in Blender](blend/shoal-wreck-field.blend)

These are Blender renders at 1280 × 720. The two camera sizes are orthographic half-heights in game units. Both frames use the same placements. Collision and the Shoal ambush still belong to the sector implementation on [the wreck field issue](https://github.com/amindell11/astronomical-home/issues/1830).

## Rebuild

With Blender 5.1, run these from this directory. The scripts read the preceding round's materials and model helpers from this evidence branch. Pass the path to the game's Vanguard source for the field render. The comparison sheet uses Python and Pillow.

```sh
blender -b -P scripts/bridge.py
blender -b -P scripts/girders.py
blender -b -P scripts/fighter.py
blender -b -P scripts/field.py -- /path/to/astronomical-home/art/ships/vanguard/Vanguard.blend
python scripts/sheet.py
```
