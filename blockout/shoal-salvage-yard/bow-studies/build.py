"""Build and render a camp-mounted bow study with Blender."""
from pathlib import Path
import runpy
import sys
from tempfile import TemporaryDirectory

import bpy
from mathutils import Vector


studies = Path(__file__).resolve().parent
yard = studies.parent
name, = sys.argv[sys.argv.index("--") + 1:]
forebody = runpy.run_path(str(studies / (name + ".py")))["build"]
hulk = runpy.run_path(str(yard / "scripts/hulk.py"))
with TemporaryDirectory() as scratch:
    hull = Path(scratch) / "hull.blend"
    hulk["build_hull"](lambda: forebody(hulk), hull)
    bpy.ops.wm.open_mainfile(filepath=str(yard / "blend/scrap-ship-camp.blend"))
    placement = bpy.data.objects["Stripped hull"]
    with bpy.data.libraries.load(str(hull)) as (source, loaded):
        loaded.collections = ["Scrap ship"]
    placement.instance_collection, = loaded.collections
    bpy.ops.outliner.orphans_purge(do_recursive=True)

scene = bpy.context.scene
scene.name = "Shoal wreck | " + name
scene.render.resolution_x, scene.render.resolution_y = 1040, 590
scene.render.resolution_percentage = 100
scene.eevee.taa_render_samples = 20
scene.camera.data.ortho_scale = 41
scene.render.image_settings.color_mode = "RGBA"
bpy.context.preferences.filepaths.save_version = 0

for view, direction in (("oblique", (-.4, -.93, .89)), ("overhead", (0, 0, 1))):
    look = Vector(direction).normalized()
    scene.camera.location = look * 80
    scene.camera.rotation_euler = (-look).to_track_quat("-Z", "Y").to_euler() if view == "oblique" else (0, 0, 0)
    scene.render.film_transparent = view == "overhead"
    scene.render.filepath = str(studies / f"{name}-{view}.png")
    if view == "oblique":
        scene.render.filepath = f"//{name}-{view}.png"
        bpy.ops.wm.save_as_mainfile(filepath=str(studies / (name + ".blend")), compress=True)
    bpy.ops.render.render(write_still=True)
