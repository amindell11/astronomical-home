"""Render the former and revised tower under the same camera, light and ship placement."""
from math import radians
from pathlib import Path

import bpy


ROUND = Path(__file__).resolve().parents[1]
PREVIOUS = ROUND.parent / "shoal-fable-r3/blend/shoal-wreck-field.blend"


def frame(scene, filename, width, height, view_width):
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.resolution_percentage = 100
    scene.camera.data.ortho_scale = view_width
    scene.render.filepath = str(ROUND / "renders" / filename)
    bpy.ops.render.render(write_still=True)


def portrait(scene, filename):
    tower = scene.objects["snapped-bridge | placement"]
    vanguard = scene.objects["Vanguard (player ship)"]
    for obj in scene.collection.objects:
        if obj.instance_type == "COLLECTION":
            obj.hide_render = obj not in (tower, vanguard)
    tower.location = (0, 0, 0)
    tower.rotation_euler = (0, 0, 0)
    vanguard.location = (-3.95, -3.20, 0)
    vanguard.rotation_euler = (0, 0, radians(-30))
    scene.camera.location = (-0.18, -0.28, 80)
    frame(scene, filename, 896, 810, 10.45)


def main():
    bpy.ops.wm.open_mainfile(filepath=str(PREVIOUS))
    portrait(bpy.context.scene, "previous-tower.png")
    bpy.ops.wm.open_mainfile(filepath=str(PREVIOUS))
    scene = bpy.context.scene
    tower = scene.objects["snapped-bridge | placement"]
    with bpy.data.libraries.load(str(ROUND / "blend/snapped-bridge.blend")) as (available, loaded):
        loaded.collections = available.collections
    tower.instance_collection, = loaded.collections
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.view_layer.update()
    bpy.context.preferences.filepaths.save_version = 0
    scene.render.filepath = "//../renders/field-15.png"
    bpy.ops.wm.save_as_mainfile(filepath=str(ROUND / "blend/shoal-wreck-field.blend"), compress=True)
    for zoom in (15, 25):
        frame(scene, f"field-{zoom}.png", 1280, 720, 2 * zoom * 1280 / 720)
    portrait(scene, "bridge-wing.png")


if __name__ == "__main__":
    main()
