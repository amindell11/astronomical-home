"""Geometry audit of an exported prop FBX: holes, flipped faces, coincident faces, thin parts.

blender -b --factory-startup --python audit_fbx.py -- <a.fbx> [<b.fbx> ...]
"""
import sys

import bmesh
import bpy
from mathutils.bvhtree import BVHTree

paths = sys.argv[sys.argv.index("--") + 1:]
for path in paths:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()
    name = path.replace("\\", "/").split("/")[-1]
    hull = [o for o in bpy.data.objects if o.type == "MESH" and "contour" not in o.name]
    tot = dict(open=0, nonman=0, flipped=0, sliver=0, faces=0, concave=0)
    worst = []
    trees = []
    for ob in hull:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.transform(ob.matrix_world)
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
        bm.normal_update()
        op = sum(1 for e in bm.edges if len(e.link_faces) == 1)
        nm = sum(1 for e in bm.edges if len(e.link_faces) > 2)
        before = [f.normal.copy() for f in bm.faces]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        fl = sum(1 for f, n in zip(bm.faces, before) if f.normal.dot(n) < 0) if op == 0 else -1
        sl = sum(1 for f in bm.faces if f.calc_area() < 1e-6)
        cc = sum(1 for f in bm.faces if len(f.verts) > 4 and any(not l.is_convex for l in f.loops))
        dims = sorted(ob.dimensions)
        tot["open"] += op
        tot["nonman"] += nm
        tot["flipped"] += max(fl, 0)
        tot["sliver"] += sl
        tot["concave"] += cc
        tot["faces"] += len(bm.faces)
        if op or nm or fl > 0 or sl or cc:
            worst.append(f"    {ob.name}: open_edges={op} nonmanifold={nm} flipped={fl} slivers={sl} concave_ngons={cc} mat={ob.data.materials[0].name if ob.data.materials else None}")
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        trees.append((ob, bm, BVHTree.FromBMesh(bm, epsilon=0.0)))
    # coincident faces between parts: near-parallel triangles closer than 4 mm with overlapping area
    coin = {}
    for i in range(len(trees)):
        oa, ba, ta = trees[i]
        ba.faces.ensure_lookup_table()
        for j in range(i + 1, len(trees)):
            ob_, bb, tb = trees[j]
            bb.faces.ensure_lookup_table()
            n = 0
            for fa in ba.faces:
                c = fa.calc_center_median()
                hit = tb.find_nearest(c, 0.004)
                if hit[0] is None:
                    continue
                if hit[1].dot(fa.normal) > 0.999 and fa.calc_area() > 1e-4:
                    n += 1
            if n:
                coin[(oa.name, ob_.name)] = n
    for oa, ba, ta in trees:
        n = 0
        for fa in ba.faces:
            c = fa.calc_center_median()
            vs = set(v.index for v in fa.verts)
            for co, nrm, idx, dist in ta.find_nearest_range(c, 0.004):
                if idx == fa.index or nrm.dot(fa.normal) < 0.999:
                    continue
                fb = ba.faces[idx]
                if vs & set(v.index for v in fb.verts):
                    continue
                n += 1
                break
        if n:
            print(f"    SELF-COINCIDENT {n:4d} tris: {oa.name}")
    thin = sorted(((min(d for d in o.dimensions if d > 1e-5), o.name) for o in hull))[:4]
    print(f"== {name}: {len(hull)} hull meshes, {tot['faces']} faces | open={tot['open']} nonmanifold={tot['nonman']} flipped={tot['flipped']} slivers={tot['sliver']} concave_ngons={tot['concave']}")
    for w in worst[:14]:
        print(w)
    if len(worst) > 14:
        print(f"    ... {len(worst) - 14} more")
    for (a, b), n in sorted(coin.items(), key=lambda kv: -kv[1])[:10]:
        print(f"    COINCIDENT {n:4d} tris: {a}  <->  {b}")
    print("    thinnest:", ", ".join(f"{n} {d:.3f}" for d, n in thin))
    for _, bm, _ in trees:
        bm.free()
