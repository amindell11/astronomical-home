"""Blender 5.1: blender -b --factory-startup -P build_bastion_field_rocks.py -- OUT [--blend FILE] [NAMES...]

OUT/export holds the seven named FBX packs. The packed source defaults to OUT/Bastion Field Rocks.blend.
Passing an export directory named "export" also works with the original pack-building invocation.
The source collection of each rock contains its complete coincident export geometry.
"""
import argparse
import base64
import zlib
from collections import defaultdict
import math
from pathlib import Path
import sys

import bpy
import bmesh
import numpy as np
import openvdb
from mathutils import Vector, Euler
from mathutils.bvhtree import BVHTree

# Each positive mass is a chipped crag fitted between two points with elliptical shoulders.
# The negative masses remove material where a quarry face or a flank has collapsed.


def crag(start, end, width, thickness):
    return (start, end, width, thickness)


ROCKS = {
    "Boulder": (7, 310, 41, (1.08, .92, .91), [
        crag((-.58, -.25, -.30), (.44, .28, .40), .83, .81),
        crag((-.18, -.04, .06), (1.05, -.31, .43), .57, .52),
        crag((-.89, .50, .15), (-.24, .12, -.35), .51, .51)],
        [((.33, -.76, .50), (.48, .50, .55))]),
    "Pillar": (15, 382, 93, (.87, 1.24, 1), [
        crag((-.32, -.92, -.49), (.39, 1.24, .74), .47, .47),
        crag((-.45, -.87, -.38), (-.37, .39, .55), .46, .43),
        crag((-.06, -.74, -.51), (.48, .12, .10), .42, .51),
        crag((.03, .03, .12), (-.29, .79, .73), .25, .28)],
        [((-.47, .40, .35), (.27, .23, .40))]),
    "Ridge": (24, 472, 172, (1.22, 1, .92), [
        crag((-1.20, -.12, -.32), (1.25, .12, .05), .57, .49),
        crag((-.91, -.12, -.28), (-.66, .24, .63), .47, .48),
        crag((-.52, .10, -.19), (-.15, .60, .76), .39, .44),
        crag((-.02, -.03, -.23), (.46, .35, .59), .42, .45),
        crag((.56, -.06, -.28), (1.24, .31, .33), .36, .41)],
        [((-.23, -.43, .11), (.52, .59, .79))]),
    "Wedge": (34, 486, 215, (1.07, 1.09, 1.03), [
        crag((-.58, -.70, -.42), (.48, .94, .12), .77, .56),
        crag((-.83, -.50, -.30), (-.57, .06, .86), .55, .52),
        crag((.14, -.49, -.35), (.76, -.55, .34), .46, .45),
        crag((.01, .15, -.24), (.69, 1.02, .29), .44, .40)],
        [((.02, -.08, .69), (.65, .72, .58)), ((.86, .52, .13), (.35, .43, .47))]),
    "Slab": (50, 518, 317, (1.30, 1.10, .78), [
        crag((-1.01, -.35, -.35), (.74, .07, .12), .87, .49),
        crag((-.78, .00, -.29), (-.54, .82, .25), .63, .34),
        crag((-.35, -.56, -.14), (.68, -.46, .38), .53, .33),
        crag((.19, .08, -.23), (1.13, .61, .14), .51, .37),
        crag((-.71, .08, .04), (.02, .26, .45), .39, .24)],
        [((.20, .79, .15), (.47, .46, .51)), ((-.62, -.92, .19), (.35, .31, .44))]),
    "Split": (85, 608, 411, (1.06, 1.10, 1), [
        crag((-.76, -.56, -.37), (-.60, .89, .38), .63, .64),
        crag((.40, -.84, -.19), (.57, .58, .41), .70, .67),
        crag((-.45, -.64, -.57), (.48, .35, -.34), .70, .62),
        crag((-.74, .02, .15), (-.83, .53, .80), .36, .37),
        crag((.18, -.35, .13), (.59, -.51, .79), .45, .36)],
        [((.01, .96, .20), (.49, .48, .65))]),
    "Block": (115, 642, 782, (1.04, 1.01, 1), [
        crag((-.52, -.48, -.75), (.31, .35, .57), .91, .91),
        crag((-.75, -.12, -.41), (-.64, .71, .76), .60, .56),
        crag((.25, -.61, -.32), (.82, -.39, .72), .55, .53),
        crag((.25, .24, -.38), (.88, .78, .13), .48, .49),
        crag((-.60, -.52, .03), (-.13, -.64, .93), .42, .39)],
        [((.06, -.27, .93), (.49, .55, .59)), ((.89, .09, .17), (.49, .50, .46)),
         ((-.54, .86, -.37), (.51, .38, .39))])
}

