# Shoal bridge wings

The high side of the snapped tower carries an enclosed command-deck wing with two amber lookout panes at its outer corner. On the low side, two ribs and a torn piece of hull mark the remains of its counterpart. Their reach and the space between the ribs keep the wreck readable from the play camera.

[Compare the two towers at the same scale](renders/tower-comparison.png) · [Field at camera size 15](renders/field-15.png) · [Field at camera size 25](renders/field-25.png)

The comparison shows the same Vanguard, camera angle, lighting and framing in both panels. The [standalone tower](blend/snapped-bridge.blend) can be placed by appending its collection. The [field](blend/shoal-wreck-field.blend) includes all six wrecks and the shaded player ship.

## Rebuild

Run from this directory in the evidence checkout with Blender 5.1. The comparison sheet uses Pillow.

```sh
blender -b -P scripts/bridge.py
blender -b -P scripts/field.py
python scripts/comparison.py
```
