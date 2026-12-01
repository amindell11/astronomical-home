"""Assemble and render the floating remnants of a ruptured capital-ship drive."""
from math import radians
from pathlib import Path
import runpy
from tempfile import TemporaryDirectory

import bpy
from mathutils import Vector

folder = Path(__file__).resolve().parents[1]
yard = folder.parent / "shoal-salvage-yard"
title = "Ruptured drive section"
models = folder / "scripts/breakup"
fore = runpy.run_path(str(models / "fore.py"))["build"]
aft = runpy.run_path(str(models / "aft.py"))["build"]
splinters = runpy.run_path(str(models / "splinters.py"))
designs = {"Forward shell":fore, "Aft machinery barrel":aft, "Severed keel":splinters["build_keel"]}
for i, name in enumerate(("Armor scab","Pressure bottle","Frame elbow","Vent cassette")):
    designs[name] = lambda h, i=i: splinters["build_scrap"](h,i)
placements = [
    ("Forward shell",(-19,-6.3,-1.1),(14,-7,-15)),
    ("Aft machinery barrel",(17,3.5,.5),(-5,5,11)),
    ("Severed keel",(-10,15.2,8.2),(25,32,-13)),
    ("Armor scab",(-33,6.2,7.4),(-28,-12,21)),
    ("Pressure bottle",(-18,6.4,6.2),(32,27,-26)),
    ("Frame elbow",(-25.8,15,9),(32,-17,35)),
    ("Vent cassette",(-2.2,-14.2,-3.8),(-19,-23,28)),
    ("Armor scab",(-5.1,-3.5,8.1),(56,34,-71)),
]

def write_part(path, name, model):
    h = runpy.run_path(str(yard / "scripts/hulk.py"))
    model(h)
    h["b"].finish(name, h["kit"]["materials"](), bpy.context.scene)
    col = bpy.data.collections[name]
    col.asset_mark()
    ink = bpy.data.collections["Ink preview (render only)"]
    for ob in list(ink.objects):
        col.objects.link(ob)
        ink.objects.unlink(ob)
        ob.hide_set(True)
    bpy.data.collections.remove(ink)
    bpy.data.libraries.write(str(path), {col}, compress=True)

with TemporaryDirectory() as scratch:
    parts = {}
    for i, (name,build) in enumerate(designs.items()):
        path = Path(scratch) / f"{i}.blend"
        write_part(path, name, build)
        parts[name] = path

    bpy.ops.wm.open_mainfile(filepath=str(yard / "blend/shoal-salvage-yard.blend"))
    scene = bpy.context.scene
    fighter = bpy.data.objects["Vanguard (player ship)"]
    for ob in list(scene.collection.objects):
        if ob.instance_collection and ob != fighter:
            bpy.data.objects.remove(ob, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    assembly = bpy.data.collections.new(title)
    scene.collection.children.link(assembly)
    assembly.asset_mark()
    sources = {}
    for name,path in parts.items():
        with bpy.data.libraries.load(str(path)) as (source, loaded):
            loaded.collections = [name]
        sources[name], = loaded.collections
    for name,pos,angles in placements:
        obj = bpy.data.objects.new(name + " placement", None)
        assembly.objects.link(obj)
        obj.instance_type = "COLLECTION"
        obj.instance_collection = sources[name]
        obj.empty_display_size = .4
        obj.location = pos
        obj.rotation_euler = tuple(radians(a) for a in angles)
fighter.location = (-3.2,-6.0,0)
fighter.rotation_euler = (0, 0, radians(-90))
scene.name = title + " with Vanguard"
scene.render.resolution_x, scene.render.resolution_y = 1600, 960
scene.render.resolution_percentage = 100
scene.eevee.taa_render_samples = 20
scene.camera.data.clip_end = 400
scene.camera.data.ortho_scale = 78
bpy.context.preferences.filepaths.save_version = 0
for view, direction in (("oblique", (-.64,-1,.59)), ("overhead",(0,0,1))):
    look = Vector(direction).normalized()
    scene.camera.location = Vector((0,2.5,1.5)) + look * 110
    scene.camera.rotation_euler = (-look).to_track_quat("-Z","Y").to_euler() if view=="oblique" else (0,0,0)
    scene.render.filepath = f"//../renders/breakup-{view}.png"
    if view=="oblique":
        bpy.ops.wm.save_as_mainfile(filepath=str(folder / "blend" / "drive-wreck.blend"), compress=True)
    bpy.ops.render.render(write_still=True)
