"""Export a painted prop source to an FBX for the game's drawn shaders, with its loose parts rigged to sway.

  blender -b --factory-startup <prop>.blend --python export_prop_fbx.py -- <out.fbx> [scale]
- Drops the mark meshes, the preview ink shells, the camera and the sun.
- Names each hull material by its station key (bone, canvas, ochre, blue, brick, slate); lamps keep theirs.
- Adds "<mesh> / contour" beside every hull mesh: a welded, smooth-shaded copy for the DrawnContour material.
- Loose parts (cloth, cables, ropes, chains, hung lanterns) are skinned to sway bones. A vertex's weight
  comes from how far it sits from the rigid body, so ends that touch the body stay put and free ends or
  the middle of a slack line move most. Bones "<part>.sway1..4" run from near the body to farthest;
  the last one sits at the part's reach from the origin so the game can read how far it may move.
- Loose parts are fattened a little so cables and cloth edges stay wider than a pixel at game zoom.
- Meshes whose faces are mostly outward but have a few inside-out get those faces turned.
PaintUV is the only UV layer, so it exports as UV0, which is what the paint masks are read through.
"""
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index("--") + 1:]
out, SCALE = args[0], float(args[1]) if len(args) > 1 else 1.0
HULL = ("bone", "canvas", "ochre", "blue", "brick", "slate")
LOOSE = ("Pennant A", "Cables A", "Banner B", "Cables B", "Tags B", "Chain", "Banner", "Ropes", "Lantern drop",
         "Cable coil", "Cables")
BANDS = 4
DEAD = 0.06      # this close to the body counts as fixed
FATTEN = 0.03    # added to every loose surface along its normal, in exported units

for ob in list(bpy.data.objects):
    if ob.type in ("CAMERA", "LIGHT") or "set" in ob or ob.get("key") == "ink":
        bpy.data.objects.remove(ob, do_unlink=True)


def material(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def group_of(ob):
    return ob.name.split(" / ")[0]


meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for ob in meshes:
    ob.data = ob.data.copy()

if SCALE != 1.0:   # bake the size into the meshes and pivots, so the prefab root stays at scale 1
    for ob in meshes:
        ob.data.transform(Matrix.Scale(SCALE, 4))
    for ob in bpy.data.objects:
        ob.location = ob.location * SCALE
bpy.context.view_layer.update()

# Inside-out faces: turn them where a closed mesh has only a few.
turned = 0
for ob in meshes:
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    before = [f.normal.copy() for f in bm.faces]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    flips = sum(1 for f, n in zip(bm.faces, before) if f.normal.dot(n) < 0)
    if 0 < flips < 0.2 * len(bm.faces):
        bm.to_mesh(ob.data)
        turned += flips
    bm.free()

# Loose parts: fatten, then weight by distance from the rigid body.
loose = [o for o in meshes if group_of(o) in LOOSE]
rigid = [o for o in meshes if group_of(o) not in LOOSE]
reach = {}
if loose and rigid:
    body = bmesh.new()
    for ob in rigid:
        tmp = bmesh.new()
        tmp.from_mesh(ob.data)
        tmp.transform(ob.matrix_world)
        me = bpy.data.meshes.new("tmp")
        tmp.to_mesh(me)
        tmp.free()
        body.from_mesh(me)
        bpy.data.meshes.remove(me)
    bmesh.ops.triangulate(body, faces=body.faces[:])
    tree = BVHTree.FromBMesh(body)

    for ob in loose:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        welded = {}
        for v in bm.verts:   # one normal per position, so split edges do not open when fattened
            key = (round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))
            welded.setdefault(key, Vector((0, 0, 0)))
            for f in v.link_faces:
                welded[key] = welded[key] + f.normal * f.calc_area()
        for v in bm.verts:
            n = welded[(round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4))]
            if n.length > 1e-9:
                v.co = v.co + n.normalized() * FATTEN
        bm.to_mesh(ob.data)
        bm.free()

    dist = {}
    for ob in loose:
        ds = []
        for v in ob.data.vertices:
            hit = tree.find_nearest(ob.matrix_world @ v.co)
            ds.append(max(0.0, (hit[3] if hit[0] is not None else 0.0) - DEAD))
        dist[ob.name] = ds
        g = group_of(ob)
        reach[g] = max(reach.get(g, 0.0), max(ds) if ds else 0.0)
    reach = {g: r for g, r in reach.items() if r > 0.15}

    arm_data = bpy.data.armatures.new("Sway")
    arm = bpy.data.objects.new("Sway", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    rest = arm_data.edit_bones.new("rest")
    rest.head, rest.tail = (0, 0, 0), (0, 0.2, 0)
    for g, r in reach.items():
        for k in range(1, BANDS + 1):
            b = arm_data.edit_bones.new(f"{g}.sway{k}")
            at = Vector((0, 0, r * k / BANDS))
            b.head, b.tail = at, at + Vector((0, 0.2, 0))
            b.parent = rest
    bpy.ops.object.mode_set(mode="OBJECT")

    for ob in loose:
        g = group_of(ob)
        if g not in reach:
            continue
        names = ["rest"] + [f"{g}.sway{k}" for k in range(1, BANDS + 1)]
        vgs = [ob.vertex_groups.new(name=n) for n in names]
        for i, d in enumerate(dist[ob.name]):
            x = min(1.0, d / reach[g]) * BANDS
            lo = min(int(x), BANDS - 1)
            f = x - lo
            if f < 1.0:
                vgs[lo].add([i], 1.0 - f, "REPLACE")
            if f > 0.0:
                vgs[lo + 1].add([i], f, "REPLACE")
        mod = ob.modifiers.new("Sway", "ARMATURE")
        mod.object = arm

for ob in meshes:
    key = ob.get("key")
    if key not in HULL:
        continue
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
    for vg in ob.vertex_groups:   # the welded copy keeps its weights; it needs the same group names to use them
        twin.vertex_groups.new(name=vg.name)
    for m in ob.modifiers:
        if m.type == "ARMATURE":
            twin.modifiers.new("Sway", "ARMATURE").object = m.object

bpy.ops.export_scene.fbx(
    filepath=out, check_existing=False, use_selection=False, use_active_collection=False,
    object_types={"MESH", "OTHER", "EMPTY", "ARMATURE"}, use_mesh_modifiers=False, mesh_smooth_type="OFF",
    use_custom_props=True, bake_anim=False, add_leaf_bones=False, apply_scale_options="FBX_SCALE_ALL")
print("EXPORTED", out, len([o for o in bpy.data.objects if o.type == "MESH"]), "meshes; turned faces", turned,
      "; reach", {g: round(r, 2) for g, r in reach.items()})
