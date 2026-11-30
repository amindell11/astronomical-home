"""Build the six-part review layout and render its two game zooms with Blender 5.1.

blender -b --python field.py -- <path to Vanguard.blend>
"""
import sys
from math import radians
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parents[1]
OLD = HERE.parent / "shoal-fable-r1" / "blend"
NEW = HERE / "blend"
# All six pieces stay at their authored scale. Angles are in degrees.
LAYOUT = {
    "hull-section": ((-15.8, 3.8, 0), (14, -18, -25)),
    "engine-block": ((1.5, 9.2, 0), (-28, 10, 20)),
    "salvage-pod": ((6.8, -0.4, 0), (-18, 8, -6)),
    "snapped-bridge": ((17.1, -4.3, 0), (0, 0, -8)),
    "girder-cluster": ((0.7, -7.1, 0), (8, -10, -20)),
    "gutted-fighter": ((-15.7, -8.5, 0), (4, 3, -35)),
}


def add_piece(scene, name, pos, angles):
    legacy = (OLD / f"{name}.blend").is_file()
    path = (OLD if legacy else NEW) / f"{name}.blend"
    with bpy.data.libraries.load(str(path)) as (src, dst):
        dst.collections = [name, "Ink preview (render only)"] if legacy else src.collections
    group = bpy.data.collections.new(name + " | source")
    for collection in dst.collections:
        group.children.link(collection)
    instance = bpy.data.objects.new(name + " | placement", None)
    scene.collection.objects.link(instance)
    instance.instance_type = "COLLECTION"
    instance.instance_collection = group
    instance.empty_display_size = 0.4
    instance.location = pos
    instance.rotation_euler = tuple(radians(v) for v in angles)
    return instance


def add_vanguard(scene, source):
    with bpy.data.libraries.load(str(source)) as (src, dst):
        dst.objects = [name for name in src.objects
                       if name == "SymmetryOrigin" or name.startswith("MVP ") and "camera" not in name.lower()]
    group = bpy.data.collections.new("Vanguard | scale reference")
    material = bpy.data.materials.new("Vanguard | teal")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = nodes.new("ShaderNodeEmission")
    shader.inputs["Color"].default_value = (0.01, 0.93, 0.74, 1)
    material.node_tree.links.new(shader.outputs[0], nodes.get("Material Output").inputs[0])
    for obj in dst.objects:
        group.objects.link(obj)
        if obj.type == "MESH":
            obj.data.materials.clear()
            obj.data.materials.append(material)
    ship = bpy.data.objects.new("Vanguard | placement", None)
    ship.instance_type = "COLLECTION"
    ship.instance_collection = group
    scene.collection.objects.link(ship)
    ship.location = (-4.6, -0.4, 0)
    ship.rotation_euler.z = radians(-52)
    ship.empty_display_size = 0.2


def render(scene, path, width, height, ortho):
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.camera.data.ortho_scale = ortho
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    source = Path(args[0]).resolve()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    blank = bpy.context.scene
    with bpy.data.libraries.load(str(OLD / "hull-section.blend")) as (src, dst):
        dst.scenes = src.scenes[:1]
    scene = dst.scenes[0]
    bpy.context.window.scene = scene
    bpy.data.scenes.remove(blank)
    # Use the original camera, world and light from the first three kit models.
    for coll in list(scene.collection.children):
        bpy.data.collections.remove(coll)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    sun = bpy.data.objects["sun"]
    sun.rotation_euler = Vector((0.38, 0.22, -0.90)).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = 20
    bpy.context.preferences.filepaths.save_version = 0
    review = HERE / "renders"
    review.mkdir(exist_ok=True)
    for name, (position, rotation) in LAYOUT.items():
        add_piece(scene, name, position, rotation)
    add_vanguard(scene, source)
    # The camera sees navy behind the silhouettes while the original fill lights the kit.
    world = scene.world
    nodes = world.node_tree.nodes
    mix = nodes.new("ShaderNodeMixShader")
    navy = nodes.new("ShaderNodeBackground")
    navy.inputs["Color"].default_value = (0.0056, 0.0068, 0.0194, 1)
    path = nodes.new("ShaderNodeLightPath")
    links = world.node_tree.links
    links.new(path.outputs["Is Camera Ray"], mix.inputs[0])
    links.new(nodes["Background"].outputs[0], mix.inputs[1])
    links.new(navy.outputs[0], mix.inputs[2])
    links.new(mix.outputs[0], nodes.get("World Output").inputs[0])
    scene.render.film_transparent = False
    scene.camera.location = (0, 0, 80)
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.camera.data.ortho_scale = 30 * 1280 / 720
    scene.render.filepath = "//../renders/field-15.png"
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            area.spaces.active.region_3d.view_perspective = "CAMERA"
            area.spaces.active.overlay.show_overlays = False
            area.spaces.active.shading.color_type = "MATERIAL"
    bpy.ops.wm.save_as_mainfile(filepath=str(NEW / "shoal-wreck-field.blend"), compress=True)
    for zoom in (15, 25):
        render(scene, review / f"field-{zoom}.png", 1280, 720, 2 * zoom * 1280 / 720)

    # Photograph the three additions against the same navy and light as the field.
    closeup_directions = {
        "snapped-bridge": (0, 0, 1),
        "girder-cluster": (0, -0.16, 1),
        "gutted-fighter": (5, -7, 6),
    }
    for name, direction in closeup_directions.items():
        obj = scene.objects[name + " | placement"]
        for other in scene.collection.objects:
            if other.instance_type == "COLLECTION":
                other.hide_render = other != obj
        obj.location = (0, 0, 0)
        obj.rotation_euler = (0, 0, 0)
        view = Vector(direction).normalized()
        camera = scene.camera
        camera.location = view * 60
        camera.rotation_euler = (-view).to_track_quat("-Z", "Y").to_euler() if view.z < 0.999 else (0, 0, 0)
        bpy.context.view_layer.update()
        evaluated = bpy.context.evaluated_depsgraph_get()
        points = [inst.matrix_world @ Vector(v)
                  for inst in evaluated.object_instances
                  if inst.is_instance and inst.parent.original == obj and inst.object.type == "MESH"
                  for v in inst.object.bound_box]
        inv = camera.matrix_world.inverted()
        proj = [inv @ pt for pt in points]
        x0, x1 = min(p.x for p in proj), max(p.x for p in proj)
        y0, y1 = min(p.y for p in proj), max(p.y for p in proj)
        camera.location += camera.rotation_euler.to_matrix() @ Vector(((x0+x1)/2, (y0+y1)/2, 0))
        render(scene, review / f"{name}.png", 700, 700, 1.10 * max(x1-x0, y1-y0))


if __name__ == "__main__":
    main()
