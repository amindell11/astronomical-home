"""Export a painted prop source to an FBX for the game's drawn shaders.

  blender -b --factory-startup <prop>.blend --python export_prop_fbx.py -- <out.fbx>
- Drops the mark meshes, the preview ink shells, the camera and the sun.
- Names each hull material by its station key (bone, canvas, ochre, blue, brick, slate); lamps keep theirs.
- Adds "<mesh> / contour" beside every hull mesh: a welded, smooth-shaded copy for the DrawnContour material.
PaintUV is the only UV layer, so it exports as UV0, which is what the paint masks are read through.
"""
import sys

import bmesh
import bpy

out = sys.argv[sys.argv.index("--") + 1]
HULL = ("bone", "canvas", "ochre", "blue", "brick", "slate")

for ob in list(bpy.data.objects):
    if ob.type in ("CAMERA", "LIGHT") or "set" in ob or ob.get("key") == "ink":
        bpy.data.objects.remove(ob, do_unlink=True)


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


for ob in [o for o in bpy.data.objects if o.type == "MESH"]:
    key = ob.get("key")
    if key not in HULL:
        continue
    ob.data = ob.data.copy()
    ob.data.materials.clear()
    ob.data.materials.append(material(f"prop {key}"))
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    for f in bm.faces:
        f.smooth = True
    me = bpy.data.meshes.new(ob.data.name + " contour")
    bm.to_mesh(me)
    bm.free()
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.materials.append(material("prop contour"))
    twin = bpy.data.objects.new(ob.name + " / contour", me)
    for col in ob.users_collection:
        col.objects.link(twin)
    twin.parent = ob.parent
    twin.matrix_basis = ob.matrix_basis.copy()

bpy.ops.export_scene.fbx(
    filepath=out, check_existing=False, use_selection=False, use_active_collection=False,
    object_types={"MESH", "OTHER", "EMPTY"}, use_mesh_modifiers=True, mesh_smooth_type="OFF", use_custom_props=True,
    bake_anim=False, apply_scale_options="FBX_SCALE_ALL")
print("EXPORTED", out, len([o for o in bpy.data.objects if o.type == "MESH"]), "meshes")
