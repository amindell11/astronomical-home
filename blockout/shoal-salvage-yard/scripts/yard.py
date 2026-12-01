"""Build the Shoal yard and render the models with Blender 5.1."""
from math import radians
from pathlib import Path

import bpy
from mathutils import Vector


ROUND = Path(__file__).resolve().parents[1]
MODELS = ROUND / "blend"
RENDERS = ROUND / "renders"
KIT = ("scrap-ship", "breaker-rig", "mess-hab", "grow-dome",
       "plate-sled", "tow-winch", "stores-raft", "claim-beacon", "cutting-cradle")


def place(container, source, name, location, yaw=0):
    obj = bpy.data.objects.new(name, None)
    container.objects.link(obj)
    obj.instance_type = "COLLECTION"
    obj.instance_collection = source
    obj.empty_display_size = 0.35
    obj.location = location
    obj.rotation_euler.z = radians(yaw)
    return obj


def load_parts():
    parts = {}
    for tag in KIT:
        with bpy.data.libraries.load(str(MODELS / (tag + ".blend"))) as (source, loaded):
            loaded.collections = list(source.collections)
        parts[tag], = loaded.collections
    return parts


def build_camp(parts):
    camp = bpy.data.collections.new("Shoal scrap ship camp")
    camp.asset_mark()
    place(camp, parts["scrap-ship"], "Stripped hull", (0, 0, 0))
    place(camp, parts["mess-hab"], "Crew mess", (-2.80, 1.85, 3.20))
    place(camp, parts["grow-dome"], "Growing beds", (2.25, 2.05, 3.20))
    place(camp, parts["cutting-cradle"], "Frame-mounted torch", (-1.50, -2.67, -1.53), -56)
    hose = bpy.data.curves.new("Water supply to the grow dome", "CURVE")
    hose.dimensions = "3D"
    hose.bevel_depth, hose.bevel_resolution = .061, 2
    hose.resolution_u = 10
    run = hose.splines.new("BEZIER")
    points = [(-.245,1.22,3.57), (.02,1.22,3.47), (.38,1.44,3.39), (.685,1.45,3.57)]
    run.bezier_points.add(len(points)-1)
    for knot, point in zip(run.bezier_points, points):
        knot.co = point
        knot.handle_left_type = knot.handle_right_type = "AUTO"
    hose.materials.append(bpy.data.materials["rope"])
    camp.objects.link(bpy.data.objects.new(hose.name, hose))
    return camp


def setup_view():
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                view = area.spaces.active
                view.region_3d.view_perspective = "CAMERA"
                view.shading.color_type = "MATERIAL"
                view.overlay.show_overlays = False


def render(scene, name, size, ortho):
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.camera.data.ortho_scale = ortho
    scene.render.filepath = str(RENDERS / (name + ".png"))
    bpy.ops.render.render(write_still=True)


def portrait(scene, obj, name, direction, size, margin=1.12):
    cam = scene.camera
    look = Vector(direction).normalized()
    cam.location = look * 80
    cam.rotation_euler = (-look).to_track_quat("-Z", "Y").to_euler() if look.z < .9999 else (0, 0, 0)
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    deps = bpy.context.evaluated_depsgraph_get()
    points = []
    for item in deps.object_instances:
        if item.is_instance and item.parent.original == obj and item.object.type == "MESH":
            if "/ ink" in item.object.name.lower():
                continue
            transform = inv @ item.matrix_world
            points.extend(transform @ v.co for v in item.object.data.vertices)
    left, right = min(v.x for v in points), max(v.x for v in points)
    bottom, top = min(v.y for v in points), max(v.y for v in points)
    cam.location += cam.rotation_euler.to_matrix() @ Vector(((right+left)/2, (top+bottom)/2, 0))
    render(scene, name, size, max(right-left, (top-bottom)*size[0]/size[1])*margin)


