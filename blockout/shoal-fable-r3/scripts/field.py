"""Rebuild the field and its same-scale comparison in Blender 5.1.

blender -b -P scripts/field.py -- /path/to/Vanguard.blend
"""
from math import radians
from pathlib import Path
import sys

import bpy

HERE = Path(__file__).resolve().parents[1]
PREVIOUS = HERE.parent / "shoal-fable-r2" / "blend" / "shoal-wreck-field.blend"
sys.path.insert(0, str(HERE / "scripts"))
from vanguard import add_vanguard


def replace_wreck(scene, previous_name, filename):
    instance = scene.objects[previous_name + " | placement"]
    path = HERE / "blend" / f"{filename}.blend"
    with bpy.data.libraries.load(str(path)) as (source, loaded):
        loaded.collections = list(source.collections)
    collection, = loaded.collections
    instance.instance_collection = collection
    instance.name = filename + " | placement"
    return instance


def render(scene, filename, width, height, ortho_width):
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.camera.data.ortho_scale = ortho_width
    scene.render.filepath = str(HERE / "renders" / filename)
    bpy.ops.render.render(write_still=True)


def main():
    source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    bpy.ops.wm.open_mainfile(filepath=str(PREVIOUS))
    scene = bpy.context.scene
    tower = replace_wreck(scene, "snapped-bridge", "snapped-bridge")
    shuttle = replace_wreck(scene, "gutted-fighter", "stripped-shuttle")
    old_ship = scene.objects["Vanguard | placement"]
    placement = old_ship.matrix_world.copy()
    bpy.data.objects.remove(old_ship, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    ship = add_vanguard(scene, source)
    ship.matrix_world = placement
    scene.eevee.taa_render_samples = 32
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.view_layer.update()
    scene.render.filepath = "//../renders/field-15.png"
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "blend/shoal-wreck-field.blend"), compress=True)
    for zoom in (15, 25):
        render(scene, f"field-{zoom}.png", 1280, 720, 2 * zoom * 1280 / 720)

    for obj in scene.collection.objects:
        if obj.instance_type == "COLLECTION":
            obj.hide_render = obj not in (tower, shuttle, ship)
    tower.location = (-4.35, 0.30, 0)
    tower.rotation_euler = (0, 0, 0)
    shuttle.location = (4.50, -0.20, 0)
    shuttle.rotation_euler = (radians(15), radians(-10), radians(-25))
    ship.location = (0.63, 0.52, 0)
    ship.rotation_euler = (0, 0, radians(-30))
    scene.camera.location = (0, 0, 80)
    render(scene, "crew-scale.png", 1920, 992, 18.2)

    shuttle.hide_render = True
    tower.location = (0, 0, 0)
    ship.location = (-4.05, -2.33, 0)
    scene.camera.location = (-2.45, -1.50, 80)
    render(scene, "tower-catwalk.png", 1440, 960, 6.1)

    tower.hide_render = True
    shuttle.hide_render = False
    shuttle.location = (0, 0, 0)
    shuttle.rotation_euler = (radians(18), radians(-12), radians(-18))
    ship.location = (-2.16, -1.33, 0)
    ship.rotation_euler = (0, 0, radians(160))
    scene.camera.location = (-0.55, -0.50, 80)
    render(scene, "shuttle-bay.png", 1440, 960, 7.8)


if __name__ == "__main__":
    main()
