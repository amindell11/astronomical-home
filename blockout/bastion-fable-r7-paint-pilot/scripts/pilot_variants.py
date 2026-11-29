"""Paint pilot, step 3: one copy of the unwrapped source per mark set, so station_paint can bake each.

  blender -b --factory-startup --python pilot_variants.py -- <dir holding generator.blend>
Writes region/, clean/ and worn/ beside it. The worn copy carries the clean marks too.
"""
import sys
from pathlib import Path

import bpy

base = Path(sys.argv[sys.argv.index("--") + 1])
for name, sets in (("region", ("region",)), ("clean", ("clean",)), ("worn", ("clean", "worn"))):
    bpy.ops.wm.open_mainfile(filepath=str(base / "generator.blend"))
    for ob in bpy.data.objects:
        if "set" in ob:
            if ob["set"] in sets:
                ob["key"] = "mark"
            elif "key" in ob:
                del ob["key"]
    (base / name).mkdir(exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(base / name / "generator.blend"))
    print("VARIANT", name)
