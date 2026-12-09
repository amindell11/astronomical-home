"""Bake all 13 source scenes and render the re-imported FBX proof in Blender 5.1.

blender -b --factory-startup --python-exit-code 1 -P export_bastion_wrecks_fleet_unity.py
Use -- --packages PATH to supply Python 3.13 site-packages containing Pillow.
"""
import argparse
from collections import defaultdict
import json
import math
import os
from pathlib import Path
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parent
REPO = OUT.parents[3]
SOLID = REPO / "src" / "Asteroids3D" / "Assets" / "Visuals" / "Environment" / "Scenery" / "Bastion" / "WrecksAndFleet"
MODELS = OUT / "source"
SIDE = 4096
PAINT = "Bastion WrecksFleet Paint"
PREFIX = "Bastion_WrecksFleet_"
AMBER = (254, 172, 57)
PROOF_SUN = (0.52, -0.48, 1)
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype="f")
# Atlas rectangles use Blender's bottom-left origin.
SOURCES = (
    ("05c-bent-veil-hull-plate", "Bent Veil Hull Plate", (0, 1408, 1152, 960)),
    ("14-broken-box-girder-hulk", "Broken Box Girder Hulk", (0, 0, 1408, 1408)),
    ("15a-crescent-wreck", "Crescent Wreck", (1408, 0, 1536, 1408)),
    ("15b-spear-wreck", "Spear Wreck", (1152, 1408, 1344, 960)),
    ("16-broken-hull-trail", "Broken Hull Trail", (2944, 0, 1152, 1408)),
    ("02a-shoal-supply-freighter", "Shoal Supply Freighter", (2496, 1408, 1600, 960)),
    ("02b-bastion-exchange-shuttle", "Bastion Exchange Shuttle", (0, 2368, 1664, 1024)),
    ("02c-transfer-sleeve", "Transfer Sleeve", (1664, 2368, 1024, 1024)),
    ("03b-ingot-lighter", "Ingot Lighter", (2688, 2368, 1408, 1024)),
    ("03c-clan-flight-escort", "Clan Flight Escort", (0, 3392, 960, 704)),
    ("05b-jaw-tug", "Jaw Tug", (960, 3392, 1088, 704)),
    ("05d-work-skiff", "Work Skiff", (2048, 3392, 896, 704)),
    ("13b-fringe-transport", "Fringe Transport", (2944, 3392, 1152, 704)),
)
arg = argparse.ArgumentParser()
arg.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
arg.add_argument("--proof-only", action="store_true")
options = arg.parse_args(sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else [])
sys.path.append(str(options.packages))
dlls = options.packages.parents[1] / "Library/bin"
if os.name == "nt" and dlls.exists():
    dll_handle = os.add_dll_directory(str(dlls))
from PIL import Image, ImageDraw, ImageFont, PngImagePlugin

def array(elements, prop, dimensions, dtype="f"):
    data = np.empty(len(elements) * dimensions, dtype)
    elements.foreach_get(prop, data)
    return data.reshape(-1, dimensions)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)


def mesh(name, vertices, faces):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(vertices))
    me.vertices.foreach_set("co", np.ascontiguousarray(vertices, dtype="f").ravel())
    me.loops.add(faces.size)
    me.loops.foreach_set("vertex_index", np.ascontiguousarray(faces, dtype="i").ravel())
    me.polygons.add(len(faces))
    me.polygons.foreach_set("loop_start", np.arange(0, faces.size, faces.shape[1], dtype="i"))
    me.update(calc_edges=True)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def uv_layer(me, name, uv):
    layer = me.uv_layers.new(name=name, do_init=False)
    layer.data.foreach_set("uv", np.ascontiguousarray(uv, dtype="f").ravel())
    return layer


def vector_attr(me, name, values):
    attr = me.attributes.new(name, "FLOAT_VECTOR", "POINT")
    attr.data.foreach_set("vector", np.ascontiguousarray(values, dtype="f").ravel())