def main():
    bpy.ops.wm.open_mainfile(filepath=str(ROUND.parent / "shoal-fable-r4/blend/shoal-wreck-field.blend"))
    scene = bpy.context.scene
    scene.name = "Shoal salvage yard"
    bpy.context.preferences.filepaths.save_version = 0
    scene.eevee.taa_render_samples = 24
    old = {o.name: o for o in scene.collection.objects if o.instance_collection}
    ship = old.pop("Vanguard (player ship)")
    pod = old.pop("salvage-pod | placement")
    for obsolete in old.values():
        bpy.data.objects.remove(obsolete, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    parts = load_parts()
    camp = build_camp(parts)
    c = scene.collection
    place(c, camp, "Camp on the scrap ship", (-10, 6, 0), 16)
    rig = place(c, parts["breaker-rig"], "Breaker at work", (11.8, -9.3, 0), 145)
    bpy.context.view_layer.update()
    sled_center = rig.matrix_world @ Vector((3.15, 1.2, 0))
    place(c, parts["plate-sled"], "Plate sled in the jaws", sled_center, 145)
    place(c, parts["tow-winch"], "Tow winch", (1.3, -9.1, 0), 18)
    place(c, parts["stores-raft"], "Stores on approach", (-20, -9.2, 0), 24)
    place(c, parts["claim-beacon"], "Recovery claim", (-28, -3.4, 0), -16)
    ship.location, ship.rotation_euler = (-5, -4.0, 0), (0, 0, radians(-48))
    pod.location, pod.rotation_euler = (11.1, 12.0, 0), (0, 0, radians(-10))
    scene.camera.location, scene.camera.rotation_euler = (0, 0, 80), (0, 0, 0)
    scene.camera.data.ortho_scale = 50*16/9
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.resolution_percentage = 100
    scene.render.filepath = "//../renders/yard-25.png"
    setup_view()
    bpy.ops.wm.save_as_mainfile(filepath=str(MODELS / "shoal-salvage-yard.blend"), compress=True)
    render(scene, "yard-25", (1280, 720), 50*16/9)
    scene.camera.location = (-9, 3.5, 80)
    render(scene, "yard-15", (1280, 720), 30*16/9)

    for ob in c.objects:
        if ob.instance_collection:
            ob.hide_render = True
    specimen = place(c, camp, "Review placement", (0, 0, 0))
    loaded_rig = bpy.data.collections.new("Loaded breaker preview")
    place(loaded_rig, parts["breaker-rig"], "Breaker frame", (0, 0, 0))
    place(loaded_rig, parts["plate-sled"], "Reclaimed plates", (3.15, 1.2, 0))
    specimen.instance_collection = loaded_rig
    portrait(scene, specimen, "breaker-at-work", (.24,-.70,.9), (1180,770), 1.13)
    views = {
        "scrap-ship": (-.4,-.75,1), "breaker-rig": (.24,-.63,1), "mess-hab": (.36,-.72,1),
        "grow-dome": (.28,-.48,1), "plate-sled": (.3,-.62,1), "tow-winch": (.3,-.62,1),
        "cutting-cradle": (.20,-.76,1), "stores-raft": (.35,-.6,1), "claim-beacon": (.32,-.55,1),
    }
    for tag, view in views.items():
        specimen.instance_collection = parts[tag]
        portrait(scene, specimen, tag, view, (840,610))

    specimen.instance_collection = camp
    portrait(scene, specimen, "scrap-ship-camp", (-.4,-.93,.89), (1600,950), 1.08)
    c.children.link(camp)
    for placement in list(c.objects):
        if placement.instance_type == "COLLECTION":
            bpy.data.objects.remove(placement, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    scene.name = "Scrap ship with salvage camp"
    scene.render.filepath = "//../renders/scrap-ship-camp.png"
    bpy.ops.wm.save_as_mainfile(filepath=str(MODELS / "scrap-ship-camp.blend"), compress=True)


if __name__ == "__main__":
    main()