# Emergent rock teeth and broken rim ledges are described heel-to-tip.
SPURS = {
    "Boulder": [((.18, -.10, .14), (1.33, -.43, .47), .48, .38),
                ((-.35, .18, -.13), (-.88, .72, .27), .36, .34)],
    "Pillar": [((.07, .52, .06), (.45, 1.47, .81), .35, .34),
               ((-.31, -.16, -.10), (-.78, .27, .58), .36, .30),
               ((-.04, -.54, -.03), (.59, -.30, .31), .30, .28)],
    "Ridge": [((-.98, .02, -.18), (-.88, .52, .76), .47, .41),
              ((-.39, .08, -.20), (-.19, .85, .84), .36, .37),
              ((.31, .03, -.04), (.61, .64, .61), .35, .34),
              ((.66, .07, -.14), (1.50, .28, .29), .32, .33)],
    "Wedge": [((.05, .15, -.15), (.93, 1.33, .41), .48, .34),
              ((-.53, -.33, .06), (-.90, .10, 1.03), .38, .31),
              ((.13, -.37, -.14), (.79, -.76, .31), .37, .29)],
    "Slab": [((-.74, -.17, -.09), (-1.47, -.52, .11), .44, .20),
             ((.43, .14, -.04), (1.36, .68, .21), .43, .23),
             ((.02, -.37, .06), (.68, -.98, .37), .41, .21),
             ((-.51, .17, .01), (-.92, .88, .39), .42, .24)],
    "Split": [((-.50, .26, .15), (-.68, 1.17, .66), .44, .40),
              ((.33, -.05, .05), (.90, .70, .82), .38, .41),
              ((-.51, -.36, -.17), (-1.12, -.62, .32), .37, .33)],
    "Block": [((-.48, .31, .07), (-.80, .95, .94), .51, .44),
              ((.35, -.27, .09), (.99, -.65, .88), .43, .40),
              ((-.42, -.44, -.19), (-1.07, -.84, .34), .37, .40)]
}


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def rock_field(name):
    volume, count, seed, stretch, masses, scoops = ROCKS[name]
    rng = np.random.default_rng(seed)
    resolution = 75
    step = 4 / (resolution - 1)
    p = np.moveaxis(np.indices((resolution,)*3, dtype=np.float32), 0, -1)*step-2
    x, y, z = np.moveaxis(p, -1, 0)
    phase = rng.uniform(-3, 3, 6)
    warp = np.stack([np.sin(3*y+1.4*z+phase[0]), np.sin(2.6*z+2*x+phase[1]),
                     np.sin(2.3*x+2*y+phase[2])], axis=-1)
    q = p + .063*warp
    field = np.full(x.shape, 10.)
    for start, end, width, thickness in masses:
        a, b = np.array(start), np.array(end)
        axis = unit(b-a)
        across = unit(np.cross(axis, [0, 0, 1]))
        up = unit(np.cross(across, axis))
        mid = (a+b)*.5
        rel = q-mid
        s = rel @ axis / (np.linalg.norm(b-a)*.59)
        # Broad heel, broken summit, and individually pitched bedding faces.
        taper = np.clip(1-.33*s, .64, 1.36)
        local = np.stack((s, (rel@across)/(width*taper), (rel@up)/(thickness*taper)), axis=-1)
        normals = unit(rng.normal(size=(16, 3)))
        normals = np.vstack((normals, -normals, np.eye(3), -np.eye(3)))
        support = rng.uniform(.78, 1.10, len(normals))
        dist = np.maximum.reduce([local@n-bound for n, bound in zip(normals, support)])
        dist *= min(width, thickness)
        h = np.maximum(.15-np.abs(field-dist), 0)
        field = np.minimum(field, dist)-h*h/.60
    for center, radius in scoops:
        rel = (q-center)/radius
        r = np.sqrt(np.sum(rel**2, axis=-1))
        cliff = np.maximum.reduce(
            (abs(rel[..., 0]+.28*rel[..., 1]), abs(rel[..., 1]-.37*rel[..., 2]), abs(rel[..., 2]+.19*rel[..., 0])))
        bowl = (1-(.35*r+.65*cliff))*min(radius)
        field = np.maximum(field, bowl)
    if name == "Split":
        gorge = .06+.17*np.sin(3.4*y+.68)+.067*np.sin(7*y-.33)
        floor = -.19+.19*np.cos(2.9*y)+.11*np.sin(5.7*y)
        width = .14+.13*(z+.25)+.04*np.sin(y*5)
        field = np.maximum(field, np.minimum(width-np.abs(q[..., 0]-gorge), q[..., 2]-floor))
    # Nearest two offset mineral-cell nuclei define interrupted fracture ridges.
    base = np.floor(q*2.65).astype(int)
    nearest = np.full(x.shape, 99.)
    second = nearest.copy()
    for off in np.ndindex(3, 3, 3):
        cell = base+np.array(off)-1
        key = cell@np.array([127.1, 311.7, 74.7])+seed
        jitter = np.stack([np.mod(np.sin(key+a)*43758.545, 1) for a in (2, 19, 47)], axis=-1)
        dsq = np.sum((cell+.15+.70*jitter-q*2.65)**2, axis=-1)
        second = np.minimum(second, np.maximum(nearest, dsq))
        nearest = np.minimum(nearest, dsq)
    fracture = np.clip((np.sqrt(second)-np.sqrt(nearest))*2.5, 0, 1)
    ridged = np.zeros_like(x)
    for freq, amp in ((3.3, .073), (6.8, .035), (14, .015)):
        wave = np.sin(freq*(x+.31*y-.22*z)+phase[3])+np.sin(freq*(.18*x-.79*y+.64*z)+phase[4])
        ridged += amp*(np.abs(wave)-.78)
    field += .77*ridged+.060*(.45-fracture)
    # Close sub-chip pinholes and prune needle-thin splinters before decimation.

    def neighbours(a, reduce):
        taps = [np.roll(a, o, axis=(0, 1, 2)) for o in ((0, 0, 0), (1, 0, 0),
                                                        (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
        return reduce(taps)
    for first, second in ((np.minimum.reduce, np.maximum.reduce), (np.maximum.reduce, np.minimum.reduce)):
        for _ in range(2):
            field = neighbours(field, first)
        for _ in range(2):
            field = neighbours(field, second)
    # A short isotropic convolution removes voxel-axis steps left by the closing operation.
    for _ in range(3):
        field = .4*field+.1*sum(np.roll(field, i, axis=j) for i in (-1, 1) for j in range(3))
    for idx, (heel, tip, width, depth) in enumerate(SPURS[name]):
        a, b = np.array(heel), np.array(tip)
        axis = unit(b-a)
        across = unit(np.cross(axis, [0, 0, 1]))
        up = unit(np.cross(across, axis))
        rel = p+.36*(q-p)-a
        length = np.linalg.norm(b-a)
        t = rel@axis/length
        u = rel@across/width
        v = rel@up/depth
        # Five uneven cliff faces narrow toward a slanted, chipped cap.
        wall = np.maximum.reduce((u+.27*v, -.78*u+.68*v, -.96*u-.31*v, .19*u-1.10*v, .30*u+1.04*v))
        dist = np.maximum.reduce(((wall-(1.12-.94*t))*min(width, depth),
                                  (-t-.16)*length, (t-1+.10*u-.08*v)*length))
        tooth_grain = .16*ridged+.018*(.44-fracture)
        field = np.minimum(field, dist+tooth_grain)
    grid = openvdb.FloatGrid(background=3.)
    grid.copyFromArray(field.astype(np.float32))
    verts, tris, quads = grid.convertToPolygons(0, .035)
    return (verts*step-2)*stretch, tris.tolist()+quads.tolist()


def make_obj(name, vertices, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def mass_properties(p, f):
    a, b, c = p[f].transpose(1, 0, 2)
    tetra = np.einsum("ij,ij->i", a, np.cross(b, c))/6
    return tetra.sum(), np.sum((a+b+c)*tetra[:, None], axis=0)/(4*tetra.sum())


def arrays(obj):
    return (np.array([v.co[:] for v in obj.data.vertices]), np.array([f.vertices[:] for f in obj.data.polygons]))


def clean_surface(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    manifold = all(e.is_manifold and e.is_contiguous for e in bm.edges)
    bm.free()
    if not manifold:
        return False
    p, f = arrays(obj)
    tree = BVHTree.FromPolygons(p.tolist(), f.tolist(), all_triangles=True)
    return not any(a < b and not set(f[a]).intersection(f[b]) for a, b in tree.overlap(tree))


def surface(name):
    verts, faces = rock_field(name)
    target, budget, *_ = ROCKS[name]
    obj = make_obj("Bastion "+name, verts, faces)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # Remove enclosed splinters and retain the single continuous outer rock.
    unseen = set(bm.verts)
    shells = []
    while unseen:
        todo = [unseen.pop()]
        shell = []
        while todo:
            v = todo.pop()
            shell.append(v)
            for edge in v.link_edges:
                other = edge.other_vert(v)
                if other in unseen:
                    unseen.remove(other)
                    todo.append(other)
        shells.append(shell)
    largest = max(shells, key=len)
    for shell in shells:
        if shell is not largest:
            bmesh.ops.delete(bm, geom=shell, context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    source_count = len(bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    bpy.context.view_layer.objects.active = obj
    base = obj.data
    # Quadric collapse may cross a thin notch. Try nearby budgets on the original field.
    for delta in (0, 4, -6, 10, -14, 20, -24, 32, -40):
        candidate = base.copy()
        obj.data = candidate
        mod = obj.modifiers.new("Preserve crag ridges", "DECIMATE")
        mod.ratio = (min(648, max(282, budget+delta))+.4)/source_count
        bpy.ops.object.modifier_apply(modifier=mod.name)
        if clean_surface(obj):
            bpy.data.meshes.remove(base)
            obj.data.name = obj.name
            break
        obj.data = base
        bpy.data.meshes.remove(candidate)
    else:
        raise ValueError(f"Could not collapse {name} without crossing its fracture walls")
    p, f = arrays(obj)
    vol, center = mass_properties(p, f)
    if vol <= 0:
        raise ValueError(f"Inverted rock {name}")
    p = (p-center)*(target/vol)**(1/3)
    for v, co in zip(obj.data.vertices, p):
        v.co = co
    obj.data.update()
    return obj


def image_material(name, image, normal_image=None, mask_image=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest" if image.size[0] < 128 else "Linear"
    bsdf = nodes.get("Principled BSDF")
    links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.88
    if normal_image is not None:
        ntex = nodes.new("ShaderNodeTexImage")
        ntex.image = normal_image
        nmap = nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.75
        links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Specular IOR Level"].default_value = .17
    if mask_image is not None:
        gtex = nodes.new("ShaderNodeTexImage")
        gtex.image = mask_image
        rmap = nodes.new("ShaderNodeMapRange")
        rmap.inputs["From Min"].default_value = 0.0
        rmap.inputs["From Max"].default_value = 1.0
        rmap.inputs["To Min"].default_value = 0.92
        rmap.inputs["To Max"].default_value = 0.22
        channels = nodes.new("ShaderNodeSeparateColor")
        links.new(gtex.outputs["Color"], channels.inputs["Color"])
        links.new(channels.outputs["Red"], rmap.inputs["Value"])
        links.new(rmap.outputs["Result"], bsdf.inputs["Roughness"])
    nodes.active = tex
    return mat


def ink_material():
    mat = bpy.data.materials.new("Bastion Rock Ink")
    mat.diffuse_color = (0.003035, 0.002732, 0.005605, 1.0)
    mat.use_nodes = True
    mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (
        0.003035, 0.002732, 0.005605, 1.0)
    return mat


def export(objects, path, smooth_type="FACE"):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type=smooth_type, bake_space_transform=True,
                             add_leaf_bones=False, use_mesh_modifiers=True, path_mode="STRIP")


def build_collider(surface_obj, name):
    """Enclose the surface with a convex hull of at most 64 extreme vertices."""
    points = np.array([v.co[:] for v in surface_obj.data.vertices], dtype=np.float64)
    a, b = int(np.argmin(points[:, 0])), int(np.argmax(points[:, 0]))
    baseline = points[b] - points[a]
    c = int(np.argmax(np.linalg.norm(np.cross(baseline, points - points[a]), axis=1)))
    base_normal = np.cross(baseline, points[c] - points[a])
    d = int(np.argmax(np.abs((points - points[a]) @ base_normal)))
    inside = points[[a, b, c, d]].mean(axis=0)

    def outward(i, j, k):
        n = np.cross(points[j] - points[i], points[k] - points[i])
        return (i, k, j) if n @ (inside - points[i]) > 0 else (i, j, k)

    faces = [outward(*face) for face in [(a, b, c), (a, c, d), (a, d, b), (b, d, c)]]
    for vertex_count in range(4, 65):
        triangles = points[np.array(faces)]
        normals = np.cross(triangles[:, 1] - triangles[:, 0], triangles[:, 2] - triangles[:, 0])
        normals /= np.linalg.norm(normals, axis=1, keepdims=True)
        support = np.sum(normals * triangles[:, 0], axis=1)
        distances = points @ normals.T - support
        vertex, face = np.unravel_index(distances.argmax(), distances.shape)
        if distances[vertex, face] <= .012 or vertex_count == 64:
            break
        visible = distances[vertex] > 1e-10
        # Internal edges cancel in opposite directions, leaving the horizon around the new vertex.
        horizon = set()
        for idx in np.flatnonzero(visible):
            i, j, k = faces[idx]
            for edge in ((i, j), (j, k), (k, i)):
                rev = (edge[1], edge[0])
                if rev in horizon:
                    horizon.remove(rev)
                else:
                    horizon.add(edge)
        faces = [f for f, seen in zip(faces, visible) if not seen]
        faces.extend(outward(i, j, vertex) for i, j in sorted(horizon))

    # The volume centroid is inside this hull, so uniform expansion preserves every face angle.
    scale = max(1.0, float(np.max((points @ normals.T).max(axis=0) / support))) + .0018
    used = sorted({int(v) for face in faces for v in face})
    local = {i: j for j, i in enumerate(used)}
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata((points[used]*scale).tolist(), [], [[local[i] for i in face] for face in faces])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def hash3(ix, iy, iz, seed):
    h = np.sin(ix * 127.1 + iy * 311.7 + iz * 74.7 + seed * 13.17) * 43758.5453
    return h - np.floor(h)


def vnoise(p, seed):
    """Value noise on a unit lattice, smooth-stepped trilinear; p is (N, 3)."""
    i = np.floor(p)
    f = p - i
    u = f * f * (3 - 2 * f)
    out = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[:, 0] if dx else 1 - u[:, 0]) * \
                    (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                out = out + w * hash3(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)
    return out


def fbm(p, seed, octaves=3):
    total, amp, norm = 0.0, 1.0, 0.0
    for o in range(octaves):
        total = total + vnoise(p * (2.0 ** o), seed + o * 7) * amp
        norm += amp
        amp *= 0.5
    return total / norm


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def linear_png(path):
    """Replace Blender's display profile with a linear transfer tag without touching channel bytes."""
    import struct
    path = Path(path)
    raw = path.read_bytes()
    out = bytearray(raw[:8])
    pos = 8
    while pos < len(raw):
        length = struct.unpack_from(">I", raw, pos)[0]
        kind = raw[pos+4:pos+8]
        end = pos+12+length
        if kind not in (b"sRGB", b"gAMA", b"cHRM", b"iCCP"):
            out.extend(raw[pos:end])
        if kind == b"IHDR":
            gamma = b"gAMA"+struct.pack(">I", 100000)
            out.extend(struct.pack(">I", 4)+gamma+struct.pack(">I", zlib.crc32(gamma)))
        pos = end
    path.write_bytes(out)


def save_png(name, img, path, non_color=False):
    H, W = img.shape[:2]
    image = bpy.data.images.new(name, W, H, alpha=False)
    if non_color:
        image.colorspace_settings.name = "Non-Color"
    rgba = np.concatenate([np.clip(img, 0, 1), np.ones((H, W, 1))], axis=2)
    image.pixels.foreach_set(rgba.astype(np.float32).ravel())
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    if non_color:
        linear_png(path)
    data = Path(path).read_bytes()
    image.pack(data=data, data_len=len(data))
    return image


def surface_edges(p, f, n):
    sides = defaultdict(list)
    strengths = np.zeros((len(f), 3))
    for face_id, tri in enumerate(f):
        for i in range(3):
            a, b = tri[(i+1) % 3], tri[(i+2) % 3]
            sides[tuple(sorted((a, b)))].append((face_id, i))
    for (a, b), pairs in sides.items():
        if len(pairs) != 2:
            raise ValueError("Non-manifold rock edge")
        (i, ci), (j, cj) = pairs
        angle = np.arccos(np.clip(n[i]@n[j], -1, 1))
        sign = -1 if (p[f[j, cj]]-p[a])@n[i] > 0 else 1
        strengths[i, ci] = strengths[j, cj] = angle*sign
    return sides, strengths


def crevice_ink(obj, p, f, n, sides, angles):
    scale = np.ptp(p, axis=0).max()
    candidates = []
    for edge, ((i, ci), (j, cj)) in sides.items():
        length = np.linalg.norm(p[edge[1]]-p[edge[0]])
        if angles[i, ci] < -.20:
            candidates.append((-angles[i, ci]*math.sqrt(length/scale), edge))
    candidates.sort(reverse=True)
    # Extend strong fissures along adjoining concave edges before seeding another crease.
    ranking = dict((edge, score) for score, edge in candidates)
    graph = defaultdict(list)
    for edge in ranking:
        for v in edge:
            graph[v].append(edge)
    selected = set()
    paths = []
    count = min(53, max(41, len(f)//10))
    for _, seed in candidates:
        if len(selected) >= count:
            break
        if seed in selected:
            continue
        selected.add(seed)
        path = list(seed)
        for end in range(2):
            path.reverse()
            for _ in range(3):
                v = path[-1]
                incoming = unit(p[v]-p[path[-2]])
                choices = []
                for e in graph[v]:
                    w = e[0] if e[1] == v else e[1]
                    if e in selected or w in path:
                        continue
                    turn = incoming@unit(p[w]-p[v])
                    if turn > -.18:
                        choices.append((ranking[e]*(1+.6*turn), e, w))
                if not choices or len(selected) >= count:
                    break
                _, e, w = max(choices)
                selected.add(e)
                path.append(w)
        paths.append(path)
    verts = []
    faces = []
    vertex_normal = np.zeros_like(p)
    for j in range(3):
        np.add.at(vertex_normal, f[:, j], n)
    vertex_normal = unit(vertex_normal)
    for path in paths:
        knots = []
        for i, v in enumerate(path):
            knot = p[v].copy()
            if i == 0 or i == len(path)-1:
                neighbour = path[1 if i == 0 else -2]
                knot += .055*(p[neighbour]-knot)
            knots.append(len(verts))
            verts.append(knot+vertex_normal[v]*scale*.00033)
        for idx, (a, b) in enumerate(zip(path, path[1:])):
            entries = sides[tuple(sorted((a, b)))]
            joint = unit(n[entries[0][0]]+n[entries[1][0]])
            for face_id, corner in entries:
                tip = p[f[face_id, corner]]
                rim = []
                for t, width in ((.08, .72 if idx else .12), (.48, 1.0),
                                 (.92, .72 if idx < len(path)-2 else .12)):
                    foot = (1-t)*p[a]+t*p[b]
                    # Across-face interpolation keeps the turning stroke on its supporting rock.
                    fraction = min(.20, scale*.0048*width/max(np.linalg.norm(tip-foot), 1e-8))
                    rim.append(len(verts))
                    verts.append(foot+(tip-foot)*fraction+joint*scale*.00033)
                start, stop = knots[idx:idx+2]
                for ids in ((start, stop, rim[1]), (start, rim[1], rim[0]), (stop, rim[2], rim[1])):
                    u, v, w = (verts[i] for i in ids)
                    if np.cross(v-u, w-u)@n[face_id] < 0:
                        ids = ids[::-1]
                    faces.append(ids)
    return make_obj(obj.name+" Drawing", verts, faces)


def ambient_exposure(p, f, n):
    tree = BVHTree.FromPolygons(p.tolist(), f.tolist(), all_triangles=True)
    extent = np.ptp(p, axis=0).max()
    values = np.empty((len(f), 3))
    samples = 36
    for idx, tri in enumerate(f):
        normal = n[idx]
        tang = unit(p[tri[1]]-p[tri[0]])
        bit = np.cross(normal, tang)
        i = np.arange(samples)+.5
        r = np.sqrt(i/samples)
        phi = i*2.399963+idx*.197
        rays = (r*np.cos(phi))[:, None]*tang+(r*np.sin(phi))[:, None] * \
            bit+np.sqrt(1-i/samples)[:, None]*normal
        directions = [Vector(d) for d in rays]
        center = p[tri].mean(axis=0)
        for j, v in enumerate(tri):
            origin = Vector(.92*p[v]+.08*center+normal*extent*.0001)
            blocked = 0.
            for d in directions:
                hit = tree.ray_cast(origin, d, extent*.56)[3]
                if hit is not None:
                    blocked += max(0, 1-hit/(extent*.56))
            values[idx, j] = 1-blocked/samples
    return values


def bake_maps(obj, folder, p, f, n, angles, seed):
    size = 1024
    atlas = obj.data.uv_layers.new(name="Atlas")
    lattice = math.ceil(math.sqrt(math.ceil(len(f)/2)))
    paint = np.full((size, size, 3), .32, dtype=np.float32)
    normal = np.empty_like(paint)
    normal[:] = (.5, .5, 1)
    mask = np.zeros_like(paint)
    ao = ambient_exposure(p, f, n)
    radius = np.linalg.norm(np.ptp(p, axis=0))*.46
    palette = np.array([[86, 97, 105], [134, 130, 110], [157, 148, 130], [46, 53, 59], [114, 93, 79]])/255
    slate, olive, spall, shadow, oxide = palette
    for fi, tri in enumerate(f):
        cell = fi//2
        row, col = divmod(cell, lattice)
        lo = np.floor(np.array([col, row])*size/lattice)
        hi = np.floor(np.array([col+1, row+1])*size/lattice)
        pad = 2.6
        uv = np.array([[lo[0]+pad, lo[1]+pad], [hi[0]-2*pad, lo[1]+pad], [lo[0]+pad, hi[1]-2*pad]])
        if fi % 2:
            uv = lo+hi-uv
        # Give the longest physical edge the atlas diagonal.
        legs = [np.linalg.norm(p[tri[(j+1) % 3]]-p[tri[(j+2) % 3]]) for j in range(3)]
        uv = np.roll(uv, int(np.argmax(legs)), axis=0)
        for loop, coord in zip(obj.data.polygons[fi].loop_indices, uv):
            atlas.data[loop].uv = coord/size
        yy, xx = np.mgrid[int(lo[1]):int(hi[1]), int(lo[0]):int(hi[0])]
        parity = (xx+.5-lo[0])/(hi[0]-lo[0])+(yy+.5-lo[1])/(hi[1]-lo[1]) >= 1
        use = parity if fi % 2 else ~parity
        y, x = yy[use], xx[use]
        pixels = np.stack((x+.5, y+.5), axis=-1)
        uvmat = uv[1:]-uv[0]
        w12 = (pixels-uv[0])@np.linalg.inv(uvmat)
        bary = np.c_[1-w12.sum(axis=1), w12]
        bary = np.maximum(bary, 0)
        bary /= bary.sum(axis=1, keepdims=True)
        pts = p[tri]/radius
        pos = bary@pts
        face = n[fi]
        exposure = bary@ao[fi]
        normal_field = unit(np.asarray([.24, -.35, .91]))
        high = pos@normal_field
        bed = pos@np.array([2.1, .88, 3.8])+1.48*fbm(pos*2.1, seed)
        pigment = fbm(pos*2.3, seed+14)
        grain = vnoise(pos*np.array([22, 37, 33]), seed+63)
        brush = vnoise(np.stack((pos[:, 0]*9+pos[:, 2]*14, pos[:, 1]*3, pos[:, 2]*7), axis=1), seed+32)
        olive_m = smooth(.46, .57, pigment+.15*np.sin(bed*2.1)+.08*face[2])
        color = slate+olive_m[:, None]*(olive-slate)
        axis = int(np.argmax(np.abs(face)))
        a, b = ((1, 2), (0, 2), (0, 1))[axis]
        xy = (pos[:, [a, b]]*.43+.50)*95
        xy = np.clip(xy, 0, 94.99)
        ix, iy = xy.astype(int).T
        swatch = SWATCHES[(olive_m > .5).astype(int), iy, ix]/255.
        color = .59*color+.41*swatch
        mineral_flecks = smooth(.72, .86, grain)*smooth(.43, .70, brush)
        color += .25*mineral_flecks[:, None]*(spall-color)
        lengths = np.linalg.norm(np.roll(pts, -1, axis=0)-np.roll(pts, -2, axis=0), axis=1)
        height = np.linalg.norm(np.cross(pts[1]-pts[0], pts[2]-pts[0]))/np.maximum(lengths, 1e-10)
        dist = bary*height
        edge = np.exp(-dist/.014)
        ridge = np.max(edge*np.clip(angles[fi]/1.15, 0, 1), axis=1)
        cavity = np.max(np.exp(-dist/.034)*np.clip(-angles[fi]/1.25, 0, 1), axis=1)
        weather = np.clip(.10+.20*high+.15*(face@normal_field)+.32*(brush-.5), 0, .44)
        mineral = smooth(.76, .96, np.cos(bed*3.5+brush*.6))*smooth(.42, .72, pigment)*.33
        color += mineral[:, None]*(oxide-color)
        color += (weather+.60*ridge*(.65+.35*grain))[:, None]*(spall-color)
        shade = np.clip(.91*(1-exposure)+.58*cavity, 0, .91)
        color += shade[:, None]*(shadow-color)
        color *= ((.84+.19*brush+.11*grain+.04*np.sin(2.1*bed))*(.95+.11*(face@normal_field)))[:, None]
        paint[y, x] = color
        # The analytic bevel tips the normal toward adjacent faces, in signed tangent space.
        world = np.tile(face, (len(y), 1))
        for j in range(3):
            across = unit(pts[(j+2) % 3]-pts[(j+1) % 3])
            inward = unit(np.cross(face, across))
            world -= np.sin(np.clip(angles[fi, j], -1.35, 1.35)*.40)*edge[:, j, None]*inward
        basis = np.linalg.solve(uvmat, pts[1:]-pts[0])
        tan = unit(basis[0])
        bit = unit(np.cross(face, tan))
        if bit@basis[1] < 0:
            bit = -bit
        for axis in (tan, bit):
            eps = .0018
            detail = (vnoise((pos+axis*eps)*51, seed+8)-vnoise((pos-axis*eps)*51, seed+8))
            world -= .41*detail[:, None]*axis
        normal[y, x] = np.clip((unit(world)@np.stack((tan, bit, face)).T)*.5+.5, 0, 1)
        mask[y, x, 0] = np.clip((.035+.31*ridge+.37*mineral+.22*smooth(.66, .91, grain))*exposure, 0, 1)
    images = []
    for suffix, data, linear in (("Paint", paint, False), ("Normal", normal, True), ("Mask", mask, True)):
        name = obj.name+" "+suffix
        images.append(save_png(name, data, str(folder/(name+".png")), linear))
    return images


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("out", type=Path)
    args.add_argument("--blend", type=Path)
    args.add_argument("names", nargs="*")
    opt = args.parse_intermixed_args(sys.argv[sys.argv.index("--")+1:])
    names = [s.removeprefix("Bastion ") for s in opt.names] or list(ROCKS)
    unknown = set(names)-ROCKS.keys()
    if unknown:
        args.error("Unknown rock name(s): "+", ".join(sorted(unknown)))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pack_root = opt.out if opt.out.name == "export" else opt.out/"export"
    kit_root = pack_root.parent
    ink = ink_material()
    for i, name in enumerate(dict.fromkeys(names)):
        folder = pack_root/name
        folder.mkdir(parents=True, exist_ok=True)
        obj = surface(name)
        p, f = arrays(obj)
        n = unit(np.cross(p[f[:, 1]]-p[f[:, 0]], p[f[:, 2]]-p[f[:, 0]]))
        sides, angles = surface_edges(p, f, n)
        draw = crevice_ink(obj, p, f, n, sides, angles)
        draw.data.materials.append(ink)
        imgs = bake_maps(obj, folder, p, f, n, angles, ROCKS[name][2])
        obj.data.materials.append(image_material(obj.name+" Granite", *imgs))
        hull = build_collider(obj, obj.name+" Collider")
        contour = make_obj(obj.name+" Contour", p.tolist(), f.tolist())
        for face in contour.data.polygons:
            face.use_smooth = True
        contour.data.materials.append(ink)
        for objs, base, shading in (([obj, hull], obj, "OFF"), ([draw], draw, "FACE"), ([contour], contour, "OFF")):
            export(objs, str(folder/(base.name+".fbx")), shading)
        group = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(group)
        for item in (obj, draw, hull, contour):
            for col in list(item.users_collection):
                col.objects.unlink(item)
            group.objects.link(item)
            item.location = ((i % 4)*10, -(i//4)*10, 0)
        for item in (hull, contour):
            item.hide_render = True
            item.hide_set(True)
        print("BUILT", name, len(f), len(draw.data.polygons), len(hull.data.polygons), flush=True)
    bpy.ops.object.select_all(action="DESELECT")
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            view = area.spaces.active
            view.shading.color_type = "TEXTURE"
            view.overlay.show_overlays = False
            view.region_3d.view_perspective = "ORTHO"
            view.region_3d.view_rotation = Euler((0, 0, 0)).to_quaternion()
            view.region_3d.view_location = (15, -5, 0) if len(names) > 1 else (0, 0, 0)
            view.region_3d.view_distance = 37 if len(names) > 1 else 10
    blend = opt.blend or kit_root/"Bastion Field Rocks.blend"
    blend.parent.mkdir(parents=True, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(blend), compress=True)


# The source casemate's painted granite swatches, stored as two RGB tiles.
SWATCHES = np.frombuffer(zlib.decompress(base64.b85decode(
    'c-mCGhjv?8mL>RKJ)Ido<V6n<-h1yoNP^yo6y>E*xOA13T~*VcINLlZa@Kka3j$%@-S_yj&s8{A+fA4Eveo^3EmEk3bJcLJvY)HqF;=W^CkxM`'
    '+2_&BMl81(&ut|NTgk#kEQ^2Q{jp*rQmF6e>v+Tm_cCR?pKpuf&H3jsd@%bglEL?fvX%X8Ia;X3OZ7y#m8x|T<z}YdNmbiBsUm(0-w?`_i|s*m'
    'FwNAvrS7mgm{bOne0xyPRq2oG!&!Ya!((f*7#$uD4p!a8QEPTkAI%$+CEmFa&pnG~9`40|+=)KiOFY=cli0)E_@lifZYf%*?HB6tax-3P;8u6i'
    'rOjCG>3-__t;n~}!#`|CABWRFY{$Oc-2ZkXjEkS$OYEe|yP0wbnB;4?_A(W$C6q1i;^X+aNapE&dP5LBj}e~@EkCUHhjTT2Fji{B%K)l|mEupk'
    'sp593u$d&1fM`2e#M%KhZZB4<r>ZS1KiBN#nq9z)@5kGs#bzi+w6l#~s@5*|#y~08>PNAbN(&1w^~RO{q&A!aG=S4v9Cc;~?fGG2yeRhp<1|)k'
    'V%MH%u~;ckdK5}N*oi#~B>)$Gg$o2Yl}@tOjusnx=`!B@B$Rv{N&=8?o`-+jjsnl`wj$r@8}L1k!>Ol{43PAN1sWM&00)1?4?U9%KoU0M`3(WS'
    'lP*RnX^^oh7LFBRNA`17-~&|mG9_%yUbX@-@lNbly4FrsTYA#LO1Yx`wAdLv38#R0IM3h3Jwu!_wKgON(h?~)cCf{nG8PVDOIF+2Mz_$0P)%#Y'
    '8Dy!{8x=akTnq9x0qodB+~Ied`w$gu5WX4s0D(t)iKo#F!Pobs>K%LpzlgPS`TOZW#`cmB6<<H@#(~d|JMky`X<SyQ^<y~<h%zOpi7=sB;fe9V'
    'BUcnjV=tnRha%Mq3W8N9DlI~kuZFU?DnJ`I3B<C^UcS}G(tr;hi=83x!2+wp*-p9)aPWQz7;YYt1C0aP8&b^ObP-<?&R4N(_}aa!e~}mhJ$x;s'
    'E7$A;BD@aC!Cqi#*iiiXv;8zS5wBo%5Y9-Uf!o6e(?Ga00@RN}5R5dJBLr|8!0N#+KmJ6B;nMRAUXMtv3=Yf=1OTu+5w-@$&;5mX0_bR|3{I_$'
    'P02KRfC!ri-NX{`CkPT&muYnIy57^qLdryDI$oW1=7+d#h$WDLnUd5ID<A_4@HCp;N*4FhMIgLKNv6I7B3!9z6S|DW;tTNze1IOn+)U)LeOrmV'
    'xAj>hjbGnP6vFv>Lb8WV#LYl*vd#We@3KrNp36?=0mU;314IrQCzH#+;)3Kv3Q&`p)k?NE`#6*!Ci`i;85lm%^^7Jci@ViFXy{-@@VmO(CSH-9'
    'X<)B+GNnYdovgIe+HUAVxet>vZjR?z)HdW_>R|BkwfbjH5EXRgfgV=9Np}EiR>Chvixec9$}B{^N@c0EU<6<fW#tOEu!%5$-tkzum9FFV`l)&s'
    'SH3+gb;sDdC*kB)B8N?}#n|E=6^O9Bk8cLQ{*)@iTY{Wp7iiMc#SQ%s-t%BL24wJ6xc|p8VgME&*`}|dr-M|(s$lte1W+)2veHe+53abj7*If9'
    'a1~npM5zH0#cg;~cmn`Gob)S1o?DiEPGoWrA>7zAJ#JGJ?F*_fYjSqgU9AqA2vOfk%2CQ!;;*=|WDQ%^&9w)`E^O2Y$mClC2r#r;GDeBTSK*rh'
    '2)1A+RRZh~=`F}oG=pD%Ceh-rCyRJ<BwvZ-tN1MN1U`V}!A|_~UIMVd{=>x4MG7J)0&XBi<*ES<SQVf_|6XiBi~);Yq%DOb1~SP?3*v-3u@=Co'
    'agFIRBZ^D~cZGX{RQs>AJh(T=Io)*jDW7nE<%_8=8@|I-5iaSQ=OJ1N7!WH<93oMGcmNQ%GkSsEB)Iw$yjUB}Ap^U3PYwpQEcZeA^qt_zbKM5L'
    'bFzqSvYO-euu?3UN|7e2@IKJrAGaw#K!z7w<ZeQHU9jZXGQ$GEuEI3~6PQ*Ce65?2nWe|6b@1jL-3cxT7?7kFP*i|$E0lvJM@T@3Xo#doTMVD_'
    'K@_2zhdtcl%|o<u8;JtmgM|PYMKz3YtfBZImRan=Inu!)Mv|MG0-W+-+MXTaIRrRafeWZHNJ{|ug3MZtfFQb)`GT};Qp*4oReMWD4EMjOTMB1s'
    'qG1*uQgZ0>;QM~qjzE$n<n?`l885-wz(hB~gp0usHLKK2*Zaw8N6w-L^#^*8C0>;l{_6OOngWL|CB>6HnqOEI$QV&FKHIX`d(<W>)P{72qOOok'
    'E++AV!j-joOyh2`1po&jB}BJ1Syl(YXHuUmoAaaT*%br{I>OzL!Y0E%mK4HO@k3i{WOkBp3MC0`!J9?cxs}8RSULUydhjC(L=zBW>{PTwJwn`z'
    'N7$LDjB`ww00)845gHUBxY0C?cE_*d6@ml#DKUn`XYmmsQ{}f68zG8rAVrd#Jc74SrlM$^4sJtYk0;QMXVEkw6GXXqWQ4pEGer0lj4-03#&}*<'
    'FbRCR%frdZ#nH`uu{TxNPd|=tgC-(=*dYQ%?gi`*wZ0_b$?r(x@K42ZGzEU{3!(2*M}x5}qzF5es6tt~2`v_~fyX!#gl??VN>n=dYr5V|R46AY'
    'TI?=-Xu1(N4!j<v4pJovEFNvcOAS21_drh_>IX8c5S<=h7k2hJW1GA$Io70t7T%#uBI6CL5x<pf^$}^q6hl;6(}T(J+2Q5Q$?dCjqYosv6azqV'
    '7&)Z57jOi&Z`;&O*nzSg0jwf~2e)L?hj-$Y{Q{$3Ya(NbIBXZ9f;9ew#YX9yfCi$7K5l>zRp8TsMh|fv{uC!}d<9`!wmHBp;erT3Z1$B_F!zz|'
    '()SRSsB*Vmfddi3Z8$#1LMZAfc#|BHz6A3=?-xxmqZEcNThxdWzMnp;)WnT(U+RniyYr*r;pzPJa&dMAiwzTDgO5jqzOW%oeBwF94|y%W#E^jb'
    'W<!A!^^1NjUBZhHCoDnUgrG50)(!YJu<(SSNJ>I<54}{qCpj6wb!Gtt%yJ$16t@p9wb&cy+atV<L3P=&Tw8$DC4OxzDlEeoR;2Am+8G5i*iFPI'
    '{&l<vcMMH`%9w<%JV;?^6KXPC2u|v_nG7YC7w!<*86i44%QXkcI2bm>u;e_~n1*>l{E*qCsi#4sQ3W{M#0F5><}Vhu7@Ag`a7FCABvDSfodqLA'
    'H$FK^>=aPgnBbpq6SxgL!TsP7X;F}352i>Q@QA+xhfEW1=AL4I4HPm{=L^h45a~f~5o*Fn$|_p9l<uVs)DFEBV@Ujo>d)YiVB%3)z-R~G?|bn5'
    'AeV0=b)6j|N{69<4q{Qb_VoTI5ypO-bOdyl_O0v4jhZf<g12qh`zT$ix-{W*TY*-_aR@#OF@VGtdy`DFpOE|%I%7*R9syKU$rPRl#tDQ95(O|3'
    'jO7ImWv|vj#+0VVXO;&OEek-c$KC;@X9^CTG1=H|Crc8fJQI9roZzCzcdUqSfQI7s@+^H!knI8@+(2WpXik<$?Xg}650fKe!l3kFC_#$>!;&gV'
    'eaeV5tm$DDE`R_WD^n)~brkY11&yj=B<`Sd(haF6%re3%L=He8O>IJyH3M8srtsomhCOOd4)8=T>VhnFMu_A~NUmXs>X!K)14W`i`$HXP7*^o+'
    'Whwv%w~Z|hYANxYqro6%qfyOE>}4mlA}2VoZ`cCl@7xO&h*%gI&JZ~RPk@8#fg)R6kM|KKWt|vq@vACfhAVZ;Nni$5w27z=W~FltCs53oG9U;!'
    '1TvO`Bvgls*7UGGUR3(f8eV{_K3?{h$Ag2D4uURLX@&)$!7z1dS#s1`>W*;#%+XrZHB~SO4g$gr$^)b5ZT%=B&!;XC(DTx~;0@SfJYx6pN?dUT'
    'Hj&mo&j<mJcoErOxjQV<XZ2kbfhAP!B8iv;atQxRwN+B!@Co8)vm?!Nj9QWNVk{J<cvme;u+>qC)^6b9%PuTnv+xn<OM8CQnjPU$uq+zmB`*B4'
    'e|R!FJ_k57&Mja#Z%htwl^Lu~febzia~)+mUqap*uQbCdzrYGH2xPFqU&JQD&Okhr<t3TUtFXps4f0P<n#KL++9PN#5<S2RO?0IZ;6N;8^!f$|'
    'k64$2Ny$I!R2dZq_;ZfZca+=OeDR5Fivm<;+_Z#+np`UFPmGZs>n$`siqJM`e{$HP>S*3stOkdt{exrRP#ey1!QzdM&KBp_^Rr7;?I<l>y{)%A'
    '#$SORqzE<~uv38L78z1vIjU!B`A!U(GB__#lpdGeQ~JXV$|;#DLh1lDbQyBUkWxmHiMhOak@+Si2Tzdy!p7QO$q(k`v*-kOltYEqQ99#xs%Onv'
    'Hk@FP?-2QFjJZJ50Uo{(HX*^fUtMBWbx>XEPuug=;OLw}GCyig53umT;mP#mVt#f7r`cPqpkK?&o5jWTXmyUOcW?p)gdN^dsJX2gHNMIrH}=Kp'
    'r-gi5uF5qf)$8KV*4g?q7rNtF$T?tvhL*b{R#{6;#+j@PP~cMxa%ga1)(}qM5uqkz1DM<8Z6+K_5o+!T@u@l_h{)<%a$?1%>bh0dPx4iuk!E#K'
    'o)=kUrLC~1yjDZRhb2gIQ#u8yuqr_|fWYG7W_EUUbaOX7y*#?UJ-NM~o?cB)uSdrhKo7s-)%j+eCWQH&Wd;n<oDIIpt?<{`N9#%^426(!F#&N!'
    '7WacN7#hu_8z!YQP~?eJrHhCZ<~>#K$cGM9nPjx=_+ghGzv6UYOSPb#B$EiM2Ia(;Y%(2FfpwS=tEN>rR=}eCx}$)E(Jxd|A!t#>d5SJ>17ZNh'
    'De>NDf5yk>v(t;!i<k3@o0GfyvzM<f?%&+L{|H4BK9~3i!lZ|)gs3u5urSC&1w!)g4#+igA(OJrc^W~kmvR!ZPq9Jj#Og$eo@feD0X|Gski-?4'
    '>k%L25jh56e1dQS$N(R?p~|-KaTO(~J<<);zj!M?0vx4;F{S`r_6r(_FgwNW5a}&G>$)r84YN;Cj<F)qWpSW4fvG7ErnT{6aCCA2QMr2se4t#d'
    '>9RRp_76^~gE`DHKJqA(_+}&g!%pnME-r=^543O>-ySJ#RQexv`SI&#d*40}J=%*uW$`@mOks(gmve+fmDz!uHS6$*YFN2#^q9v{gqY}MRC#td'
    '>Jl{8PBGBqF7wK=+ev#uER<6g%p4H5rR~f}c^?u$8hJ)*2on0^)@0F{A3$0j?y=J4T_!{jFh+DEc!~<U15?DG$X{T48`Hy7t!MWd5%}9F_7t${'
    'KRw+=bn*Rm<cFOo!1<9EBMmH;vLXEO#ElZX^G}brzS2inGue)^cpFa2_++4lF{Z1K4HobV>v+!z9gtChl!*fzI@GGbdSKs{nV}uKHZ5q-9`MOB'
    'P@z9^{*tQ&wu|6XF|$q{RdaCg4-1B%Zg6<qTOQ)GPr|(OXEc}$z~F)*y+9_@9OT+V+*o5g2RN|6Kx|J5&X?+zLn$nf4YkevZ#F{Ts}F(;l4Id{'
    '90n}RuOEd|LHTGa`qk4t3y)(qya*`*IBXTkj4S(Ku!l$BgD@|_U1n1Qiy}TXhU@tjv%IVlJ@|B49s(O@!365l4Ce!X6j^Vm1g50`p2o_;!=ykG'
    'SY}U+2~lfyfXG2@i0o6BdD&ZGlT`V_0Qlq;_tr;@&w;aqwq~0T{GANK$RPCkQBvXdA}<H1;WX<ZtT*DH1P8){3rK$bEChVMc^>+9gKbKD!xP5I'
    'G)fF+xW(-LxD^5funH!6f+9_b1}<E%tH??+br6EYCTxX8T|*R9nN$Eb=D-1l9ipNHZIog2v7^9=wfX|(VVb5C^<d1Y=`8Bz6lvrfL$XEH8Zv3('
    'W8c+Uh~h?~05s@NS)hPw*PhC%An0<_!8Z1x3b0lsb=G36e5&mE{kjYJo!Yg)2l}O^BxBkw)uuu$krAJ?yD+sjyI{!rWj2+S_hlajB{}rGl2BFM'
    'nZ+d5nqu*D&|+kO82*a)<g_|yYmsp#zY4I(eLLT&LQ0X=F&I<h;CVdvTv35zX55}FPqsNMb|(z*Y6Qn-Z5>vXZB^KCq%-2Tv7NEcs^$|aREk~5'
    'b*A$`YURt|Kyp}z+)GGiO1>DlDo9JHBE;@$Jt(!Q(aEfw7qyA7Fy}=$)TaEDlrKkRvRH4abrl12T%<xC4Se#QNo9cKaR!eA*8_-Z%zeiA-6y>B'
    '1VXZ?T6IWZ5iGfcqP`N{x;iz;GHQS&(;UhK4Uv#SRMeg6u>YQ9QJNy5F7{(~j#w)QT8E5&sZBr9g~j!wNvoJ3ViokeO}75O+YIBgyFm!eIG^rV'
    'l9^=Vm3@$Oz3m8ulG9+|$NYs`KhCvAu+Q$-zy%|2&#IUJ>B`VLF$IPmxiEz#Bx$S$g)X9$Nq2EfSo#wfjdZnb%lSwPfepugJya7!-~?eR%g$^K'
    'l;Wj&s?vn~;NmySjnW?0I$NsdAuM^YN2zct*8Bv#=x9(KF<_E<Bp?06&;Ngg{iu8W4_Mwr%vMs4Tvb)S8DW)`mM106vSm<6Jj8Oa<Lc;5@||&}'
    '0pl|)xHmnT;|lC;dxR%|D5Hv{s&<G6`bpMg#!RkfM;*quXU*|qE1vu6$u{KK;TD`GZXVkQeB3?9i)^PRn10Hwm$7%qzhHUrop|K!A-b-$6@M0k'
    '&bvhJ=~_1}QED<$#hyo9kzl(M;5-&9;BkoR2H{bcpP>=nz??Kwj<5>NP(;>-8X+P_kIaNd&zUB|Ld2*=)&$0GT}iXXu&9s$gw`-A-qVb#xVUq8'
    '7DEIi@tEt3n$tss{X=B|FiPJ(-~02EogcO%?$O%<L-=iW5WoiwQ}R-(DxTET!-6-g=7R5sWKz5>BwL7n)i8Az*k8D@Zsxkg_f(flTTmZ*u6@W7'
    'AR<0%EsNpX5R9ooOju$H(&(ESeMK?|faz_KZPkbjF=3lV)qsM+A-tl>$-Kfs)7a4nwW-l7v+6Qm$0yK&K6GlhLfC(WSS6gTKw$p&qb+y`Ji&e$'
    '9C#V)R6xK`7!T7b5(_JMku?=6#)c#1)}iKRP_I)f1o)_x={`7nmugaPuw0pQ#ham&N;mjjW}T7DLseZKDtN|b;XMEcP8`VORXXEBup`nJ6-Dvu'
    'B=A5snv(@k63=JG_<1msU1d}Tp#nbD(E=ZjsUQg@YE6+Uu8O^>f|D@=mDUgmBXa8PME<*tFl6Q%23=tXUAWI}wzJb_wmear+glG2a=Vc972;DR'
    'TZx_G2K*)v_)(0GO|_YTk7Og`uA<vyD(UBgntv+jX*%(AdJZrF&J+H6T2cg~ln$wA0Ns&POiU6ev-vw#JkzhR-8pYf4}cG=YSJm=Q)AhdAz5uO'
    'lZ~BX`4GP}ZS@GTeP?k}>d%UZNg!9<aiZ1(fcO#wqJMh44Q;~35+Wn~m{kdK&NxTbSeNr+th(TKq3U>KBSciOhnC^}u%fC!rs?|C;-Ngm0?DB}'
    'PSf8RCAZa7mt&luFPA#gBBdd9kCj|NyWvTpI}{0|b%SZCGphC{br{&eR1mR+2V)ClfR7aldQ_h*+Oxy<{19>_7f%c!cv%Tv8Xm0+02jcgJ~;p~'
    'kRL$A>|W6_7V`aOL<TVW?MCPU!;I(;TWkU2mY7Ggy3Q6VE_Y^KZX)AL?PG(Zz^sw1G~tM`-LxLz)P_nomO7CED0S{FZoAbes(@=auD5Ik=GwtS'
    'z&IiUCtHCDtqvxQ(cD}G_r%o}CrYfMPY-&F6)q$-mHrr7)&N%OK9twsDDoN6eFz_*0c7Bqnv|d8`uG5U+E%?Cp&DERlb28uk^{~9Ug?aPge0OM'
    'lqKaOEqwm4sNzzR;S()X)u6BYN-!jA+gvE_r3gJ!3u9v)38*|<a=gScLWX&<%3now80pUJ90^p6Eh+`x4Rdb-Sk(4i$03W(?6ALF4G&I6N2in3'
    '8Bjv-23;#DRfLKm#$XnpL|)Eof_x_nothj#W?+zOqh)P;0C3=~aKlgNmkWwf$;SMS5h)EaLNDeu&-Nfc$oO!v{c6ub`;%5U$5aBMl4kpftWnj;'
    '8)jJ`-gu~>Md5A~Ps|~)<hXFnT8iri!UtOXfE7_{pJNG`EEYDYyzIy~)mQB+Q5rcTfQmtEddn5tn&(#smoJv**TAPSUMS+~!W`Ad6f?kLRux+z'
    'ERj)o^3bXA68OO2REEH30YOUF2af}8TL$<4{T9<1Co+!M@%(#P<|m5$x%CL@6xZ4HY^zd)sKWuO34XvTWoi=(Wi5OV^21Dgm!-~4b(TYHMweX='
    'RAY|SewZC(rub2WG|aHJBM-!W#HYweR1;7v4kmy=hDMl$te(>CF|=lJe!aTBJH5LHGLS1KO-cvSjjnl#79Q7j3Y~!xieafgAu>IAd;~)MSzd|N'
    '^JvcON+o*Hub+qh{ABk}Pj=w8ST5KIKVhzy(^eL~T=c(*oQvUDQKT5yVKHpUQcE)pMCRL!mg@NHvq;tvuS^GP<}OyN1Xo(u)k}B}%-z?|_f*q}'
    '1!W34Eb**TCFeehZI~;S)iGr0vPtI!t8#RGJ3G6Yo?O5Pn-fS1T#eb2yH|PfQ6XjkGed^eTs@IlV**=EBg|e#dz?XR(3>GQ`F?AEEhLezo+1L='
    '{qxgZfMfXqXzU1^cBQP-92GP1NUIZH#RY$=6-ji+cgVI42o+>#ckSt5dCY2awI{T0aKkJ^dcS$jSOWM!ksm5a|B*=<>lkW_lW+wAOH?{akX781'
    '4av%bLy0EG=d!~K)d!qvnG?d^y)#e<UO@frj_^)|G4;u^cW_c<mN5b>IT`AFXBsWHVO73<x~sBDnBY9!{R*1(Y|pP?`{1(GbSOGv*-}rLVZ2&M'
    'HlbK7G%H1h5}<&7(P1S>EMfCPfqmOdHZslF_klzOeO3HZ89IxomRPZigVOo~J;KCMXtfvEEH<4RT^0A-n(wok-5odRt!S3v&6R<Y)aopog)gN}'
    'NTWn-AW(_{pleeEdoVTYB!anEu|I<d!Oo~4$-AOj0UTlV^|KJtPy7|Sz{-QVfsmGfvSQYXJ1Hr?7=s<IG*i_k6-pwMu92t=L4rBT);kD_te){w'
    'z{UxwUymmbcH-uf<ENp^h(cZ4q1c3z?%QsVQpkN_N}l0f2$rGCq0khVW!M?G^6p|)A1#DNk9Lo40+yWRQ$)gfl`NF7vjzn`)!Aot0)K*WF7nA3'
    'PwLY{=*yoTZAp(99s{4RgwI!&9Js1*iX10-7K5`VK7(?=idkyAnUZLM@Kf|$NRz|)x)>Cl9BIi+nGppsz)KiOCe#tpA>h<hT8{&kKRwz0W&<HQ'
    'tA#;9Of`*%vdmk51Vt?A;NytmQnjAA3L_*DFu81^O*kR}r6VJ{-obAL#5`sS-JH_T3_r;Fypu0L+FKl#BrWjcNX98V-6?+Me?8dv^W$ymJ93A$'
    '!-DYvKHthJZp)MIk+WA+*1#%sP!7$q+qK2IrL9dPC1OARgpJcZ_hEA&SFpe$uj<W3R#2JwwuVUI5k9%%hbY||jb!|h=$cOCpORS4*46fxZIUjt'
    '&M6KRoEHQMkFD8Kk<T20MDJN*dnL4{m*f4U-Sz-ZKS?V+1dLECSf1(WCCqZ6H?5AAKqi#0<5qv%j{QFmH~;h~00&TfE8YJJ;Hbn+aFWG+GAgU)'
    'E;7MU#lZb9{1fX%Rt`S}hZR`k0%?%W-08N8b#v<6B$C)LGEb}Agq3nTutCsnNiWnH4xP!S!7*JqmUWv+9NnS|JMjvq8;bJLw6UWZnHyCSp|MA}'
    'a}SAVJ6HvEwKJuH7$k>T#$Z+-FGt7cFgq;oRJ-^Us`=(VwCSrS+h55&!E?EUE1N_40Yr!lS+iv?uVVjen#X=VSiZEZBE;$*sKJX$By;j{Y{0?('
    '05@81lMkhv;X<92F?F?|+W+gp^RJ%me#0m<jJN{exT@pcmI*>)wiirUq$pB;s#slrd4!DHH%7i_x)c>B)1kte-BfjPRkoU&0w@}z1;nh*UiKMY'
    'WH)UmDp+>Er4!!`qCU9^guy_A{&YJc=e{d%UY1Q3H$$CzRn9dzm8-ft2B+*K)U0g7LKDg;k&_F!RWt6m?;_Nxf7FhasiF932rz>4?>X{Av-1PY'
    '4!l@6>B`bG7TMCyQcYEIj}ot#0Z68tIOi$_u*HV_o&OZu$0b(#Tn%XSvMP3&A_BF7!-7SHvUmdPJ2@l9IU96LYf4Y-k(y`^IY{D2EV`F1@2p9u'
    '-i3(Tg5;5kE*sK-o7v7gVvl^0e-*>oVKmKn>kB?4e!%!N@dRs!%>3`i+m1Yy*6p)Y%hZek&m*>jSvEvOYTi3VHy{DBW`duCYkQ_D({36bUlhvp'
    'nuE&c<#hy`v+$>?osy~(NI5m&HpDxn&IpNvC@V-Dwsmbmq9ST7MITY$(+tLTqM;1CoMM<4_3I_^1{>~Mxu?8KwwT!9^6~)=s%i#SLeKRL>wHr;'
    'Nghrt`|W1fk*DIoeM9tvdJt~>JrR@NBm`5xB6$uT!rYOqRBCcMV+{hHgs=r)2)aQsOWwlPdfs7|b02l&3y1*oWPBAKk`<r$vLo`9Nq38W*onGf'
    '1biMS&E#f<IsO1ou_y9|c`Phgk@Q}L#Q-=^4KXxC7%SAb+#Se}nq?i|N?D5N@36}vW0ySK7ZybmItUOPd^(U|Wne4n?j9|($Z3yNQ`%flK$x1l'
    '9*!t!l8fXeh4iAG3m^07f?*Je^p=RDc)m}AP(}h6$yc5;p;q}QsPHG&mum}R%WJbd(`P20+e}Q2#Y%Olfz~5vF;li9Bx%&1tK+su|5Y<5)AL8T'
    'VKTBrJH(y9bD3~x$}y{~`6^@>$RGr@w_=x*rP^4~Aq{$?fpLDOc}d$GODV1=Dz1hFK3Udy6c;@p?R%<1uxus^>%Ml`ctR7mNPSVaXg&0&(H=g3'
    'C@FIKxgIG>xxOS4DM_~GvPxkqj0VNJl%1jbh?QC!qGIkB8m8y5sx0nPyd02!AUtqPFrG07$s+Wckc{ikN?xo}YjC0@@WcA;a0W!m#XNLPB{dzZ'
    'A|fbslZ6iR2Cc9h_tT)R^~fVa<OK;IV`ZlLmw8_7KED5{dI1WqQXY+b6x3d5h#p&;M1f$^$5J_gk_%>C-NNHJ5wn0KKg|%wi!=&R;$*JEu;6mh'
    'CPtFvAi3_oxjjv*MSEVAL8f2$TK#eQh_&Q+E8(zA>8E8*7exZ38x`BOq_r1aEaEsMOWbA7=LXYlo`^Ad%u^4PD}*1|L<qpPDpankn2V^1DpETh'
    '1@<TYfMkY*CCc~Xu7OIXNl(s3HI<_cVi2fd3hoGCLF5@JxE;?Hzqu%+oJs59L#sm)wl(U=#K%o2lE(mhv4$Xrp$;$LBMQMz^ov4y?#%6pwfCfh'
    '*cB|hnt5@G5fM0?VwN@dQk&hBi6%Z2v%;QK8=GiOlo{!IPtLP=ghkTAo)HbT_*AOjy5+>WmbwGqGfC&PAiRS&Zckh<dm=JJL~9|FUu+gcAc;zw'
    'v6<N&r8>MPQf3NIwQF$96-OdT%u9?A99OXMDssi+KWh6~EwHS~1(yeDH1_iv2jH|_Zih5B&cEzy!Y;7S$-+h=;8=Q(Oa<SOQ)3-F8Thqe>IzD#'
    'VH1Nxc8BcDQ=#D@6!#jQs-5I5Lr{bZXe3Dit?Bj{Ie&?=7=Nmrno(ahqbjAy9!+)d$F&jJ$arod1gWGNZe^5MY-&=z1@lEez7_RQ{KF7?ovx2X'
    'mCI|Q#|F7%!?I5TJiH#Kgvjxu2o+fQx7m?9*i7cP1Cm>5Jsd<+V}8D?zGew-NNnuQDL*3Jsi&FUjL|4P(zL8+41;!LJO>F!x`F4(ibl&dH(~3y'
    '&Lhf6Xj7vvWZZoY28&E@sHkVun9ND%z&itO1BW1h5)(9KKtSmm+Z=|1sU5P)g9$-7mr_WIqn2V-Mb}bHa|+ujCl`T}@>GQ?u_c=t``Nu9wJ&Z4'
    'jn|AJa&)~#26*xT>)zzac;1uMwl!7Yv6@!mGw0m`e#UBW!a;RxJvn7SgiKYH4NlFoZyvB01{vjp<~(o!vyT*b*_tk^8WmyAuHZl0>>@uUnT>+f'
    'wu$!W*$!QyX|#1OHY{fy3?-H7I!c0*O2$EgR8<~9QHf|6M;1Wm1IQ@ZZSANT<lzO);nIM(+KI(JVDUWZRA@6Odj_iKHj}1H*dh_jDCxm}PUXb1'
    '*kYzp%Cb#TGS_rpl>t@~NL^r?pwOj41=E+Kd1ub)l}dkNlBa1iS@N=4vA{kf7^ulo)x~7v>uipf8tW-YN=rl&0dZCJp>ByXCxB>V6of<Hv8~UQ'
    'P?#*VFBZBDxX1Baz9xY|Ed%rVG?G?)9!wT+=GS2xJ8R-aI9O6=Gw-MppxL>@H2ui%Bf@|uUv*fH*aqLgc@u><yq^+XHp}=bNaiFqxL|M^V;)b@'
    '7|l(h=8*;6U^EH(<w0y*8fVZ9Darq|OR?e?N-)D4R*+Z>X@~;H!YnS<UDv^?V(A<(6iKPOA8`Mwj*h}2@A;o!dat^uK^vL}^vKCNxh}hPB3>Ei'
    'tz0w?u!34?6xYpAM3TGfx>HDOLos_P)mTVlvZ#;dRa=<x0-0}tJbZ!!;elG!;LsZ;VzIib3E8$-j+78h*ET%l7$#AnVZ_$LV;QJ$s$Kq?(WZ)Q'
    '4nAGE)rv~eSu#R%WcW8_9%}(rL*yBnENrwx+;uGdT*i4_oT+O%rtFzz2Y9Z@tix|!Pvq+#F_vcUn1js0EIe~4_MTLr%e98x<?-<7w9BF;+t#hg'
    'lEXy3>HPe9d2v%8FSwPWX2r{G&Bj_2d$7`O4tfB=#!WoBrlykDC)?yXt{Yx!85?IjU8L<WUY@iN4SKKin+iKwHFaUi^EJUNfXXlX@+mq`L-t&T'
    '-TAeWqpDLC=Vj84iVe|DFb_);NA_AshllKtqhhtvP)Ut5bn!g)x-nU{7e}r6VgKN`zg%_ZN4@20aCkCWot@sjx_a{-Kv~G`yAe0au(U1z++Wo|'
    '7<CtFJanbp!v1=w-&Lc47gP*}LlYGrz0wZzgpe|aDdfvYffMD=L(1s}<BDxAry@R~roYXfDb*SIYpmYcR!9XRY!C+=M5^(0mBZk;W_(<t@lg^R'
    '0teR<&1*aoiE)e5b4AND?hRhsO;uQ3paHRgeg$3H%bWB2*T5&&9PoG$Wno`32o{J04&V(1;!zV%3C5(Q6MG6t4To|@Ro2*_4RgSXZ;N}DR$7*-'
    'a!7=S0FXS{ckMLAq2@ofz;BklYS|S69}iI~yrgZ%m+MolK*w`I<w_Hdm32r-454=q)vFb)IwdY>(nD(ei7Kb3^Bp!=Ic7B`y}vy>gyq4Lqno?c'
    '%}YE&*HSvHz~cIa2`o3)WSdEr!382BR%I6>7~<p9L*1264qS_B?hKdZeXX6`2DR_=B9!Ju?-w}C<|sdPp6XLzx3ul!Zc^2jd)X#p@yZ8zE6>MR'
    '9~$7vU#86Kkx3UrB&95{TV|f9OKZj>oI6YnZi5t7wfOPVbx!RqGy!oSGW^Np<f1h@>@AOBpMAIxZdgs6S_GR|Y{u3QIiA#f9GTv7RZZNdcyxIR'
    'd~kpa(+zA#OkuW(#G2l!iFw;K)wZBvJrk|TyaguY4U*zj?v2?z(t$tB^3=<YtF^5`;Hpl)scUMW1+$hEGPYDIwJ}rk)NnW-7^TN5bU17l?+e0%'
    'aH3-Jp(8z9?$Sc7AVn}cxT<1UA+XUfspsjaL{wX#p-BXnsYS*pSYkb9{!kTz=dry1si_~@frwIFv50B0O^SmsWHdeP$>ma)L=<sR#-^Yv;#!PW'
    '=eRw916jh_9fd+dvh_~HQ&g0knk0wdaO6!6!ugIyN-G}Uiw0+)RTTo|zR=;Gk`9`7p+GWL;}Jke9IDiA&&k4Pu}<3=i<>v{xPgY#TQ&|fclc(N'
    'JrOx*293ter&av86Ju>~JNjfl<A59}1=G8l?o8@j5#F$3NZS_PMypSv*BIFfMF>yo!x=0dWTv|~8XTQzMwK(Uh$|3o;mXN6Wg4AGk;#!=VM0L^'
    'SH$Nn#sJEf31-;=MpfZK{Y%@$ge!KymAGk^Er_zBdOzTTsFcKNsE-41AkPklS<>OAYemYZHhD~tPbZ7}s3=x$m7f3k$qt@-o`~oCh({L;dTY)i'
    ';GdJ>&uU3rM?fIX?92{Y(?vzRL3Pp(ObBdo%=`%8;3F{g`#K;c%rvctTt+sk<@|{0iHxvLFX@Wm(>F4BE@BerVXfB^?1Bz(pyVjO;HglXBK8M0'
    'K*bMmD-dkl2AP~a(ij*A4rWO)@RhK)JvgRbe`lLIo3dGR+13mY6_!Z=exj+>4W4h4F*OD8;eHS$Htq6QN@AD1n^zCLGh0Gn%H6T2djJSzrplQY'
    '9vZ`QGvc`i>@u+Lz*7aF1qq(y0H5x&0iB;R<`grZq!)&-q)B8OolLD`8!qW;xm)CeT-GDiq!a6~i@^Wdmim|-k9WDeljQi%FsqR<9huS+S*xwn'
    '3>d+hcI&eL4_nc1o`u+W6-1m(3u&H_T=$Hpcs5D1udV0l8ZOdC<vO!E{i!`&Hbyg_tA<!~baXO1yCgmk;8Fw8nyZdKs(y|X048FG#f`jo9J_D6'
    '#Co*0o^SO^ok5oK$hCC6mFFpcHBIuu9Mynoh|LI3k1{hQ<v2>l+9r9_&Yf+h$QIDVx>}|AT5vQ9$ssfgv=5w@>>)hU5Lu7IM|<unvRm}^vyf<J'
    'VRy3BQDO+HPF8k3Y|j2yj790D1536M;ke}y+Ovb|VB%>Y#1*r%tK-{yI8Cx%Lk{(064aOvETRb&eR?}luu}L`NmXVLLhx*mVh1VVz+pM8&~u&='
    'lK`G3<a1hcmq(v%1`sjSc@!K>S9K`vLv?`9m*XZNpDwUN%Y0~zD><5ohXLdq8Qw-x!PA}ZHbOsc%i5?V0ievlWX%N6_e@aaD)vPGKmsBYRJXs='
    '5FdjIx&V&JkPOye9*<XNv(rnM4o(g5#H6If!)HwKJg!h;Lx-#A+?A|r>?~-I2F%~uO}n^?Bt8FNFZL{w!fvu-vJuAiK|-EJ)8B7KzS{^t+~r@N'
    '=_ol!CcfGE8a%tbYQ$sdRN=BKEz~k50_5lOoSAwj-|Wc|ba=X8rG@YL^W$yUVaPeI@7R;&aOe*^@keC6k}mjIq)nS09mSUCDHbJKby0T7%JVTA'
    '9&?B*-#5nzH?|qiLO37o#kaM&9zAe3N@wDwH#u)!*d#b6?D1TY9pqd*dne;Q4l>PeH^c7TnEddA&H~k`P;{^6ngSxTbAQ;{e?V47L3wETk0d%6'
    '0SJPDu)<>>Oyp?=6&za7<ur#TvfqgdP0PF+%+7ong77rWBXKyNi<|0GbXcWH7B#b3HVIte`Uv>IC;G$^7=P&XE{_oLp>}cAoC}&t&beJ^d}wNr'
    '8O8HD(lg;MgS)+(iJT^4cqCfDCf!eew;6Uz)QLH?%&l$q-PVJ3)L8&4^@*@~S2dT?*&>qDuxlx@3_b;=+#ObWBm2ZM51kkSw?`~FlJfE0#=enp'
    'XDyh?+FP>=H2k#@5HQ5b3+4q_p9!x|2HVwHCAe7I(L|W}nb_7XmLP)pi=Z{b`e!ycoiCcPF1wDZv#RLD_VX3_nktk|m|*Q;HP!=saBtu1MfUwS'
    'Y3(0toN6;^<_rl=<i}Qm3BmQbnl&dTiCUZE@NFHc(C%ksqLmHxu^jx$pPy`h{cP8>7{-JX2a2p7%9n|#?CthQMLu9JsMz&|Kj6bCw$%SMg}@cv'
    'XR$1+F0qUaFZr?R6ti)YU<*T|4eEG?f>Szqva8Db`;JwLb-ZXEqqZ^_Fm!L?i6)&XpC&5D$!TOyT$>eE2gh-2%*L7By@nk<K>Jb&M5g2OtkU%!'
    '-ig~oVDqQPTWkJg_>qpdQD;Bpg01@|J^_y#s>(Sb(z%O3V?!J5X>n7D++1^o!J`&PpLND*UTplVrOq^af}@k%9C3MfaH)w?)bX=S-m&&SJ=ytg'
    'D*|EuQRmM2aN14jqlW_6Maovx9^%l4Z)SJh>h+^jHm8<8ZUUhQ=U;l9pj0uC0dpi@e<E3hP5xSp0-Aj(5sTRSDKjn}2gK%->CmPo1|2B%f6WBm'
    'Q9aNz<DTjEsflarQScElK6DGR$CG&^b<Y*KiA3RkB75jx2I0kSCGyWm*xL`}Sz2#WC?znOb!~@i6UeF<I6l+TX>~|tMq^@>)(1o|6k!sr@nkqz'
    'hdscD0?z}H(!j*LR+t@~l$f^Z`!d?*Zmb)xZjrNQ&N4!9#-><OroL31*O&<-aLn~8t4qiLSTx{Z3d~b-9)t3roTr%0i>6=G>6hxc7awR4>~SdN'
    '2{ls`w$*p`9kL^zt@!|rKMvN@ydkn?`=&2dg?*pM4R7TUR5!VNa9pLe71)r14k!F$sQl4hG9W+b+y?Dz2DyfOhxn5jcZAs*hK=>agpcmr`8R1X'
    'NtkfabynQrdd{P#nIvj>A*T^MHRU7eFLV^m@RAIp^_sGt-_h*zqctV?v2p~nULhyXG(qES5=F4$ki+Ln>8L9nj}Vrq#DmipRf1zo+Y}?t)!nYs'
    '3OC?*{I$s2?hA`@mM}5q`Fd9LnW`lK%0aRUo29)p&kYthK1QzueX&h;;m($a5tj-_YULE%xa6Fvtkx#a5YC!wXKRB^@z^r8j07_)Ai?2S%^taD'
    'YFp>L7gD<F7ef15S?bbjF+lX|!Ldcsru9@i%Y6)wS?T4eBOFy0$rA}<gtg5M-oP?=u8Mmm<xGrUtG|0{((a&v&MuYMVtZMvx)@3q9lePBmiL)j'
    '!Ex4dUgDmW&H0oqDnB>#L?NYZwZ-PS1~3Uugf>S6JPw~SF5=KrUPsDQL}kyoO=CKTNATP?v{Q(3mcQ-L!X?Mh`iNkk3>I253VaAvtf+cORY!Bw'
    'Iy^LQFm(@I=i~Vpx&m@T5rFqa)QQ<)nUtb&?3Bx=%njLLDesXAnA;F@M%03$kK8n?TqMt0czu`~yNCH21m>BVo(A7XJbC7nX97?#$SZpwwc@cG'
    '5%XG$Tk1qmhWFDuX(*JBqh!4F#lF$B@^px{sW?7iPya7KRhcZUjqk)ZM;*+L-|VU*ClSW%ZArfd?Cy#2g`g34xTfSqR9Fbg`yQ?oM8GFFH5v)^'
    'rqZIV1i}^06>c$r$*VPxaJ$M%o#Nq*HH$Q96&gMB$#20NtB~>8xh#I}2cxEHl>7ANtVdQM-aOUQw7PZY%L8}rt+==yoc&wvh{7El6|UJm_A7my'
    'sgFcpdS35wicP0OWSYIsf_2mY*fjybaWBN!RfR{&9Xy)kfXDuQV@;D_onbwzuF%(+J0yoe3v5?H2kr7C3LUYl8bV`Bvu{5lq>-oISZl819L5h~'
    'Bt8m5cu1c7L9=x~D(ZX0)ILf!$X?v%?rsM|H2HAAc@7SRh^kqT)9HU}QUtrY)SYruMbVB9FXg!$Jlux=@c~Kx9tKZVThNP;xVUt+qDE{eHly>}'
    '2>EV(b_$%kE7(5k+hcv2@eiO=tsv`@5*6o1J-;6m%qvY-4?;YiVtu}`%!|w#OGX^Pl+DMce8*~l&mIYRNaV|Ziy)U8(g{eS2+E&AzY;!mgavIi'
    '&baE1O4e-b`jG#K+Gh#<7Zo~JA?N~gAgI~*k;OWUWe{TVjo&YSSKg(32FDa*Bdk-w$$|QRAD-~JL$#!;E_okx5c~%XW`c<q0dUA7-uC~X5o4c)'
    'jlzl!hs^pvIQUWHx@%?~r;>kE6o+qs-9y~v8BfyteYTHk6yL6SXgdEtIHQCA8G-(r1_Us;QkAw!<s6pDx4OoM_5W&{bXI_)35Zk`qD6<5Wq)L#'
    'V%@ydokVybZOJ}b$FG?UTW~#gTTCSJqT_l`)(5$pWF<jLI<0;l^}XesF8RDrN{-Cw1Cc^~u82?d@d@ycl|VT`&^iBUx14;`4}O<*Y?1uG=E%d&'
    'SIlcT{q+4N&;8JUuCf0hpu+_vIGq4icjr2yp?f@s{FHkmT$Mgg0Duyy5>j&Qg2q`#YBP7x^g*#ZfjQa;s4rO`#{1>m(akmC3U)*P;Y-GvVh`*8'
    '0^=F~Z-TTZ<JM!#SsN>lU_Vt&)yF!SODx`XY*VLY`gmlLkm+<%>+|zdKI%sWff!_lqYx@(b9RrRJHh!u6^TIbGza}eC;97tXDGXun&5C*&Gj*s'
    'WqKpnkh}&kLprhinT{;p)!d?!P<9`D-bk%07I8XQjw=s>#VkiZamu_&SqctGaLeY2s*x^v1-w2LHrHoL=hnm|sA0y8{ouGKEnLjEqK-e!ZmiG7'
    '4^D!TZ(^>^f~44+f$&g%@Z?)1#fsj2&<(k!PWOVIqat2YdCf+Xw`z&MTGt^(B}9){`-YEYQ0VScu-1p8)>(pH9|#tlxyRE-3!c`O{WnBD&7k-w'
    '{KpwGPu9n$=-gCj6BEWwb0dTQ;z7bA0aN_HJ|#@Sl8Bcj$8S2WpRA<Eiu4o~(%Ss6O(tY8Euxy<*ODKO(yYr_j{_Qca(%RN$s|UPVwsuq#c`Vj'
    '!J|!elAh9*oFf4qx?XPY7n^&EoFPk`sz83Urscb&u(|$!8B88_s=K+aDv%ExN+{{e1jD)O|2fG2yT{i0n96@6s%33vokd!S>=x~RHSbR;3Yxjn'
    'L^sYJ?J@rRaXY4y$70`bj1dMoWP-h=(N5~$4!Ab`so(*SJ+=HI!Ev}%AHb^v(mBEUEGSGBki47Dy}ceN3x@9bAC7p+rs6{hOz^N})&T6<1S#P)'
    'KE9u)(e=qZf7HGTPO<%pMeB(IxhJk%$(`Y^=E3f+Gp{XmQf&QrL_<Ikr~k6CdaN@HSuWUOmGZ}3A54){&9>m8htJCu6O6$*tq`+=pt|L;Xs8Up'
    'VKq#f<*GPR8&-PBbn@ZMDnPN=!lH*qx58h_Q^5d^`sSW|(W-q6(IYdrVNW8WwM#WztlQDyz%HR!c<@)N5|l-4uiTgAY)Wzt$LWJ%ay3q!&eCV|'
    '^x-fuZ0=7w(Mc!PZ|?UR`-?&1c#^{FN2A2aB)J+TPN%7ZQDWAMEqd{JFFwO#KY=g7JD0=c$uzSX<Dc>4X?iuutR|_0A-*AbG0&XOGZ%~8^<n<%'
    'Ab-BdULNFLo>uQpD%Xd(+oSx;RpD-xzdtFyI4YjZvWMf$w3k>6l1JkdZouDz?>`u(mIM4VbFs|du8Q}krJJJyzVl{Px?Pp-R;8E6rTdf8yNl|_'
    'tLpp9>Q65k|NJ=l*H5$4dA`>OV^Q4())nbBqU~z9Qwxt;(d8g{JW1n*4@b$1Mdo&uyFV%19T)G8ONSGzB8_`E8sk05aXUKg#zyT(pI;Tm`+*zQ'
    'dpHtGBcg<B-iyt2jXN<Q35WpBtRGvBk}JL~elo=urj}R>fF1Ko&St6edHU)g%e5TluMcvs&MNP&S}(AuV=Sup;xLEn<|uzM#r>p@CYh6Y4nSe='
    '^qon9Gs4#3o71PW%;hrw@`N9Jby~t#-JO(y&#Tk&>$A%H%i5>w`lsvKuP@twe>?ne-NYSsYaxKsu7+B?!tLsQx4w_{F8XnN8^FO5&gPlh<HG%E'
    '@#Zjhb&xw><nYr+x`9PMHh|=GW5B0Jg!iYt7(Pg07*QUUgT$hb3xE(q{NlJ1HJ-D69G9V9_G1vRV{JEn5#V6GKn5>D{4SRnAn@WSf4R(lyy<v3'
    '*lxUn$CsxS{K}G_N}n(CmxmN22_$!xf;7!Sa&TAp&U<|Jy!`H>{OP6vKwh1cUZ0lVo|Qjb)jqvw{&wH_{GtU}T8-lU`rfD=opj^<W(1gEX?X0^'
    '_J^(Lyw7#v%drZG$L%Wr^0)vIIvmC>7U|nnVWGc5FaU429s)%Ddbn2)4_o{AAZ}whz&FGJ3#0|#HtP}}2-vU%8RH`rjc<qpZM+{iKu-Y+P=yo$'
    'nKSNn7V_gi;rY=h{^qiQZGC+PT`0ajue`aa-JezfFMtIg_^Rup;@LcZGRvLLvJn0wN^%yU9ZT9@92GuX*MGii{r;-^^IiMHW$n!wu&Vs>vh)6`'
    '@#d@o5k0}y595m-cW~N^1EN0exrN;iP#U)>4AX8LQh~){@2(CqCzHf#6g!_K0o2{90C2E00799mhoM#-$YCQqXojsy%R%g55GOdjI4!^+39%uJ'
    '4d8>Hi0Dsz&#_i_HX}sVDM$tO;sT}yKfTOe%qd9N(05mjzrP!OylK2x70;LXvw0TpxjinQE%LA`uud>3f+Bl1&z;Y6$CS*>=^REWeK<}5%->)4'
    '{{D9G*EhYNZW<r2>%ZK!Kfh?e)O@;WaxbPS{O<Ju1hoh-0fOW_K4?b=tq3k`>$n@8(##S)2*3$t9_x)CkK-5f)b%obeUOF01gfx6xcZd3FhmI0'
    ';&Iptuf|D&GbA_?AzTSSJ;F~kBg19{pB?M_r`;$v{cx0`0LYF}kyi!a!<#(JT`tm>3qph!|M7A5%l+W`5L*MKj>D>0cTNGtGXLVZbbDO7JjhF0'
    'U;+5#be4l=0Y?1F>+|YA-VcEfE-2Bj(4*THAbNjUd2?2J1!?3XO*HHhEZfm2HSfo09(xHO1IeG#p~R<B1m8cr&x&%J;+@Y@XHzTzZU{al-K+o*'
    'Dip2`z^R2GKM)@L6(X^uT15?x>~?J23X}^w0?SNrI#I07&Wm<_Vi!<^E@LZUkgq5_8CucP62SS-&xgZiXu{iz;G3a1@O{Tq`J?0V%~A3GtcpiS'
    '(dDuL{W^vTB0d?~>Ph<TMfDS9rt$lI7h?12y7A_`0x5#<e7LMa#onHmfzR9X>bvvGIYbWje3XK<q(TW0+&0{bP)gttOFNkY7TUBk*~!CUd^L^}'
    'pGDegg-5I!$aD$LKFkr!GK2^3JQ`B7fWxpAz%uSwa)K?uWig<gr&>X<>4~6I&?YznSYZ0f6?852>9#v=g&}VTfj>&ldoX}$NlxYVxI#BgluGg)'
    '2oDGgga_{IV4OK$<^aOm^9r@;rhzBG2R7%|`|eLKT5m6EaOil$hpRdOgt><ATaMDRUJ{;th;3~%XaPh(X2uI{H-0om+>(;rOEZd~Gve~k8SrFa'
    'tPlp!m^7(hqxL@KZ3H~iK$W3RpjoiYP*@7gM3=45sI_l3v5|*-LT9gJjd4MKt|3CpEDg~-_5QjE^dL5lD3%PF08#p64zp9dIxOS5J}O--3y>KA'
    '0$6b24Tob$P8RN-KI^pn@v>$RKD}rG99%#HF6^h<=I7fcAj0#HH%-{CAr&eLScbAZ@L#xdI@UhqCk7*F8_W1=%;;q~jLYYy?1B%6$$m4|YeswZ'
    '{Xrul*^2@YFYt5*9}OXac*J11@NHNQqrpKEF%?V@H2PHj1(-|ZXnCMq=eTD4ej3ST#^5lPJFDP(Aj8LsaJcXhK**iW3l|4P#Bb+|0>FVG0zQbH'
    'jwXx}AvSn|H^XQ{cYeC5e}2(~iha0le7<e}atq7c`sqdU*O#5&;JhxYP`7uNHE1Z50+_%o;~EK{F--9ga+`qtF*3Sm23JRntf1*}*dmD2sT}uW'
    '5VOCdezmBWc;}bhhu{Gj_$EA_aN*QtN6XytgCdRR+&(=`<7WMx@seAIa%FE2WzEv~>`!;Svq=Jm2%rU_^(=SDwP(%<OOf`O{tNiz@#12D8_pa}'
    'b1R6@IED4Tzo-Hn;PCTp`@<CsPV={y-Cyas+P}Z*0UW5?>$5Tp6pTOI4MUV+%HUX`U~MMd=!}vBgPfF|VR&<}z64Z4CWvdtMQ??#QX~Kju^cA?'
    'K-D<I3c)2^E*ONsP~hfoPih}tbg<WO$M7joQfuxRT=^2>1T->$7sekx3qS$eUtW#wR>iAD`f8bzJ;6t)I~NCq%fkX9VFo;WLgB#{V>!za;%6vY'
    '4goWq8axyL0S-UkQJY|Ge!K7fMyy&u3=)Ne0v81A?g%a~qnoGCn#nfeVn7R^01iSa3NY}A!2!{L1kQ!Q0}Qpo#i;B_)R7Vp#;0gH4zgNZMoP+n'
    '2f_w>dnQM4s0h{zJX;Ho@i}HFn4#n-mC!~1csz-Jxaqt;t6t7iFBq}o;~9J#o<Jl%+`#)(;i?b@0H3Ra!qJ5JAl`7jDqkIy@GCIah-#ojzrO53'
    'az4>jHDQne3ykw$UUi{j2nZoj&^V=Cb)+!B0jB1NhAs`PruyfSxg;VGcr+RWg>wvjVWpkF;NE~Oz=4ru$kc;=Q88(;CsYc^3H0KKK_g=xNDfp3'
    '_YXh-GU1wK?oO(g2Sv#MK7vQ+3%{1(F_nv6j9;}xEE>N%F2B8Oolc=ySzS4N;l(lwTZH8x7kGbFN8WU~fWM;%0W@S}NHpNWV5{Gp*DWmwaz4-q'
    'BNXiX<#ivz^O^e9`IR=O4or9<P<+`z%)^@>CJ;<gH(?VfNO3t?F2O;sGwvfl0vwoSAh5{ci4%mWG!a60rhT{dK;#KaLSSXVP9;3}lmeR+HXS$r'
    ';<(JbjG>g&5Sub(65$L2uS3@u#41{Tc~U(Sj7axjVBzSoxo|^RGQ13w1zE-g%+4YQ1ODQu#B}wfa(RIGnSlYF)J>D_30cE=4a@)6rwQ=+=?1#i'
    '{p*|IyNmj}OJew0ITyb0P$0;vq@=2_IW*C8MY#w1tF$S(TKg})F1H2Ib!tg@>rmt_BrsT}jB3VtCEkx;vDv}49@G4$&-I))e^`Lb2-OT>A5m;z'
    'WN^X6!BOHnuMz(oWM7@v&!}!l+bJ8@hm?(1r&VBrMSZ?&|Mq$S0fYU4*xVu}g#4_^dRr0b!QQ@?AAfnuxDlENtdOeX{Rsb{T%WF+cmz09y}S0S'
    '^C~jgxuTJ|5+WvyTrAT@-71a7l8TVBEGeguyQiBbdJY=L3Sf{uoz64Ltm%W`ofXX{6!0reU@`?{xcgW&f;TQ1>CzHuQC1ll-vg<`UMK`gLOc*B'
    '10Spr?>wfiWiFMvVqNbp;hLc=Z3e(^2A^JZfd(?ucbC*1JOM;N06zNul(h?75G05b)Qx6*j$nW?EEh&c|5>UBCB>a6YQ?(ZcwDI3Fz+XIC3vfY'
    'gah4$)D6&iPYGsU=#A;NoUsBNq*0I`+6~H2a-{%I!UKItS?QF3XJj<!eDBZecs!>8$sr!VH!y8sg(RtcAvjP9-2d%K1-YTBVGx@F<>9LN_ji;3'
    '{51R9+rfW)7~{!5Kg~Yhbw0i5{B+w!#tON*S|X>&<IT#R%FsCc(A8m)7H<jfmSbGKEa0nPqJOz<{S0tkG(TQ7oLNJUfChrJ1#-G^S`jiKnkYku'
    '%21G~I8l`*GTc*YR$N92?u<T;YK4qokibS@TZxbA01S;}rhp+Z!TTBD;r3YT%efAN7v<2i3`(2(kYRi$lyS<SG-)-#a$r{>W_W%BeL2j(y{!HA'
    's`t-N(|>-P{^iZ!pC2dx@2>~{_xGc}y&L@u2mP|^Di9P+CWuwLw<>qQo#DELBg1#nbR+4=BZ`K)(X$I2=odnrW_fo+cf;6q&XQw#+C?@BGYcC+'
    'al*pk=%<t)2Eb>uB=FI|B;f+ip%iB+U=iBE#zJ3KDqeYwG+cVm=_I{!CN-tqpzmgRA%(~a_lZQQ&v+olK&wmh4yaet6qEv*awQ)P0f1A+1-A}E'
    '3i<#0yWu}ROn!ge2RQ%r^YXucUjF056vFe<i#FmSc;}ZVWe5*I;6Kk116Sb}pjOv%X8;X84q+tr6xXl!z29H;A$9oCPAyz3?sn=3;aCA1AQw<!'
    'L4}Agf_x?E!lz3s#KJEFX66pq?pZf7??s?KHn5NfRiCnQSShEsEFHr%$&51+CO*mIaYE5c038FxQS$9oi<OO*G?cMcoZ0atjeWm6DRUuS%W(<r'
    '8y@Os+8GvS{_%eN%YE;!Z~OoA>++vJ&HnPH4{$!dzyhn5nHLf^JOWa@c)^MgEf~HQ={#f!arK#sW3SJvaPD{o!D>0bjjK@(b?U4qcWV1BmX!CA'
    'OAcE50|7Ns3N{Vu<iRqvsJO~L=})(<x0iKn>&Zl!yWI4dtO{-b5%@xe9mYpKi_!v%4W&CC2T>65>BS*(5bs_s1dT?>G*dYUKZ;xc;R=wsrx=vr'
    'yK%{Qw(tl;0e1}N0u}p@_ajNs;PY+g<4p@PgZBd;1nn=53ir}73eo}HJtBcuXJw%A>a2Esh@WPHcCpOAJgq_`8l{~|e!E)OsTFscl~7yA5S%J&'
    '5s)QXfELTYti!BLu6>qcLWDrDEpM+H$Yk+zj0y(P(<xmx#0KEp$a2nQw^;{J;TLKM0Xt!AkdoNM99A)-U*wV951XN0J%sRStQ){}!*H&QwY<No'
    'y{6wOLpwgMLs^&zxaptoT96sUa=;1_^5&xU=CY2ptA@rh8qj#j0(<d_7LVY(VKP<WD+fhr);SZj0<zR*HC!+4)r-4Ot9og-RS7l9dw9~WhM;Rm'
    'v`4Mr##pWD#766y;k<_&A+cUm3^o>?7nmFps1$w_H*>?nI6Ew=Tv6ZMad0;6vIG1eF5*KuOc)$SmEBmU9%@zhWcQ-oS{P4Y4PZ;L5V&l_BzU4C'
    'Or5FXDN;pv>hh;+#DQ(R;loW6dU1I`5B2Jl1{rAu3^*WqdCVRJF2s<yPkaw@aM*3QEqP4hvzq2A1!_~b5rxbE83;_Xx{p@?5y5Flq1vo1sQ!lR'
    'GTetjP?LhS-+9i>2n6uQ^z5+Ja4|7J#L(^(CIaS;K1C2QyF_ZBx-qMxtVJt{aN2diW>XU81-pQofh4!ENA#qTHo@7)+hj}25D!EkY9Fw-0?APa'
    'YTajH#?)q7eUMk6n3v6ATIvh7mt71N7|ZW2YIx^|%i8@3bP9PN{X2q2-~)MRly+fWx^)=gn5<2xsb&pJ8O`vBLJ}XThzA!BbB*QTgX-}mw7R&$'
    'upGc~DdT|Ebv9gXkBi!xqS|xx+Lw|ar;7fp)RS%<vIqH*HA?}FW;xU>@A0bawJLn<O2zOi00$NZ_`Fl`;o}u6S87O=AwsyQWy}uh^he7ql=}X-'
    'c+YNELBRtytDs^mA77u9AvVafAWkPNIKx7gUmRDk#>>MJ@WH-}I`KgZPa?3%keOC3G;Fi*J80}rJ4_^z)dEsPLCaxU9XfUpj##*0Z4;*Em~mk8'
    'Fi13DU7=rY%+U-oCgI-YZkY|?HZm~L^Bxl}rJrd42m{5;r5Ep12@5d6PPMCH6$~SO#E;_RZ!W6ru-rC(y+bt8_<YlNdsar!3zrR%fIPgRMAfly'
    'AaH-o7S$VA-P6(wY|}E!N-Q&r0^58iCH(1?%sVy?PVn`44b~XO2Pi?&Aj1;f2yO=63b1rl(}T1?esH&x4TVYW<qaAthxVdQ2h<~W0!6)8I*n2j'
    '3O4yfEswPovQ=bT7T~}K!Mv>4!%cc00S<q(9_~VVB{MyiUZb+fYyluRJeT{!cEjra^>q&rS$KfJJslJ4RLm}~VT+({KnxPa(lM8Rz+TUl#0el1'
    '6F9!((#ur=vWK@JLdJDNNl>|Unr+Gm!!pD2$j-!ISjO#`?lW}8ps@;FP$m_D<PTe{{US(XZ%!_l+2}Y4)4H%-r880@KT1G@uv7OZ1^2w@ERIWt'
    'Xu(X4(GdWIUBX|do#;TlGhAvlhFzKOtCBC_VL1*Uf4G89HGs@7FA?X|K3=h909as@SPi~u{Hp$fM508)axM#eSh!?!D#trnmEOXgo!6L#9OQv5'
    'jMXm+jb2|iv1FK2{4NAW-h7*O7@=S%&Psb@Uw!Q)&_iqq-^3iV7j?2ZriZ1FD=%;hIN_GAyO|K4x&G=tJND(4_d`!{AJ`&_3Ov^Z)2ocK>^$PA'
    'A@_x0m6~FaDbhV?cQZn9s?oX6x=}c(UtePFb%5~O%l5Al9$RKe6bueP!|Ok>{8f=oRqWjq-au>=-q0FX-!Sl|3xlvBlElSy?6QF*1^yH|(rbj_'
    'yWzQzMBqtZjvE_?+zO5Zeq5<R98#^sD#nnw%j(Tk!s9??vF-vdf@&cvW-vaI>Ixq3jwv>;so*7bTZ)d&5GbCnix_OyAPDazxMh_+2r%ptUZMOn'
    '1K~NFWqyCv`_GSK2nKS8-|jnD5s-O*2|G+}a?JDhw}^Jy?^*M#_#Qs0R0unBdqg=QR>!3~IWoM+VEeA~naBX%I-*TTH6)oo-KN2T=V~d!Q4gKn'
    'Ol%qU3tI`TQTrIu5_LBLp$^P4;+#W8{scr?HfO3HmuY1I4dKUI-68Iio2C7Ib6U39yk|UCpk}e?mzfd=1vc#6v;Xd7*0JcQxsRWQ8~W#mF)m<&'
    'ARkX)oIl;bR@6US)tpNF<#q3`ulq>S@wyBS3pKyqcOg`FWS+=_pI7l*f?a$U^!u7DCtlY--y%jTyY<6gmoOvNYA6&0ChGIDCaem4L=`QU`(iU7'
    'GhjfAjh-nFRsDxaBCL&TL4XBW7_dTgieDr?msRheg&7x~Sa`5;rz)_sH{G<62`l}KssIvIpE^kS@r8eT+lRpXe&0nV^`9RnzyY}@)(e68>#OeH'
    '-t_+d2FUawV4tq3ac;ZdpC1(&!p@j$0Wk)cbmgpz)+BPRkHQBxtd1~$bfl*Fqysk^hJ9x4SqnpWBt^t$(iO)>8H6%rAb{s?sRIWV7R=C?IseiH'
    '@DcF8yQ<k&;<AdpQQb*aqDF5EFLPXSVR;zziDE7>O;jCnh(4my#ok=h*+Y5N`^UTCzdlX=^V1ZW0@f~p8T|9Z=wBbl|M6}Bi2n9w00aBm%MPC7'
    '&3}E<|8#@sQN1cA?Ch08^#BMZ=bFm+^KI+>1@9IL2si5H_*msl<xOm|z!D;NAbUp*acG%)TWp~BVqX4?rBrq(tVc5ze3(kisc~_Y-;tps(Syv?'
    'ohrVhrdOTI;L$~F10@SkM0iXV)4C`<<2NT|_abgm<7@FwBnW?fGoZ}89sGJv4f^e6_m|ri^yvTmH2<HU7Xa-a??-=sH~Ixh)~oJ6-w&yY?}v~#'
    'St{0tX?}0p00(mQN)#_>lc)s*2fjlETWz|EqEwR}ol%c`663RHa7a(WhSEF|1iEs(xgX@_VztErVu|V)XN%nJN%iGvO=1l7fstXPad*Ot1RF^X'
    '*&u`nf(;QWviPI+2Sf<*xeBnUv6{#-cQJe|b{~=hsX&nPNj4US^!NK7F37`wydVGTr}=;XvizT47Jqv;{6C-P|Mi*wM5>PW<L6+SARfQp6EtV^'
    'Fh1CzpP_npZFa2AO0Q2!H>%&NDW6c>j?gzD^`TW1nay;g{fT@QMWP><0!GDiVE;u%#tlvSZoICBz7V*mze2QmLI>(x7?B2qM>Pa$77QRek9XX='
    '50`cL^aF)GV)P|v0gWLeMjW%S(^*zaqxt|GH{bvc6hxZU{q4T@w|Are`n>q(r`ccL3}9hiFlJ!);r^`pP5~am0Jtp(p5&_c`K}8S1ihB=shZs('
    'x=#9V-C1A)$VxAxR!9g$LV)ax8evkO=#EMig##s=nc6IK!q#3&)`t6gaZq@B)c`Ck7eIemq9i*Jm;AWo2md@Nt5L#2$LG5?Fmyo-nuWYW{3y2U'
    '&sk1Pxy^by&5#^;!Bhxt2*{}50PEWN+nfF`cP%XWU!Uf{=hayaw-GQHCu#Bnha`YO(@*F5m2#+imAr6=(0#X2P9|w+1mZVW^HvON8OO3Mu7>zR'
    'mPGuDgeW2bH$YJhc?Hf9xQcNaVe?9TPdqtdlb4D1`7#fgxj(DDy<`LE6)RMV16g69H#ai45W7N~U><*d+5PmQZRFi6R39+D5YNyp*JJj`SRlF+'
    '*AW79!;)zp-}Cvl16Ux3>h1P`9zFsz4#yeMx^#`w?mDd|SrQKx$by-Nu12KAiWwWR@yAM;`%Kc7VUzc;E@aIx(X8B(la_E%bj;W<qI5EGI?t@R'
    'A9PH}H}U<5-$XpqlLZ@X$lYLY?zJy3*(@ljI7vA{&UkkMa2Q}9uYp1_KZ0#!S+d3?eXNZhu^}S<VG3V+HcKgC%wr>vRx5$3Ax?8U5BR@jOk2b~'
    'kZXEWIM=QnicPv=c_huo0kY-+MToeKAfN1dU|VPMMDj{7xvI*l)_p{Eh|l|hDLxil+%*yQWKR-PLBvL$Seow6FC<zBPH?MqLnjmuV0%VziqP>F'
    'EPx}O`4VWAV1XegCL_I4sS^PP_WIL{raH4#H;EPlvknsED>nDB>1?Txa~ov$DzGClubHO=5n=`GyncODzBtHVGpl8%?_!Y`E7+V;m{v$pW-i9^'
    '!7y!N#>tF#3z-**BBp|;4M@<3Vue=pJVq=`A<2rtHCNKT6rIMwj9XVCvn5vSPUe8dOBHhAcX+FkbLVmHQ{S$T_QJ?8=_4cPsxATp^$RZ|)&eZA'
    '&+OT&mtv=k#lB-;+$EC=5g?l~{N@~zQzor!IpGP_6VmcZ$s+;=mdEFmVOT<vE)EK(YWI+?06RmXjx>wlP@>Kj`I8v{Ok=N|+xAs0mpi8K9xF13'
    'I6>)POPA_sL!pkLJK|K(9I4nfQ!apwSf@gHH8q%GD|BzLg3Vl;?P={D8J_qjz=7DqWnh1Qx@nn1#cnKZ4iN(^E;j+0p~7Pd4>pDO996v{CUPmu'
    '(MYJNT$EU3@sL$AY=M#q1Lv|N*fJ~oxu}vW(Mm~v8)uBnA&aybwMg=SOO&mBmw)kdisBNc+76UB&`0C0)?A2FSY~Qg4EAcKtN{jGBt3e@TTwT$'
    'wAZX4v8;r>bCLF17V@4oTjvF=vE0j*LuTNG@#dFQvFf_^0$Hkj6vGPljGF`?BD1B$5fXJ!-V@-s1#c#X*n_MIa|<M^FWI;$t0-3zM1>c}B?(gA'
    'Z0!^B$7rZwOpc{f`0Hw%o~R*Zb}@eaONUM+;)o+pC((zx*e+p27d3li*bKwcIt5VBf+()`?yB)l{s`-ZgW!4*@1523yrRlK|EiFfvcb|WWK7_w'
    'h(U?M_due|e87^)+hnL2KNMLJF(*VQ(EWb=f^4z$ncAZ#YzR^^uMWk_W!bajmME5dCJ};A;SstfP79oPZY7rr5z-()`glghm&)VOfFs%sh7m*@'
    '6{S{no2la4!$It57=w!kG87&vT5Qk=L2|Gbhb14m%$9OkDiod|6h|8PK^z9WK^zbEk`Q*jSIWtRPOn2?pm8pFy%B)8KHM}B<-)qQR4Znx(o4W#'
    'G9c$ZCZrB(C6hTobEhjSRxNuR5NX^VHjcyqvXM!M!gIg{TSPSAYi86e`!D=c&CMLJvNJMM!XeyjeK{OG2uOf@4<zSgN}}~5=)XYY!hq<0U4aBd'
    'pI@|*2><@N&(QRqw3dG$;Jg#_=eqF=S@b<5dPw>{lD}GkLXkOh(|oBWzNik4c3`fn%7SZWi^8B4ZIt(r(?Pr`HYzB2?{uH+<8V<DgVVtLGWb!c'
    '97zhhmblIZ9dN@N;IdchTzf16IIk#3IhNBGxfL7VG1(LK3rG)$v$!ob8Y4rsv&kf9k=z|jQDotm`eeI}+hItQ2XF)q-4n?kue!)~|MqtHA0H;j'
    'W&ZwlsOnP>DdFGW4*v4GhrI76l75-aK)~K2n>beZ$2bQUHyR%Q^+f}Bj)b>b+*MbImS@n6x@iRoS3fIAB5*$^vw#40tho<5_apWf%$)!-*VHEH'
    'pr=AI9)(yjMn#mHFlSyIOE|2I7z<7l0#>luI509Mi@MLk8^E8sWS%qUa<^Ae(8+{@5AW6DVH$E#GkNUq?*>SCfyRITy!Z==F|FTTb$@>|#B<i5'
    'SmmxL6sh7PcdESIkq1(?YlESnS-xz*!jy8`b%Nu@5N9!z-0eF=Cp&1AQkny2ns90$1Cmk*N`}CV_<IWEl4c&BQ_N&=AT3POlAdW&Fwe}w!&65Z'
    'NiZGD+*gvKB`WSWxz(tFi2YeNa<DE1t7sg9bg}oLf((*qL?$0qbXE1B|Bv@0SQri_4C&+W<^#>9LH$qg6B+=acRQ`P+X%ycvoi6c=%5H2+Ntk1'
    'tKnuPgsW5cAWzt}FHf;KZE;_NG}kc&-uV|aNGU_YvlY}zdAdV!<7upB+2gU(WKlr~4y_Q|i_E0V`c5pr^tdTDq|qL5j)3M)^$O+-aNkEGX4$S1'
    'I}O(^!&VgFeDB3_fowpJ5aMF@Id`UFj*~T!Oh{eBwz8`=A+zFYnWyJsOSdXVQ;>UwxF#4*Ae-v}qKIMXH=}L0q*-8RY&O%RhFEZ<haCn~G5ip<'
    'hV|ZN(BzUb#%Dp)O4md7!i3#tQ6E#mP>J-;<oN@p02HCab+bTP!ybXM36uJOd1QisP^>MRaey-<4?js4>@L_z>Gml9`9*_O>x=5`ad9a<m8er6'
    'S2AVp_t7wluZTbe*2be!my9t|F8z%WWU7z|$E4am;<4DMljuRMnslZknPu@0xdieIHG;(P5Xl2>c--0#D%&b1c<N`d=2jgEQg-S`iNk<{$7bRw'
    '?Je${GN4Jrq?>NmH9d*zvnhcb5pR~ssrZ4hf13=7k-~Ap)*-IDqnvBP?hSD!2z#OVsY7+Lw7+RF{qkx<XQ5?xiv8RaUW#s~Di(Pr&;>HRIpY={'
    'wquiCa@;{+mQa{M+!pEpvXM%wn-MrP5s(B0A#oc|_>mcJ-j!QVbs3hVNJN~SWTMSBGz$?&BZH7|2hGD`P+LzqNs!{=q6Zp;pwSdH{7K-GZ-akA'
    'O>U10w}c3$HUDyzS3#H%T`n?6j*vT_D~L6T6nE=_hH1vY>XK7q#T&YnEG%tbTm|QDFux5p$3vdvQqdTzNFh{X51N#`gr{6dZYLp=^%jv-B_Zl0'
    '1~Z;2PMXQ-o})gMG1GEwURbn|?V?pb)O%KIvXEzK?Yo27Ltx$m=22BUS&{IVp@f0xVY8StE!{CJyg1CgI-w7J9dueVH_RY%+}Q=t;GCw$XVQ)n'
    '0!1UcuORM0%H1EeH96geAh5l5RU8&zFpp?3tFewCCpui)obwqIKn)bbprz#Q)q7Q4$YNu10-02DTP#3L((bIW<F=mcaD++LD+yFl3WM6*e<+uI'
    'J>$UWp{B`JljNF6EQ&0@gls^v#f}OvI{=5YRrOY2qD?7xZmv8iBQ62+MDyI78NFbNTBIRbWMSf5y|+%Wo?qK%gd=Orrk?x@8^?0K&XRD?P+?$l'
    '#C9|D8Zs#6h+FWBDff(2^XD>UUQ(t#<K_>=nik)l@}^bGFU$7Y=9p;x#W<LHeV~#crBO!aKuUV4UhQhkF_0tAgK$6<!c)8k6l4gHv2bImfT%d)'
    'R1}R8v-QK`r3$L}l+epN?8iHS8!$056S1FLz?$BQN`&?`XHCDOI$mPQIv6WgxRXoK4j~ns(BW`g#{ZmYHo<Y4ST36JnTadKdQ=>-ipgn*wo$5n'
    't9%y|?Kx%F7R<=gVh2E}84=YeL=<l$ze1h&GtID^$g<&w5Ll8WWk!cc9oNAyLe^`?!o@BlO^CFC6$>&(<^>66`O`I4YBYFMIo7V>w%MkKW)Z7;'
    '*tIVeF%oVJvDnh5@loL@C(B93G6&KZSs3SO&)dq?E!QNXm8^=YQjAYTZFONY>4Gpz5MxKejHX15NZ7~OElLREilSpGjdG6ThRi6<@*fpcbB@bp'
    'kX6D09haPOnGR;>l>0~uD|Gx?)J^4sC1uTpOT81{bH(sJpsz!s2JG`PnCUg5<8|+>r@2THSvm2P(CBO8_O$xuvUzt}W7SC9BpVr%b+P<aK-^_i'
    'd=v!vTC(WA%$sCw&LOv}5{-$%373UWWRTrY`BGy)3S!Pw;Iid00Xq<QsR{RM=?)|Tx}cFC&U#aijtCAd4@>AwZH{HYS@k7DJL~BT*4U2<9-qfY'
    'gc5x*EESPlBDPP%`Hp3O%%T_Pgv<fA1J0L)Utf=q)#7_T-Su8yw%%R0PA3Umo(DYsBY;VIa^D1aYmLjBhDZ@I#pdb|cbm0Bu_B?Szs1IRs0QLV'
    '`5SzX82GIC1yMojrGh<ZmN^@js>O**mRA*vd=l3mbQnTeB;+&;FLU=nvXB$$7i1~@Vg+@B<OD3r`xDnZnOq}b>DM`549n~ZP!Tm@sKbzl*OyHs'
    'r)NwOBZqX~G46t92k@dI2TqZQ6y!4sl86%dhOu-?ra)dkrI{&JAqL5ld454sx<{y@K~y{l#_pJ!Ej%KZTA5lrBnM!niB8~yy>==@0r<k%P<`oM'
    'HFHFRrVQav@5n>WAFf&Yo)jZ#oE^Oqi7`h6hm&^%BzH}5LgdVdh@7RC2O%RWu&@#D;~g#!OZVpu_;E;)R!X~vo0J1m*;d085*S5vs)Q@7N}8#7'
    'B;)D6k{IKhnUc{?d3Jlgp6PH_?xAdvfu*GSAvZ2vD?Sj<6HB;NKx^LGyGs&))m15)6ckV<NEoaC`l|n8RR$)cug`TdfI*P|f^)f8q<t`jYo7R%'
    'CuMLC&GN3q#?i8ff{Kn1Jzgyf*GDBqjA5te42gAnDw$G3=#0z&7dT=nriE3)S=iA?_9PgaN}4JIaPZBZa3}M@EC}_jT)sGCdy#T@IR1mw$Dfc1'
    'qQ^XB$;iWB*J=T<3$QAhy7`_&m)iTQ#_z9(|MxFPFHbADAJ4+L7jWjGIr+P@Y3iDz^gN1zY_4D~FMT}A4prtdqXX*y;<)_&rp-wW1}Dg!Q)WAO'
    '%0TTQADF-i0$&H3Tt1XFa8&G}8$A!moL^?g#317HV;x+;4uZKfgSe-grJl+=#t9EB+v~aadgO5)Pf4#+0MB}m2fjkoS1|SW;|nC_ZKRX0FYDJw'
    'MKL6^8eh#`uCuBOiwe(PKwyx))MT^{I!LKz#R4W$D%SuJ*l^hAw6@@cbwpB>aVLw1%&05PiF=z(L8o?G!topN)Q%qq!EG`adSW?<!OTJk*!2u}'
    'K1tHeAY1QAmq5+fnF?kSIZ(;!pH(m6dH+MQcR1U~>2;N+IeUA+<5@o6axTdvG4<)-Snc#n=jz=!-@K4_^T3D#8}jjZ^o?eRHKIsx6w<RB0&qNP'
    'v6^z2w^tAK#l92mnRJV>S|@TzDSd?HWwqBcvXd}Jv^;QO9`cgRu(*20<7;%thAI+Y3hCzOFG&($7tfjOl1VxXFZdqz?}l+~D^MD?_Qg%|XgvHE'
    '$BSS_R#VpeVLIN3upyc>DL{}J&lH#r$|Fh^e4FP_*;!**o8~=;iWwIvXgr`dKN#4qW|R%Zd!z<=EH3K4-b5^>h4w3;PW6I;L0xR}!d3^JbY8^#'
    'R7cHtB30P|y&HT1vw+|b42r?1O?tC}hqzDsaWEVdI>wxiKOV=Yoqc=>mbO^akaQMD9L}BPXm-b_`!F)@QSwY4@_bnTRN0d~-y4kz!ZGQ%q<~9*'
    '>}g*f#{qk#aSX@O!bgMlfzD!$*a(j4wS$JE$z90JaWi7S#O&zR(xu9~!$JbaTwOl`p0+jPu?BM;cBGhAGt_+j%P|6DF%NM$t($h)06GoQWF}B9'
    'DO@cOBqT(6<?$~b@^$WJh8r+sDdxEN{{JiL%$nLtvLO5;J8Z07VzpQVNC>T<1xc(HAPnBR+je*KIuY|W6Z7-t<d-FNgdQ+paaFhKEO|2XUdNu%'
    ';zW{)ub(g9#_MsKIGM43-b+fbx0s4)Y?=Y``3h3s$_<^x&G{zvz((Y+`Dokg6D6zkdOZ;p(hydbDOv0_vdzP|Urf&-3ig-!nuL23W0&3B`X#Pb'
    'u~wIyTn|v<<%WgcGoga!^)>ODh+G*rLK*gK-OY&mbULGrMVy!GeTCeXk(^?$4zdjo2PVL-^pE$4sB7(&vHST}7Ekvg6>mj|{&cI+Ow>Pf)q57d'
    'tNXr$%1%A74SRfh4jtm2YI)pN!jce-<i*Nlms8p(o1?9eJWY5hm7#+tAGw&+H=2o8*siKkBcN$<QbH`Pw6`<VJ@F%>=*Qwc>Q6+Vt5wB>)bT%;'
    'lZKCftl>NK5%JDcO-A(-qv@PbreUr``qIqG#|gS@tk0Lb2+IeHNp$5Ki;J!Iv+XY!XxxvS@kPVFr_H?5;^?a6MK;=`s#HTEq<y$)*A4(Ns8CSH'
    'nLcD~oCU8nO2o{`p$?j;Q_Z9s1*(d@C%|V)iKWdsupVDaM651bh9Ig{Cuz6cq#W+9B}`!dO|AMmjwc;-{Kv{%m$wre+xHr%Q(OW?^19ds5xbtv'
    'M1{xu?Xe-N8I4-1@Q!L<AC5%8jsrE_d6~V{lxlu>7s<L`mi}U#ln%0?OMQnH$MkiP-yj3WFQA?%d(0H;Bg-{t4{@LxwTy4^$#Rlq(FB@q<DUxn'
    'p7|Ptq@}GmxUqlM8FiKYqVCfDY9@aYp>0QdYx_GtTo1Otzdwo9h>M)aY$`&%a@PD}Yu2*~RiTes-29U$hT|Ole1G)Yvvh({@1X+Q{c(QyZPCEr'
    'z-zT@s&lNKye5VlkJ?enVs~_%oU%>I$c+d1OYuVFQZ?{(iJ*AalUO)nqlbE@OFuD>vHTs+o?L8rj-VkgXy>KshYdE*reiW-ixv%ksxqo%5&v`s'
    '&!V^zFI2p181j+7Uas{4<+9R=K0WeXet4S0X{2J47HX$FZaE6Y(xgnbBHF|fJ*dl;h60MXhIgMJLi-h!&)=W>5lLcmzQ~1U7deKIRdj-zmaEL+'
    '62w`4gez!4mK!n8apK@e>>y39LXCzs>6B#~HJt*ApVGPORh%C@43fvl83u!+SS3&N6o;=Vy=EA}O$j?bbhpFxy0D`)drvhEgdj!88n^QCnyQ&q'
    '-RRmNmP_tx)K12Y;~0Lr6H!FQarbeis`KII&-b;zKX?B4(26J|Uy-N@?`j(JJskb@rT^`*js=aV7pM%9<}_Z6xz}&3Y?`UBm-uulbp~c@>NPx8'
    'h=6dMw8^<Nn25*|>vNzT6=@V7yt31lhYKmQpXP591{JBtK0I1>+YUH&UK3Sf#dIGBm3YqvM12ng-;H--&kPv{OT5f5&W*oYiG&k^)h{Gx+eHDV'
    '+C~v(w)5*#{g<bch|h?d4!&Z3_5JbqKfh1^`rQ5Xee-Er{Rpq=y}Gd7#pPa9+M??pWi8B~(2wY{&!Rjly0?v%-!_$}7S7Z%Q0t{~YU~R>RelFK'
    'gpyRTEXC`ynj<6>H<nrfr#y+|#ava#s-1*^tHL#cZR`!Dt(so-z1ML_<45CGe&yP6hJW3KqPomQC5PAiUG-9YgvHb%O4)c?coK)`r*}1pp6-u+'
    'eLnpY^1yE&TL1g&=D&Yj{{FEO&5`YEXrMHDYadCaWk*wcJEVdN)VFo4VVPW3*tGE@#+{n?^?(N*a5~3%=k$U202O<(ttOb7erkHYfqE#atk@o!'
    '0ODMc3b`51JaY=O*j<a+P6U%??X~2ql8Vc1i8ELN@hDJEM;6E!1+~0RJG`ad*4f-<l`jY?Bi_d5`6}JYQG7E_)9)YKe}C!y>&O1TzmC5yPVXnx'
    '*!dj_HjkLCwu}3MA)auXrN3O(C`#Le-s8+!J#%&<G6Vb*L*E5=<x$6W>IK_w^iGliDNI@wJjRjYi|FaV9#s=MnoT7v)%x6^mz)S6P~Kb-P+Lc9'
    'onxtoythRUP@7idHYHELzB>1uYp3O`Cpzc~jNfg=*sE$3Hus~gr|FLLm7<YXKU`IRSsZ^~)c^e4{dv)3G?wot_^4nXCu{akkw!L=ZXqks0M`Hx'
    ';tMV285c8bnaOF+gP1c*n^Ub1eKe#dz&+P^O66cgQRp)LVgD$IiRU)!p>qe@pU}?49mj-6s3v<@4y#7k+G(tri`wR_p_^qx(YP=LAM9B)&+P#f'
    'cC0kqRKGBhZuC(!Kdn{lrH^ujJw#M^7+I-%ycUhE4dN^^5{v982~RA?PC^e2jFO8H0C)~PPHrh`g9%Xgkg<rLo_}FwES5iCju`0uHB*adZ)e3j'
    '{0ClcYVdPPDs@u-4vf|*-;H6-iOjsy!^{wQm)M~QqBCc-<Pm53jF{O%IU_~jBqh7LVcAiNeV9^=)VM1CqXNWLPXexIWu>>D?rKQyb*JRV+j5as'
    'rU@#Ue2CLdzGL!$M1L7iA)zjK%q>2HSHlKJ_7Yio_2j$Bm?h^p99sgEX^ZYjCul0V*Us%=E7t02utg*3S`oKH*+(dbyZ9N)!C1mx6l7W!>rmoH'
    '{dz`2;gdN2Zxl0+Gafg)L30=82?%KUw#nylxE?Mxm$K8U6L)N?AMcOfjdnmU*HcFzFnrxMq{%G}BBC9GA=SU>Emy#FAivJR5X|%#K$Y>?_csOV'
    'Hga=YzUY2Q+GY^)hHYaCZj?Qr-W}eEj9s(~&9q+`*prP&b*9yh<D513#+%l+36tIeY^4Z>v3e0O-)NA!ls~U_QG6llKDG}JP~g}$Vp$}OHj;#w'
    '>%AyGC&@&}qk(nf+ew)vv@Hjb!!}I{)CK`Ovqo$MiLqggB%D2pje!(`b`QhNpqU4GlQPH(8k2bOIjKJBpL>hh?#H{sFZU;6s&hwl>q!=)cEwWw'
    'kmvkxx&GkBZuZqCaBZ<@*;Z}sw6+#k?rp45`)PjCF_>TSJjJ?5H{h{z9)#owg?NyxRUo`vbD63~8pX4>VxMF_e!_A!d1Mi6HED=%<=rF~Pz1>5'
    'X*^wEmR+zjxhHGNq`eAWD0`-vA*YhN1@4Fv<;Cl9x)*I}w^69QeRc5mhsOSEiidpsb(tZ6#hJr1ZWTQ-hn=E*Wo)Fsw0G;$Z^l(wD#B+e4ihk&'
    '*uNm9Z$BY<6Gp0yq=WVd%*8NbFDmfcfu{^~C6WZ@d{YvE;WQcEQd(p>$-fA5;A7jZ<g7==Tc%_ltXt!OhevctA83l@5_5N88#mb@Mmf5u$Bufs'
    'jFqXx`ycJTu2o+ls?8*qHpLA=<wFn;CO$@1i>e##nQ-Dkn3;si>B$cnTU};+MGHo3hd2@5s4QT!xTtC4n4{m+;>_i1wD)qek4c~kV1br$L6oET'
    'h@3KNuec%wdkZ(w{n--DxoicHwwc8k5lx*!tZggLP(b1Id8wGzonpTBkqe6@is%;~+^R8V%_^`lB`YRR9+(^F$weXOvEA5KY3G&rX$Ns4Tc}{n'
    'xmUNzQqCh|&vy)Fq9f2HQ7V-1JSmv%V~GLn@Wx!ee`UOaH8d2RsaJ}mc`Xwvd)FsA%1Ffw5_N=-v1eK!U1(18c7p0ROsBEST#9~Cf#5*C@t(m@'
    '#N=pT=OgJagczVtjCw=0<xv)^gp$z@rASXX1p=GXQeM)tbN1J@7viw(*)fB7&Ad?RakEVCNn8|NRT&r13Sh5MI2F~V$yv$RCHK)0Z%;bKC05Dw'
    'JetapBsSNW$=GYu>@WVWstBeDcxBWwCn#Q<DNx&eE>Wg2`zo0nCF2F2Q1FQ9->n!gTL{ee(dO(;;se$*^3IBPK9s?%;UKLKo5u>Z#HVd0_}!`5'
    'McO!ZB_^~a&=_)E&aP9Qv@U6NW!MY3K^l;y$@?&g)Rf?!ucd8QC>ETXC|+~CbSBEDd1x&ffO=f(r50n8;Y*Xbu+W=YvY7TL#CD)I9u!uraZkzo'
    'ggeGPXpZ#!f><k?2*uW#;CyA46h3Jh==7GVB`DcGt!Z1vn@_uTt}as-d2tL=6wJPu=;;P|YWv82dDv@qeJt5NaokQ^yEGfptK>;*R2omRQxm2n'
    ')*R$0?;`s~UTH=kQ`QNbF-Jl@PeI}x)mnCDw&Y*9=!thSoIvJxaa4tNGJk(3R2E>?4j%H#aCux+6^BScl3r0bED}%tnKs!o*6J$P_>aT>46|zz'
    'O4;$>1HKE@Hp)}x>cjz`$a=lxvtSqTae79BS)GYhNRBJ@PI73Y1aw16)G0Q&ZLj-Fd|GVvhL3c?BWcy}H5x#=W2VDv@Mg2gC^fN#RhmY}ceO+w'
    'JbaIRf-9gc0kxx0t?K5wwsdH9OzX0RELvPiT+QHhvT!uOtvXT2c+fz}yry9*zoZ6ft)|_gZ@tMd-d*v(2tLRjDcF2ALFUV`{#I3ts3aw26)F-t'
    'vk*H6R4tY?i`&0N7MaHWtFGv*dNn0)w?a9iB35=r@~BMaJm-R~aJ2I{Pi4dWV*B}e??#|Bp2<iKm-0hpfmm3#b%?|TCz^~D?{5y|1gBXeIhuko'
    '$ha~_+Hsbb(1z%z-|>tL4_+;%nUfy#!Q_wqnL#FyEKEHX1j#AdU7TL82s&i=F+N=^bqPFQ?MxKsiph;!egD;x`Rr21b`799z!&BQJKyoNh>{;3'
    '0q415J3)HSGBdskrhIzxh+{%rFkYI*K;*S$AeypA{1##wDYdP|u{JQ)$BX8O<o?bh!dNarj%*wK8fvT|-#0NP4g$N^4Z=T)QS*ze6SsBV1y#x@'
    'H70tZM6@maW%C<*Al5nh7mlZXzk>}dhIkq0SqEev##z@C^dd8NQO+XN%z#5ZPXy8wFc?{E<#-wWON)7~ADhxap=t9C7htL0P>7E85g}6s;N9du'
    '?5!(GA?1o`kPe|9b_~qiZl~s}+wceEb{r-Gyre))`O;rN0dii$Y+Nxd#Tjtyp}r}o-%O8_gV#Of-vWCw>xp(tLwpI_X9P?iMtII{jco=ixL7)U'
    'pb4vrG$tNynA&0LbyUUedcKvM`Lk`;bzqYJ5Noj=gG0*$FEqRm-DTpSw0fqJ9Jki-WZt++b#KKzGOrvEv`&_v5~2?h$rsAyIq%^6HNw>EjORg^'
    'h0aJiRxhUuklUm#BQC&dQ|GvT!+L)q80RdG1E9=cS)5BnNPQLuYCn@@k_LHlBb2kf9*!VXkU~QHGk$?Vr_!Q0KYn14l|*>XBj3=<#4U^cW2SMO'
    'onbq1>IPt>SDYp^-5czmNNpui>rZpMNe;4*AVk9mLP3*(iH_LC(hB>c?Ls|8_$e;gL~QM@%QN@ym8haE81$;z{oYFyzZQR2Td|{58y5`Er_47o'
    'Lbu;?oHarX9)_~Ly2dT=7B6o7T~<$WR}&Sm$1#uBTMLOq(Mg=ASLn}8vC1d;mYjme9VdEuCj1{T**?4'
)), np.uint8).reshape(2, 96, 96, 3)

if __name__ == "__main__":
    main()