def crop_ink_edges(tris, normals, materials):
    # Reject tessellation diagonals and smooth arcs; pair both sides of actual creases.
    edges = np.sort(tris[:, [[1, 2], [2, 0], [0, 1]]], axis=2).reshape(-1, 2)
    ids, counts = np.unique(edges, axis=0, return_inverse=True, return_counts=True)[1:]
    ids = ids.ravel()
    flat = np.argsort(ids, kind="stable")
    left, right = flat[:-1], flat[1:]
    paired = ids[left] == ids[right]
    left, right = left[paired], right[paired]
    a, b = left // 3, right // 3
    active = ((normals[a] * normals[b]).sum(1) < math.cos(math.radians(38))) | (
        materials[a] != materials[b]
    )
    weights = counts[ids] == 1
    weights[left[active]] = weights[right[active]] = True
    return weights.reshape(-1, 3)


def gather(trail=False):
    deps = bpy.context.evaluated_depsgraph_get()
    buffers = defaultdict(list)
    mats = []
    vertex_offset = 0
    reference_matrices = {}
    for o in sorted(bpy.context.scene.objects, key=lambda ob: ob.name):
        if o.type not in {"MESH", "CURVE"} or o.hide_render:
            continue
        ev = o.evaluated_get(deps)
        me = ev.to_mesh()
        try:
            if not me.polygons:
                continue
            me.calc_loop_triangles()
            local = array(me.vertices, "co", 3)
            matrix = np.array(ev.matrix_world, dtype="f")
            world = local @ matrix[:3, :3].T + matrix[:3, 3]
            t = array(me.loop_triangles, "vertices", 3, "i")
            loops = array(me.loop_triangles, "loops", 3, "i")
            face_slots = array(me.loop_triangles, "material_index", 1, "i").ravel()
            mi = np.empty_like(face_slots)
            for slot in np.unique(face_slots):
                material = ev.material_slots[int(slot)].material.original
                if material not in mats:
                    mats.append(material)
                mi[face_slots == slot] = mats.index(material)
            if np.linalg.det(matrix[:3, :3]) < 0:
                t, loops = t[:, ::-1], loops[:, ::-1]
            points = world[t]
            area = np.cross(points[:, 1] - points[:, 0], points[:, 2] - points[:, 0])
            keep = np.linalg.norm(area, axis=1) > 1e-9
            _, first = np.unique(np.sort(t, axis=1), axis=0, return_index=True)
            idx = np.sort(first[keep[first]])
            t, loops, mi, normal = t[idx], loops[idx], mi[idx], unit(area[idx])
            cn = array(me.corner_normals, "vector", 3)[loops] if len(me.corner_normals) else None
            wn = (
                unit(cn @ np.linalg.inv(matrix[:3, :3]))
                if cn is not None
                else np.repeat(normal[:, None], 3, axis=1)
            )
            uv = (
                array(me.uv_layers.active.data, "uv", 2)[loops]
                if me.uv_layers.active
                else np.zeros((*t.shape, 2))
            )
            livery = array(me.uv_layers["Livery"].data, "uv", 2)[loops] if trail else uv
            obj_coords = local[t].copy()
            hero = np.zeros(len(t), bool)
            for index in np.unique(mi):
                m = mats[index]
                references = {n.object for n in m.node_tree.nodes if n.type == "TEX_COORD"
                              and n.object and n.outputs["Object"].is_linked}
                if references:
                    [reference] = references
                    if reference not in reference_matrices:
                        reference_matrices[reference] = np.array(reference.matrix_world.inverted())
                    inv = reference_matrices[reference]
                    mask = mi == index
                    obj_coords[mask] = world[t[mask]] @ inv[:3, :3].T + inv[:3, 3]
                if m.name == "Port shoulder | Official Bastion insignia":
                    hero[mi == index] = True
            loc = np.array(me.texspace_location)
            size = np.array(me.texspace_size)
            gen = 0.5 + (local - loc) / (2 * np.maximum(size, 1e-8))
            buffers["vertex_id"].append(t + vertex_offset)
            vertex_offset += len(local)
            edges = crop_ink_edges(t, normal, mi)
            for key, data in (
                ("world", world[t]),
                ("local", local[t]),
                ("gen", gen[t]),
                ("uv", uv),
                ("mat", mi),
                ("edges", edges),
                ("normal", wn),
                ("hero", hero),
                ("object", obj_coords),
                ("livery", livery),
                ("fragment", np.full(len(t), ord(o.parent.name.split("_")[1])-64 if trail else 0)),
            ):
                buffers[key].append(data)
        finally:
            ev.to_mesh_clear()
    return {key: np.concatenate(v) for key, v in buffers.items()}, mats


