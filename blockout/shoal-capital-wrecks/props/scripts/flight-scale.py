"""Place both salvage props around the Vanguard at the flight camera's base zoom."""
from math import radians
from pathlib import Path

import bpy
from mathutils import Euler, Vector
from bpy_extras.object_utils import world_to_camera_view

folder = Path(__file__).resolve().parents[1]
bpy.ops.wm.open_mainfile(filepath=str(folder / "blend/hangar.blend"))
scene = bpy.context.scene
scene.name = "Shoal salvage at flight scale"
hangar = bpy.data.collections["Hangar bay"]
scene.collection.children.unlink(hangar)
with bpy.data.libraries.load(str(folder / "blend/turbine.blend")) as (_, assets):
    assets.collections = ["Turbine and generator"]
turbine, = assets.collections
ship = bpy.data.objects["Vanguard (player ship)"]
ship.location = (0,0,0)
ship.rotation_euler = (0,0,radians(-18))
poses = [(hangar, (-9,2,.0), (0,0,21)), (turbine, (9,-2,0), (12,-24,-27))]
camera = scene.camera
camera.location = (0,0,80)
camera.rotation_euler = (0,0,0)
scene.render.resolution_x, scene.render.resolution_y = 1920,1080
scene.render.resolution_percentage = 100
camera.data.type = "ORTHO"
camera.data.ortho_scale = 30 * scene.render.resolution_x / scene.render.resolution_y
camera.data.clip_end = 150
for collection, origin, angles in poses:
    placed = bpy.data.objects.new(collection.name + " placement",None)
    scene.collection.objects.link(placed)
    placed.instance_type = "COLLECTION"
    placed.instance_collection = collection
    placed.location = origin
    placed.rotation_euler = Euler(tuple(radians(v) for v in angles))
    bpy.context.view_layer.update()
    corners = [world_to_camera_view(scene,camera,placed.matrix_world @ obj.matrix_world @ v.co)
               for obj in collection.all_objects if obj.type=="MESH" and not obj.name.endswith("/ ink")
               for v in obj.data.vertices]
    print(collection.name, "frame width and height (%)",
          round(100*(max(q.x for q in corners)-min(q.x for q in corners)),1),
          round(100*(max(q.y for q in corners)-min(q.y for q in corners)),1))
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=="VIEW_3D":
            area.spaces.active.region_3d.view_perspective = "CAMERA"
scene.render.filepath = "//../renders/flight-scale.png"
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/"blend/flight-scale.blend"),compress=True)
bpy.ops.render.render(write_still=True)
