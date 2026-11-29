"""Bastion props, round 8, step 3: one copy of each unwrapped source per mark set, for station_paint to bake.

  blender -b --factory-startup --python painted_variants.py -- <work dir> <tag> [tag ...]
Writes <work dir>/<tag>/<set>/<tag>.blend for each set the prop has (ink, bone, red) and prints "SET <tag> <set>".
"""
import sys
from pathlib import Path

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
work = Path(args[0])
for tag in args[1:]:
    source = work / tag / f"{tag}.blend"
    bpy.ops.wm.open_mainfile(filepath=str(source))
    for group in sorted({ob["set"] for ob in bpy.data.objects if "set" in ob}):
        bpy.ops.wm.open_mainfile(filepath=str(source))
        for ob in bpy.data.objects:
            if "set" in ob:
                if ob["set"] == group:
                    ob["key"] = "mark"
                elif "key" in ob:
                    del ob["key"]
        (work / tag / group).mkdir(exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(work / tag / group / f"{tag}.blend"))
        print("SET", tag, group)