def unlit_source(mat):
    tree = mat.node_tree
    bs = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    socket = bs.inputs["Base Color"]
    emission = tree.nodes.new("ShaderNodeEmission")
    if socket.is_linked:
        tree.links.new(socket.links[0].from_socket, emission.inputs[0])
    else:
        emission.inputs[0].default_value = socket.default_value
    target = next(n for n in tree.nodes if n.type == "OUTPUT_MATERIAL" and n.is_active_output)
    tree.links.new(emission.outputs[0], target.inputs["Surface"])
    # Individual objects keep their authored Generated, Object and UV coordinates after joining.
    for link in list(tree.links):
        if link.from_node.type == "UVMAP":
            attr = tree.nodes.new("ShaderNodeAttribute")
            attr.attribute_name = {"Livery": "SourceLivery", "DrawnPaint": "SourceUV"}[link.from_node.uv_map]
            tree.links.new(attr.outputs["Vector"], link.to_socket)
            continue
        if link.from_node.type != "TEX_COORD":
            continue
        key = link.from_socket.name
        if key in ("Generated", "Object", "UV"):
            attr = tree.nodes.new("ShaderNodeAttribute")
            attr.attribute_name = {
                "Generated": "SourceGenerated",
                "Object": "SourceObject",
                "UV": "SourceUV",
            }[key]
            tree.links.new(attr.outputs["Vector"], link.to_socket)



def rect_pack(extents, resolution, hero):
    width, height = resolution

    # Shelves descend by height; a pixel on either side keeps bilinear taps inside the chart.
    def attempt(density):
        size = np.maximum(1, np.ceil(extents * density * hero[:, None])).astype("i") + 4
        order = np.lexsort((-size[:, 0], -size[:, 1]))
        if size.max(0)[0] > width:
            return None
        xy = np.zeros_like(size)
        x = y = row = 0
        for i in order:
            w, h = size[i]
            if x + w > width:
                x, y, row = 0, y + row, 0
            if y + h > height:
                return None
            xy[i] = (x, y)
            x += w
            row = max(row, h)
        return xy, size

    low, high = 0, 200
    best = attempt(low)
    assert best is not None, "Chart gutters exceed atlas region"
    for _ in range(14):
        mid = (low + high) * 0.5
        trial = attempt(mid)
        if trial is None:
            high = mid
        else:
            low, best = mid, trial
    print("Atlas density", round(low, 2), "px/unit", flush=True)
    return best


def diffuse_bake(vertices, faces, paint_uv, coords, material_ids, mats, resolution):
    source = mesh("Pigment bake", vertices, faces)
    me = source.data
    for mat in mats:
        me.materials.append(mat)
    me.polygons.foreach_set("material_index", np.ascontiguousarray(material_ids, dtype="i"))
    uv_layer(me, "PaintUV", paint_uv)
    for key, values in coords.items():
        vector_attr(me, key, values)
    target = bpy.data.images.new("Unlit pigment", *resolution, alpha=False, float_buffer=False)
    target.generated_color = (0.095, 0.10, 0.12, 1)
    for mat in mats:
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = target
        mat.node_tree.nodes.active = node
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    bpy.ops.object.select_all(action="DESELECT")
    source.select_set(True)
    bpy.context.view_layer.objects.active = source
    bpy.ops.object.bake(type="EMIT", margin=0, use_clear=False, use_selected_to_active=False)
    # Cycles has already encoded the byte target as sRGB.
    raw = np.empty(resolution[0] * resolution[1] * 4, "f")
    target.pixels.foreach_get(raw)
    raw = np.clip(raw.reshape(resolution[1], resolution[0], 4)[..., :3], 0, 1)
    return np.uint8(np.rint(255 * raw))


def triangulated_quads(values):
    return values[:, [0, 1, 2, 0, 2, 3]].reshape(-1, 3, values.shape[-1])


