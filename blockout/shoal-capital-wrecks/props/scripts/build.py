"""Build one Shoal prop and render it beside the salvage yard's Vanguard."""
from math import atan2, radians
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import runpy
import sys

import bpy
from mathutils import Vector, Quaternion

folder = Path(__file__).resolve().parents[1]
yard = folder.parents[1] / "shoal-salvage-yard"
titles = {"radiator":"Folded radiator", "mirror":"Broken mirror cradle",
          "lift":"Jammed cargo lift", "receiver":"Coolant receiver",
          "lifeboats":"Lifeboat rack", "capstan":"Salvage capstan",
          "hangar":"Hangar bay", "turbine":"Turbine and generator",
          "stern":"Split thrust saddle", "fin":"Sheared keel fin"}
tag, = sys.argv[sys.argv.index("--")+1:]
title = titles[tag]
design = runpy.run_path(str(folder / "scripts" / (tag+".py")))
h = runpy.run_path(str(yard / "scripts/hulk.py"))
design["build"](h)
_, tris = h["b"].finish(title,h["kit"]["materials"](),bpy.context.scene)
prop = bpy.data.collections[title]
prop.asset_mark()
ink = bpy.data.collections["Ink preview (render only)"]
for obj in list(ink.objects):
    prop.objects.link(obj)
    ink.objects.unlink(obj)
    obj.hide_set(True)
bpy.data.collections.remove(ink)

with TemporaryDirectory() as tmp:
    part = Path(tmp)/"prop.blend"
    bpy.data.libraries.write(str(part),{prop},compress=True)
    bpy.ops.wm.open_mainfile(filepath=str(yard / "blend/shoal-salvage-yard.blend"))
    scene = bpy.context.scene
    fighter = bpy.data.objects["Vanguard (player ship)"]
    for obj in list(scene.collection.objects):
        if obj.instance_collection and obj != fighter:
            bpy.data.objects.remove(obj,do_unlink=True)
    for inherited in bpy.data.collections:
        if inherited.asset_data:
            inherited.asset_clear()
        inherited.use_fake_user=False
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    with bpy.data.libraries.load(str(part)) as (source, loaded):
        loaded.collections = [title]
    prop, = loaded.collections
    scene.collection.children.link(prop)

def limits(values):
    return min(values),max(values)

bpy.context.view_layer.update()
vertices = [obj.matrix_world @ v.co for obj in prop.all_objects
            if obj.type=="MESH" and "/ ink" not in obj.name.lower() for v in obj.data.vertices]
dims = [hi-lo for axis in range(3) for lo,hi in [limits([p[axis] for p in vertices])]]
fighter_points = []
inv = fighter.matrix_world.inverted()
for entry in bpy.context.evaluated_depsgraph_get().object_instances:
    if entry.is_instance and entry.parent.original==fighter and entry.object.type=="MESH" and "/ ink" not in entry.object.name.lower():
        mat = inv @ entry.matrix_world
        fighter_points.extend(mat @ v.co for v in entry.object.data.vertices)
fighter_span = max(max(p[i] for p in fighter_points)-min(p[i] for p in fighter_points) for i in range(3))
assert abs(fighter_span-2)<.05, fighter_span
scene.name = title + " with Vanguard"
scene.eevee.taa_render_samples = 20
scene.render.resolution_x, scene.render.resolution_y = 1400,900
scene.render.resolution_percentage = 100
scene.render.image_settings.color_mode = "RGBA"
scene.camera.data.clip_end = 500
scene.render.film_transparent = False
bpy.context.preferences.filepaths.save_version = 0
report = {"name":title,"xyz":dims,"fighter":fighter_span,"triangles":tris,"width":{}}

def frame(view,look):
    look = Vector(look).normalized()
    rot = (-look).to_track_quat("-Z","Y") if view=="oblique" else Quaternion()
    right, up = rot @ Vector((1,0,0)), rot @ Vector((0,1,0))
    x0,x1 = limits([p.dot(right) for p in vertices])
    y0,y1 = limits([p.dot(up) for p in vertices])
    # Put the fighter just beyond the silhouette, at the yard flight height.
    target = right*(x1+2.6) + up*(y0+.24*(y1-y0))
    fighter.location = target - look*(target.z/look.z)
    heading = Vector((right.x,right.y,0)).normalized()
    fighter.rotation_euler = (0,0,atan2(heading.y,heading.x)-radians(72))
    bpy.context.view_layer.update()
    for p in fighter_points:
        q=fighter.matrix_world @ p
        u,v=q.dot(right),q.dot(up)
        x0,x1,y0,y1=min(x0,u),max(x1,u),min(y0,v),max(y1,v)
    width=max(x1-x0,(y1-y0)*scene.render.resolution_x/scene.render.resolution_y)*1.10
    scene.camera.rotation_euler=rot.to_euler()
    scene.camera.location=right*((x0+x1)/2)+up*((y0+y1)/2)+look*150
    scene.camera.data.ortho_scale=width
    report["width"][view]=width
    scene.render.filepath="//../renders/"+tag+("-top" if view=="overhead" else "")+".png"
    if view=="oblique":
        if tag in ("hangar", "turbine", "stern", "fin"):
            for screen in bpy.data.screens:
                for area in screen.areas:
                    if area.type == "VIEW_3D":
                        space = area.spaces.active
                        space.region_3d.view_rotation = rot
                        space.region_3d.view_distance = width * .93
                        space.region_3d.view_location = right*((x0+x1)/2)+up*((y0+y1)/2)
                        space.region_3d.view_perspective = "ORTHO"
                        space.shading.color_type = "MATERIAL"
        bpy.ops.wm.save_as_mainfile(filepath=str(folder/"blend"/(tag+".blend")),compress=True)
    bpy.ops.render.render(write_still=True)

frame("oblique",design.get("VIEW",(-.45,-1,.60)))
frame("overhead",(0,0,1))
(folder/"renders"/(tag+".json")).write_text(json.dumps(report,indent=2)+"\n")
print("PROP",report)