def atlas(data, mats, region, sleeve):
    x0, y0, width, height = region
    world = data["world"]
    # Parameterize each triangle in its own plane, with its longest side horizontal.
    lengths = np.linalg.norm(np.roll(world, -1, axis=1) - world, axis=2)
    order = (np.argmax(lengths, axis=1)[:, None] + np.arange(3)) % 3
    rows = np.arange(len(world))[:, None]
    for key in ("world", "local", "gen", "uv", "normal", "edges", "vertex_id", "object", "livery"):
        data[key] = data[key][rows, order]
    world = data["world"]
    a, b, c = world.transpose(1, 0, 2)
    base = np.linalg.norm(b - a, axis=1)
    along = np.sum((c - a) * unit(b - a), axis=1)
    altitude = np.linalg.norm(c - a - along[:, None] * unit(b - a), axis=1)
    extents = np.stack((base, altitude), axis=1)
    xy, size = rect_pack(extents, (width, height), np.where(data["hero"], 13.0, 1.0))
    n = len(world)
    inner = size - 4
    norm_uv = np.zeros((n, 3, 2))
    norm_uv[:, 1, 0] = norm_uv[:, 2, 1] = 1
    norm_uv[:, 2, 0] = along / base
    pix = xy[:, None] + 2 + norm_uv * inner[:, None]
    all_uv = pix
    # Bake full padded rectangles, including slivers smaller than a pixel on the actual mesh.
    corners = np.array([[0, 0], [1, 0], [1, 1], [0, 1]])
    rect = xy[:, None] + size[:, None] * corners
    rel = (rect - xy[:, None] - 2) / inner[:, None]
    wc = rel[..., 1]
    wb = rel[..., 0] - wc * norm_uv[:, 2:3, 0]
    bary = np.stack((1 - wb - wc, wb, wc), axis=2)

    def project(key):
        return np.einsum("nij,njk->nik", bary, data[key]).astype("f")

    # Bake in source-local space so Cycles BOX uses the original local surface normal.
    verts = project("local")
    attributes = {
        "SourceObject": project("object"),
        "SourceLivery": np.pad(project("livery"), ((0, 0), (0, 0), (0, 1))),
        "SourceGenerated": project("gen"),
        "SourceUV": np.pad(project("uv"), ((0, 0), (0, 0), (0, 1))),
    }
    ids = data["mat"]
    tri_uv = triangulated_quads(rect)
    tri_vert = triangulated_quads(verts)
    coords = {k: triangulated_quads(v) for k, v in attributes.items()}
    ids = np.repeat(ids, 2)
    glow = np.array([sleeve and m.name == "Amber lens" for m in mats])
    assert bool(glow.any()) == sleeve
    for m in mats:
        unlit_source(m)
    # Remove studio geometry before evaluating the pigment-only bake.
    for ob in list(bpy.context.scene.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    count = tri_vert.size // 3
    base_map = diffuse_bake(
        tri_vert.reshape(-1, 3),
        np.arange(count, dtype="i").reshape(-1, 3),
        tri_uv / (width, height),
        {k: v.reshape(-1, 3) for k, v in coords.items()},
        ids,
        mats,
        (width, height),
    )
    ink = np.zeros((height, width), dtype="uint8")
    emission = np.zeros((height, width, 3), dtype="uint8")
    # Pixel coverage of genuine mesh edges; never ink a tessellation diagonal.
    real_edges = data["edges"]
    pixel_tris = pix - xy[:, None]
    illuminated = glow[data["mat"]]
    physical = world
    double_area = np.linalg.norm(
        np.cross(physical[:, 1] - physical[:, 0], physical[:, 2] - physical[:, 0]), axis=1
    )
    world_altitude = double_area[:, None] / np.maximum(
        np.linalg.norm(physical[:, [2, 0, 1]] - physical[:, [1, 2, 0]], axis=2), 1e-12
    )
    for dims in np.unique(size, axis=0):
        w, h = dims
        group = np.flatnonzero((size == dims).all(axis=1))
        gy, gx = np.mgrid[:h, :w]
        samples = np.stack((gx + 0.5, gy + 0.5), axis=-1)
        for start in range(0, len(group), max(1, 200000 // (w * h))):
            ix = group[start : start + max(1, 200000 // (w * h))]
            line = np.zeros((len(ix), h, w), dtype="f")
            for j in range(3):
                p = pixel_tris[ix, (j + 1) % 3]
                v = pixel_tris[ix, (j + 2) % 3] - p
                tangent = unit(v)
                inward = np.stack((-tangent[:, 1], tangent[:, 0]), axis=1)
                distance = np.einsum("nhwi,ni->nhw", samples[None] - p[:, None, None], inward)
                alt = ((pixel_tris[ix, j] - p) * inward).sum(1)
                stroke = np.minimum(0.13 * alt, 0.055 * alt / world_altitude[ix, j])
                distance = np.maximum(distance, 0)
                coverage = np.clip(stroke[:, None, None] + 0.5 - distance, 0, 1) - np.clip(
                    0.5 - distance, 0, 1
                )
                line = np.maximum(line, coverage * real_edges[ix, j, None, None])
            px = xy[ix, 0, None, None] + gx
            py = xy[ix, 1, None, None] + gy
            ink[py, px] = np.rint(153 * line * (~illuminated[ix])[:, None, None]).astype("uint8")
            emission[py, px] = illuminated[ix, None, None, None] * np.asarray(AMBER, dtype="uint8")
    centers = np.floor(all_uv.mean(axis=1)).astype(int)
    samples = base_map[centers[:, 1], centers[:, 0]]
    assert samples.max(axis=1).min() > 0
    assert np.array_equal(
        emission[centers[:, 1], centers[:, 0]], glow[data["mat"]][:, None] * AMBER
    )
    for index, m in enumerate(mats):
        socket = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs[
            "Base Color"
        ]
        if not socket.is_linked:
            lin = np.array(socket.default_value[:3])
            expected = np.rint(
                255 * np.where(lin < 0.0031308, 12.92 * lin, 1.055 * lin ** (1 / 2.4) - 0.055)
            )
            assert np.max(abs(samples[data["mat"] == index].astype(float) - expected)) <= 2, m.name
    return base_map, ink, emission, (all_uv + (x0, y0)) / SIDE


def export_model(name, data, uv):
    _, indices, inverse = np.unique(data["vertex_id"], return_index=True, return_inverse=True)
    vertices = data["world"].reshape(-1, 3)[indices]
    obj = mesh(name, vertices @ AXES.T, inverse.reshape(-1, 3))
    uv_layer(obj.data, "PaintUV", uv)
    normals = (data["normal"].reshape(-1, 3) @ AXES.T).astype("f")
    obj.data.normals_split_custom_set(normals.tolist())
    obj.data.materials.append(bpy.data.materials.get(PAINT) or bpy.data.materials.new(PAINT))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(SOLID / (name + ".fbx")),
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="OFF",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        use_mesh_modifiers=False,
    )
    return vertices


def proof_material():
    m = bpy.data.materials.new("DrawnPaint atlas verification")
    m.use_nodes = True
    tree = m.node_tree
    bs = tree.nodes.get("Principled BSDF")
    nodes, link = tree.nodes, tree.links.new
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "PaintUV"
    textures = []
    for name in ("Base", "Ink", "Emission"):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(SOLID / f"{PREFIX}{name}.png"))
        tex.image.colorspace_settings.name = "Non-Color" if name == "Ink" else "sRGB"
        link(uv.outputs[0], tex.inputs[0])
        textures.append(tex.outputs[0])
    # Reproduce DrawnCelPlane for the proof sun; Cycles supplies visibility and cast shadows.
    normal = nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
    facing = nodes.new("ShaderNodeVectorMath")
    facing.operation = "DOT_PRODUCT"
    link(normal, facing.inputs[0])
    facing.inputs[1].default_value = Vector(PROOF_SUN).normalized()
    plane = nodes.new("ShaderNodeMapRange")
    plane.interpolation_type = "SMOOTHSTEP"
    plane.inputs["From Min"].default_value = 0.35 - 0.18
    plane.inputs["From Max"].default_value = 0.35 + 0.18
    link(facing.outputs["Value"], plane.inputs["Value"])
    tint = nodes.new("ShaderNodeMixRGB")
    link(plane.outputs["Result"], tint.inputs[0])
    tint.inputs[1].default_value = (0.62, 0.68, 0.80, 1)
    tint.inputs[2].default_value = (1, 1, 1, 1)
    pigment = nodes.new("ShaderNodeMixRGB")
    pigment.blend_type = "MULTIPLY"
    pigment.inputs[0].default_value = 1
    link(textures[0], pigment.inputs[1])
    link(tint.outputs[0], pigment.inputs[2])
    mix = nodes.new("ShaderNodeMixRGB")
    link(textures[1], mix.inputs[0])
    link(pigment.outputs[0], mix.inputs[1])
    mix.inputs[2].default_value = (0.012, 0.015, 0.020, 1)
    link(mix.outputs[0], bs.inputs["Base Color"])
    link(textures[2], bs.inputs["Emission Color"])
    bs.inputs["Emission Strength"].default_value = 1
    bs.inputs["Roughness"].default_value = 0.93
    bs.inputs["Specular IOR Level"].default_value = 0.07
    return m


def wreck_palette(base):
    # Preserve the painted grain and neutral steel while retinting armor and stripe pigment.
    rgb = base.astype("float32")
    red, green, blue = rgb.transpose(2, 0, 1)
    violet = np.maximum(blue - green, 0)
    bone = np.maximum(red - blue, 0)
    rgb += violet[..., None] * np.array((-.70, .39, -.43), dtype="f")
    rgb += bone[..., None] * np.array((.19, -.20, -.79), dtype="f")
    return np.rint(np.clip(rgb, 0, 255)).astype("uint8")


def build():
    SOLID.mkdir(exist_ok=True)
    maps = [np.empty((SIDE, SIDE, 3), "uint8"), np.empty((SIDE, SIDE), "uint8"),
            np.empty((SIDE, SIDE, 3), "uint8")]
    occupied = np.zeros((SIDE, SIDE), bool)
    rows, expected = [], {}
    for stem, name, region in SOURCES:
        bpy.ops.wm.open_mainfile(filepath=str(MODELS / (stem + ".blend")), load_ui=False)
        trail = stem.startswith("16-")
        data, mats = gather(trail)
        assert bool(data["hero"].any()) == stem.startswith("02b-")
        base, ink, emission, uv = atlas(data, mats, region, stem.startswith("02c-"))
        if stem.split('-')[0] in {'05c', '14', '15a', '15b', '16'}:
            base = wreck_palette(base)
        x, y, w, h = region
        rect = np.s_[y:y+h, x:x+w]
        assert not occupied[rect].any() and base.max(axis=2).min() > 0, name
        occupied[rect] = True
        for dst, tile in zip(maps, (base, ink, emission)):
            dst[rect] = tile
        pieces = [(name, slice(None))]
        if trail:
            assert np.array_equal(np.unique(data["fragment"]), np.arange(1, 7))
            pieces += [(f"Broken Hull Fragment {i:02d}", data["fragment"] == i) for i in range(1, 7)]
        for model, indices in pieces:
            world = data["world"][indices]
            a, b = world.min(axis=(0, 1)), world.max(axis=(0, 1))
            center = (a+b) * 0.5
            modular = model != name
            if not modular:
                assert np.max(np.abs(center)) < 1e-5, (model, center)
                center = np.zeros(3)
            selected = {"world": world-center, "normal": data["normal"][indices],
                        "vertex_id": data["vertex_id"][indices]}
            paint_uv = uv[indices].astype("f")
            export_model(model, selected, paint_uv)
            expected[model] = (selected["world"].astype("f"), paint_uv)
            row = dict(filename=model+".fbx", source=stem+".blend",
                       dimensions_unity_xyz=[round(float(v), 6) for v in b-a],
                       triangles=len(paint_uv))
            if modular:
                row["assembled_position_unity_xyz"] = [float(v) for v in center * (1, 1, -1)]
            rows.append(row)
            print("Exported", row, flush=True)
    assert occupied.all() and len(rows) == 19
    for channel, values in zip(("Base", "Ink", "Emission"), maps):
        metadata = PngImagePlugin.PngInfo()
        if channel == "Ink":
            metadata.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            metadata.add(b"sRGB", bytes([0]))
        Image.fromarray(values[::-1]).save(SOLID / f"{PREFIX}{channel}.png", pnginfo=metadata)
    manifest = {"axes": "Unity +X right, +Y up in the flight plane, -Z toward camera",
                "units": "1 source unit = 1 Unity unit", "material": PAINT, "uv_layer": "PaintUV",
                "mated_positions_unity_xyz": {"Shoal Supply Freighter": [-2.81, 0, 0],
                                              "Transfer Sleeve": [0, 0, 0],
                                              "Bastion Exchange Shuttle": [2.61, 0, 0]},
                "assets": rows}
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")
    return expected



def compare_corners(name, first, second):
    def by_uv(corners):
        xyz, uv = (a.reshape(-1, a.shape[-1]) for a in corners)
        order = np.lexsort((uv[:, 1], uv[:, 0]))
        return xyz[order], uv[order]
    p, u = by_uv(first)
    q, v = by_uv(second)
    assert np.array_equal(u, v), (name, "PaintUV changed")
    error = float(np.abs(p-q).max())
    assert error < 1e-4, (name, error)


def proof(expected=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    mat = proof_material()
    manifest = json.loads((OUT / "manifest.json").read_text())
    objects, clouds, corners = {}, {}, {}
    for row in manifest["assets"]:
        name = Path(row["filename"]).stem
        bpy.ops.import_scene.fbx(filepath=str(SOLID / row["filename"]), use_image_search=False)
        [ob] = list(bpy.context.selected_objects)
        assert ob.type == "MESH" and not ob.animation_data and not ob.modifiers
        me = ob.data
        assert me.uv_layers.keys() == ["PaintUV"] and len(me.materials) == 1
        assert me.materials[0].name.split(".")[0] == PAINT
        assert len(me.polygons) == row["triangles"] and all(len(p.vertices)==3 for p in me.polygons)
        uv = array(me.uv_layers.active.data, "uv", 2).reshape(-1, 3, 2)
        assert np.isfinite(uv).all() and uv.min() >= 0 and uv.max() <= 1
        ob.matrix_world = Matrix(AXES.tolist()).to_4x4() @ ob.matrix_world
        matrix = np.array(ob.matrix_world)
        p = array(me.vertices, "co", 3) @ matrix[:3, :3].T + matrix[:3, 3]
        assert np.allclose(np.ptp(p, axis=0), row["dimensions_unity_xyz"], atol=1e-5)
        assert np.abs(p.max(0)+p.min(0)).max() < 1e-5 and np.abs(matrix[:3, 3]).max() < 1e-6
        ix = array(me.loops, "vertex_index", 1, "i").reshape(-1, 3)
        corners[name] = p[ix], uv
        if expected is not None:
            compare_corners(name, corners[name], expected[name])
        objects[name], clouds[name] = ob, p
        me.materials[0] = mat
    xyz, uvs = [], []
    for row in manifest["assets"]:
        if "assembled_position_unity_xyz" in row:
            name = Path(row["filename"]).stem
            p, u = corners[name]
            xyz.append(p + np.array(row["assembled_position_unity_xyz"]) * (1, 1, -1))
            uvs.append(u)
    compare_corners("Trail reassembly", (np.concatenate(xyz), np.concatenate(uvs)), corners["Broken Hull Trail"])
    mated = manifest["mated_positions_unity_xyz"]
    trees = {}
    for name, shift in mated.items():
        points = clouds[name] + shift
        ix = array(objects[name].data.loops, "vertex_index", 1, "i").reshape(-1, 3)
        trees[name] = BVHTree.FromPolygons(points, ix, all_triangles=True)
    sleeve = trees["Transfer Sleeve"]
    for name, sign in (("Shoal Supply Freighter", 1), ("Bastion Exchange Shuttle", -1)):
        assert not trees[name].overlap(sleeve), name
        face_x = mated[name][0] + sign * (clouds[name][:, 0] * sign).max()
        for i in range(32):
            angle = (i*2+1)*math.pi/64
            hit = trees[name].ray_cast((face_x-sign*0.053, 0, 0), (0, math.cos(angle), math.sin(angle)))
            assert hit[3] is not None and abs(hit[3]-0.47) < 1e-5, (name, hit)
    print("All 19 reimports, fragment UV correspondence and mated socket checks passed.", flush=True)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    pref = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            pref.compute_device_type = backend
            pref.refresh_devices()
            gpus = [d for d in pref.devices if d.type == backend]
            if gpus:
                for d in pref.devices:
                    d.use = d.type == backend
                scene.cycles.device = "GPU"
                break
        except TypeError:
            continue
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.use_nodes = True
    env = scene.world.node_tree.nodes.get("Background")
    env.inputs[0].default_value = (0.76, 0.83, 1, 1)
    env.inputs[1].default_value = 0.64
    bpy.ops.object.light_add(type="SUN")
    sun = bpy.context.object
    sun.rotation_euler = Vector(PROOF_SUN).to_track_quat("Z", "Y").to_euler()
    sun.data.energy = 2.25
    sun.data.angle = 0.08
    bpy.ops.object.camera_add()
    cam = bpy.context.object
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.clip_end = 500
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    scene.render.resolution_percentage = 100
    width, height = 720, 450
    scene.render.resolution_x, scene.render.resolution_y = width, height
    singles = [name for _, name, _ in SOURCES]
    fragments = [f"Broken Hull Fragment {i:02d}" for i in range(1, 7)]
    cards = [(n, [n]) for n in singles] + [("Mated transfer", list(mated)),
             ("Port shoulder emblem", ["Bastion Exchange Shuttle"])] + [(n, [n]) for n in fragments]
    margin, gap, card_w, card_h = 32, 16, width*2+20, height+82
    sheet = Image.new("RGB", (2*margin+3*card_w+2*gap, 100+7*(card_h+gap)), (20, 24, 32))
    draw = ImageDraw.Draw(sheet)
    fonts = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
    title = ImageFont.truetype(str(fonts / "segoeuib.ttf"), 37)
    heading = ImageFont.truetype(str(fonts / "segoeuib.ttf"), 25)
    small = ImageFont.truetype(str(fonts / "segoeui.ttf"), 21)
    draw.text((margin, 18), "Bastion   /   Wrecks and fleet", font=title, fill=(241, 227, 200))
    draw.text((margin+570, 36), "Round-trip FBX proof     •     Flight camera on left, oblique on right     •     Shared 4096 px DrawnPaint atlases",
              font=small, fill=(193, 200, 206))
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        for i, (label, visible) in enumerate(cards):
            joined = label == "Mated transfer"
            detail = label == "Port shoulder emblem"
            for name, ob in objects.items():
                ob.hide_render = name not in visible
                ob.location = Vector(mated[name]) if joined and name in visible else Vector((0, 0, 0))
            points = np.concatenate([clouds[n] + np.array(objects[n].location) for n in visible])
            if detail:
                # Crop the authored port-shoulder print without changing the imported mesh.
                center = np.array([-.831, .844, .438])
                points = np.array([center + np.array([a*.68, b*.59, c*.16])
                                   for a in (-1,1) for b in (-1,1) for c in (-1,1)])
            x = margin+(i%3)*(card_w+gap)
            y = 84+(i//3)*(card_h+gap)
            draw.rectangle((x, y, x+card_w, y+card_h), fill=(31, 37, 46))
            draw.text((x+14,y+7), label, font=heading, fill=(241, 233, 217))
            suffix = ("Both receiving bores Ø0.940 u   /   sleeve insertion 0.140 u each end" if joined
                      else "Official Bastion insignia   /   detail" if detail
                      else " × ".join(f"{v:.3f}".rstrip("0").rstrip(".") for v in np.ptp(points,axis=0))+" u")
            draw.text((x+14,y+41), suffix, font=small, fill=(177, 188, 196))
            is_ship = i in range(5,13) or joined or detail
            eye = (-1, -.55, .61) if is_ship and label != "Transfer Sleeve" else (-.34, -1, .67)
            for j, direction in enumerate(((0,0,1),eye)):
                rot = Vector(direction).to_track_quat("Z","Y") if j else Matrix.Identity(3).to_quaternion()
                cam.rotation_euler = rot.to_euler()
                basis = np.array(rot.to_matrix())
                projected = points @ basis
                mid = (projected.min(0)+projected.max(0))*.5
                cam.location = Vector(basis @ mid)+Vector(direction).normalized()*90
                extent = np.ptp(projected, axis=0)
                cam.data.ortho_scale = max(extent[0],extent[1]*width/height)*1.08
                scene.render.filepath = str(Path(tmp) / f"{i}-{j}.png")
                bpy.ops.render.render(write_still=True)
                with Image.open(scene.render.filepath) as view:
                    sheet.paste(view, (x+10+j*width, y+72), view.getchannel("A"))
    sheet.save(OUT / "bastion-wrecks-fleet-bake-qa.png")


if __name__ == "__main__":
    proof(None if options.proof_only else build())

