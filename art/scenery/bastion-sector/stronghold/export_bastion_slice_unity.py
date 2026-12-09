"""Blender 5.1: blender -b --factory-startup --python-exit-code 1 -P export_bastion_slice_unity.py

Reads source/ beside this file and writes Solid, the layout JSON and a Cycles FBX proof beside this file.
Pass -- --packages PATH for Python 3.13 site-packages containing Pillow, SciPy and Shapely 2.1.
"""

import argparse
from collections import defaultdict
from io import BytesIO
import json
import math
import os
from pathlib import Path
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

OUT = Path(__file__).resolve().parent
SOLID = OUT / "Solid"
MODELS = OUT / "source"
SIDE = 4096
PAINT = "Bastion Paint"
AMBER = (254, 172, 57)
PROOF_SUN = (0.52, -0.48, 1)
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype="f")
# Atlas rectangles use Blender's bottom-left origin.
LANDMARKS = (
    ("17-fortress-home-rock", "Fortress Home Rock", (0, 0, 2560, 2048), (214, 192)),
    ("04-inhabited-hangar-face", "Inhabited Hangar Face", (0, 2048, 2560, 2048), (116, 98)),
    (
        "01-homes-and-shield-generator",
        "Homes And Shield Generator",
        (2560, 0, 1536, 1500),
        (32, 41),
    ),
    ("06-banner-casemate-rock", "Banner Casemate Rock", (2560, 1500, 1536, 2596), (238, 86)),
)
# The slice pins the Veil service-site template; the shipped Bastion prefab places services procedurally.
SITES = {
    "Start": (0, 0),
    "SW repair": (66, 12),
    "North repair": (70, 138),
    "Mod station": (27, 76),
    "Second mod station": (130, 15),
    "Armory": (175, 138),
    "Jump gate": (284, 236),
}
arg = argparse.ArgumentParser()
arg.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
options = arg.parse_args(sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else [])
sys.path.append(str(options.packages))
dlls = options.packages.parents[1] / "Library/bin"
if os.name == "nt" and dlls.exists():
    dll_handle = os.add_dll_directory(str(dlls))
from PIL import Image, ImageDraw, ImageFont, PngImagePlugin
import shapely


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


def insignia(o):
    # The opaque DrawnPaint pass needs geometry for the source print's binary alpha.
    mat = o.material_slots[0].material
    texture = next(n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE")
    rgba = np.asarray(Image.open(BytesIO(texture.packed_file.data)).convert("RGBA"))[::-1]
    assert set(np.unique(rgba[..., 3])) == {0, 255}
    h, w = rgba.shape[:2]
    boxes = []
    for y, row in enumerate(rgba[..., 3]):
        ends = np.where(np.diff(np.r_[False, row > 0, False]))[0]
        for a, b in ends.reshape(-1, 2):
            boxes.append((a, y, b, y + 1))
    shape = shapely.union_all(shapely.box(*np.asarray(boxes).T)).simplify(
        0.36, preserve_topology=True
    )
    triangles = shapely.get_parts(shapely.constrained_delaunay_triangles(shape))
    uv = np.array([np.asarray(t.exterior.coords)[:3] for t in triangles]) / (w, h)
    winding = (uv[:, 1, 0] - uv[:, 0, 0]) * (uv[:, 2, 1] - uv[:, 0, 1]) - (
        uv[:, 1, 1] - uv[:, 0, 1]
    ) * (uv[:, 2, 0] - uv[:, 0, 0])
    uv[winding < 0] = uv[winding < 0, ::-1]
    corners = np.array([o.matrix_world @ v.co for v in o.data.vertices])
    coords = (
        corners[0]
        + uv[..., :1] * (corners[1] - corners[0])
        + uv[..., 1:] * (corners[3] - corners[0])
    )
    color = np.unique(rgba[rgba[..., 3] > 0, :3], axis=0)
    assert len(color) == 1
    return coords, uv, rgba, color[0]


def gather():
    deps = bpy.context.evaluated_depsgraph_get()
    buffers = defaultdict(list)
    mats = []
    vertex_offset = 0
    print_data = None
    for o in sorted(bpy.context.scene.objects, key=lambda ob: ob.name):
        if o.type not in {"MESH", "CURVE"} or o.hide_render:
            continue
        if "official Bastion insignia" in o.name:
            print_data = insignia(o)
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
            if o.name == "Gallery 1 | deep east foundation":
                # The balcony completely covers this coplanar foundation cap.
                cap = np.all(np.abs(points[..., 2] - world[:, 2].max()) < 1e-5, axis=1)
                keep &= ~cap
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
                ("banner", np.full(len(t), "notched war cloth" in o.name)),
                ("inlay", np.full(len(t), "heraldry inlay" in o.name)),
            ):
                buffers[key].append(data)
        finally:
            ev.to_mesh_clear()
    return {key: np.concatenate(v) for key, v in buffers.items()}, mats, print_data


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
    return bs.inputs["Emission Strength"].default_value > 0


def rect_pack(extents, resolution, hero, special_size):
    width, height = resolution

    # Shelves descend by height; a pixel on either side keeps bilinear taps inside the chart.
    def attempt(density):
        size = np.maximum(1, np.ceil(extents * density * hero[:, None])).astype("i") + 4
        if special_size:
            size = np.vstack([size, special_size])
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


def atlas(data, mats, print_data, region):
    x0, y0, width, height = region
    world = data["world"]
    # Parameterize each triangle in its own plane, with its longest side horizontal.
    lengths = np.linalg.norm(np.roll(world, -1, axis=1) - world, axis=2)
    order = (np.argmax(lengths, axis=1)[:, None] + np.arange(3)) % 3
    rows = np.arange(len(world))[:, None]
    for key in ("world", "local", "gen", "uv", "normal", "edges", "vertex_id"):
        data[key] = data[key][rows, order]
    world = data["world"]
    a, b, c = world.transpose(1, 0, 2)
    base = np.linalg.norm(b - a, axis=1)
    along = np.sum((c - a) * unit(b - a), axis=1)
    altitude = np.linalg.norm(c - a - along[:, None] * unit(b - a), axis=1)
    extents = np.stack((base, altitude), axis=1)
    cloth = data["banner"]
    # The banner's existing UVs overlap front and back by design. Its hem has zero UV area.
    u = data["uv"]
    du, dv = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
    signed = du[:, 0] * dv[:, 1] - du[:, 1] * dv[:, 0]
    shared = cloth & (np.abs(signed) > 1e-9)
    standard = ~shared
    special_size = (1028, 1864) if shared.any() else (714, 581) if print_data else None
    origins, sizes = rect_pack(
        extents[standard],
        (width, height),
        np.where(data["inlay"][standard], 2.5, 1.0),
        special_size,
    )
    n = standard.sum()
    xy, size = origins[:n], sizes[:n]
    inner = size - 4
    norm_uv = np.zeros((n, 3, 2))
    norm_uv[:, 1, 0] = norm_uv[:, 2, 1] = 1
    norm_uv[:, 2, 0] = along[standard] / base[standard]
    pix = xy[:, None] + 2 + norm_uv * inner[:, None]
    all_uv = np.zeros((len(world), 3, 2))
    all_uv[standard] = pix
    # Bake full padded rectangles, including slivers smaller than a pixel on the actual mesh.
    corners = np.array([[0, 0], [1, 0], [1, 1], [0, 1]])
    rect = xy[:, None] + size[:, None] * corners
    rel = (rect - xy[:, None] - 2) / inner[:, None]
    wc = rel[..., 1]
    wb = rel[..., 0] - wc * norm_uv[:, 2:3, 0]
    bary = np.stack((1 - wb - wc, wb, wc), axis=2)

    def project(key):
        return np.einsum("nij,njk->nik", bary, data[key][standard]).astype("f")

    # Bake in source-local space so Cycles BOX uses the original local surface normal.
    verts = project("local")
    attributes = {
        "SourceObject": verts,
        "SourceGenerated": project("gen"),
        "SourceUV": np.pad(project("uv"), ((0, 0), (0, 0), (0, 1))),
    }
    ids = data["mat"][standard]
    tri_uv = triangulated_quads(rect)
    tri_vert = triangulated_quads(verts)
    coords = {k: triangulated_quads(v) for k, v in attributes.items()}
    ids = np.repeat(ids, 2)
    if shared.any():
        flag_origin, flag_size = origins[-1], sizes[-1]
        all_uv[shared] = flag_origin + 2 + data["uv"][shared] * (flag_size - 4)
        # The original top surface has positive UV winding; solidified backs reuse the same paint.
        front = shared & (signed > 0)
        assert front.any()
        tri_vert = np.concatenate([tri_vert, data["local"][front]])
        tri_uv = np.concatenate([tri_uv, all_uv[front]])
        for k, src in (("SourceObject", "local"), ("SourceGenerated", "gen"), ("SourceUV", "uv")):
            val = data[src][front]
            if src == "uv":
                val = np.pad(val, ((0, 0), (0, 0), (0, 1)))
            coords[k] = np.concatenate([coords[k], val])
        ids = np.r_[ids, data["mat"][front]]
    glow = np.array([unlit_source(m) for m in mats])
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
    if shared.any():
        from scipy.ndimage import distance_transform_edt

        x, y = flag_origin
        w, h = flag_size
        patch = base_map[y : y + h, x : x + w]
        # Extend the woven pigment across the notched UV boundary for bilinear and mip sampling.
        empty = np.all(patch == patch[0, 0], axis=2)
        nearest = distance_transform_edt(empty, return_distances=False, return_indices=True)
        patch[empty] = patch[tuple(nearest[:, empty])]
    ink = np.zeros((height, width), dtype="uint8")
    emission = np.zeros((height, width, 3), dtype="uint8")
    # Pixel coverage of genuine mesh edges; never ink a tessellation diagonal.
    real_edges = data["edges"][standard]
    pixel_tris = pix - xy[:, None]
    illuminated = glow[data["mat"][standard]]
    physical = world[standard]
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
    if print_data:
        shape, st, rgba, color = print_data
        sx, sy = origins[-1] + 2
        ph, pw = rgba.shape[:2]
        # The geometry traces the binary mask; red pigment pads its exterior for filtered sampling.
        background = (123, 46, 61)
        stamp = np.where(rgba[..., 3:] > 0, color, background)
        base_map[sy - 2 : sy + ph + 2, sx - 2 : sx + pw + 2] = np.pad(
            stamp, ((2, 2), (2, 2), (0, 0)), mode="edge"
        )
        _, mapped = np.unique(shape.reshape(-1, 3), axis=0, return_inverse=True)
        data["vertex_id"] = np.concatenate(
            [data["vertex_id"], mapped.reshape(-1, 3) + data["vertex_id"].max() + 1]
        )
        data["world"] = np.concatenate([world, shape])
        normal = unit(np.cross(shape[:, 1] - shape[:, 0], shape[:, 2] - shape[:, 0]))
        data["normal"] = np.concatenate([data["normal"], np.repeat(normal[:, None], 3, axis=1)])
        all_uv = np.concatenate([all_uv, (sx, sy) + st * (pw, ph)])
    return base_map, ink, emission, (all_uv + (x0, y0)) / SIDE


def export_model(name, data, uv):
    _, indices, inverse = np.unique(data["vertex_id"], return_index=True, return_inverse=True)
    vertices = data["world"].reshape(-1, 3)[indices]
    obj = mesh(name, vertices @ AXES.T, inverse.reshape(-1, 3))
    uv_layer(obj.data, "PaintUV", uv)
    normals = (data["normal"].reshape(-1, 3) @ AXES.T).astype("f")
    obj.data.normals_split_custom_set(normals.tolist())
    obj.data.materials.append(bpy.data.materials.new(PAINT))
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


def build():
    SOLID.mkdir(exist_ok=True)
    maps = [
        np.zeros((SIDE, SIDE, 3), "uint8"),
        np.zeros((SIDE, SIDE), "uint8"),
        np.zeros((SIDE, SIDE, 3), "uint8"),
    ]
    formed, clouds = [], []
    clear = dict.fromkeys(SITES, float("inf"))
    for stem, name, region, center in LANDMARKS:
        bpy.ops.wm.open_mainfile(filepath=str(MODELS / (stem + ".blend")), load_ui=False)
        data, mats, print_data = gather()
        base, ink, emission, uv = atlas(data, mats, print_data, region)
        x, y, w, h = region
        for image, tile in zip(maps, (base, ink, emission)):
            image[y : y + h, x : x + w] = tile
        v = export_model(name, data, uv)
        clouds.append(v)
        a, b = v.min(0), v.max(0)
        depth = math.ceil((6 + b[2]) * 1000) / 1000
        # Distance to the union of projected faces includes gaps and cantilevered details.
        tri = data["world"][..., :2] + center
        polys = shapely.polygons(tri)
        for site, p in SITES.items():
            dist = float(np.min(shapely.distance(polys, shapely.Point(*p))))
            clear[site] = min(clear[site], dist)
        formed.append(
            dict(
                id=name,
                visual=f"Solid/{name}.fbx",
                position=[*center, depth],
                triangles=len(uv),
                dimensions=np.round(b - a, 5).astype(float).tolist(),
                world_z=[round(depth - float(b[2]), 5), round(depth - float(a[2]), 5)],
            )
        )
        print("Exported", formed[-1], flush=True)
    for name, values in zip(("Base", "Ink", "Emission"), maps):
        metadata = PngImagePlugin.PngInfo()
        if name == "Ink":
            metadata.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            metadata.add(b"sRGB", bytes([0]))
        Image.fromarray(values[::-1]).save(SOLID / f"Bastion_{name}.png", pnginfo=metadata)
    assert min(clear.values()) >= 20, clear
    assert all(row["world_z"][0] >= 6 for row in formed)
    layout = dict(
        parallax_tint=[1, 1, 1, 1],
        parallax_haze=[0.30, 0.33, 0.44, 1],
        blender_to_unity="(x + offset_x, y + offset_y, -z)",
        offset_x=0,
        offset_y=0,
        start_point=SITES["Start"],
        start_heading=[0, 1],
        repair_stations=[SITES["SW repair"], SITES["North repair"]],
        mod_station=SITES["Mod station"],
        second_mod_station=SITES["Second mod station"],
        armory=SITES["Armory"],
        jump_gate=SITES["Jump gate"],
        clearance_world_units={k: round(v, 5) for k, v in clear.items()},
        formations=formed,
        tethers=[],
        small_floating_rocks=[],
        berths=[],
        parallax_layers=[],
    )
    (OUT / "bastion_sector_layout.json").write_text(
        json.dumps(layout, indent=2) + "\n", encoding="utf-8"
    )
    return clouds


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
        tex.image = bpy.data.images.load(str(SOLID / f"Bastion_{name}.png"))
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


def proof(clouds):
    from mathutils.kdtree import KDTree
    import tempfile

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    mat = proof_material()
    objects = []
    for (_, name, _, _), expected in zip(LANDMARKS, clouds):
        bpy.ops.import_scene.fbx(filepath=str(SOLID / (name + ".fbx")), use_image_search=False)
        [ob] = [o for o in bpy.context.selected_objects if o.type == "MESH"]
        me = ob.data
        assert me.uv_layers.keys() == ["PaintUV"] and len(me.materials) == 1
        assert me.materials[0].name.split(".")[0] == PAINT
        assert all(len(p.vertices) == 3 for p in me.polygons)
        uv = array(me.uv_layers.active.data, "uv", 2)
        assert np.isfinite(uv).all() and uv.min() >= 0 and uv.max() <= 1
        assert len(me.polygons) == next(
            r["triangles"]
            for r in json.loads((OUT / "bastion_sector_layout.json").read_text())["formations"]
            if r["id"] == name
        )
        ob.matrix_world = Matrix(AXES.tolist()).to_4x4() @ ob.matrix_world
        matrix = np.array(ob.matrix_world)
        recovered = array(me.vertices, "co", 3) @ matrix[:3, :3].T + matrix[:3, 3]
        tree = KDTree(len(recovered))
        for i, point in enumerate(recovered):
            tree.insert(point, i)
        tree.balance()
        error = max(tree.find(p)[2] for p in expected)
        assert error < 0.001 and len(recovered) == len(expected), (
            name,
            error,
            len(recovered),
            len(expected),
        )
        print("FBX round trip", name, "maximum position error", error, flush=True)
        me.materials[0] = mat
        objects.append(ob)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 48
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
    scene.render.resolution_x, scene.render.resolution_y = 850, 660
    plate = Image.new("RGB", (3448, 1546), (22, 28, 36))
    draw = ImageDraw.Draw(plate)
    fonts = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
    font = ImageFont.truetype(str(fonts / "segoeuib.ttf"), 34)
    sub = ImageFont.truetype(str(fonts / "segoeui.ttf"), 24)
    draw.text((28, 16), "Bastion Stronghold", font=font, fill=(242, 232, 213))
    draw.text(
        (375, 24),
        "FBX round trip   /   flight-camera and oblique views   /   independently framed",
        font=sub,
        fill=(182, 190, 196),
    )
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        for i, (ob, points, (_, name, _, _)) in enumerate(zip(objects, clouds, LANDMARKS)):
            for target in objects:
                target.hide_render = target != ob
            x, y = 20 + (i % 2) * 1710, 84 + (i // 2) * 730
            dims = np.ptp(points, axis=0)
            draw.text((x, y), name, font=font, fill=(235, 227, 211))
            draw.text(
                (x + 650, y + 7),
                " × ".join(f"{d:g}" for d in dims) + " u",
                font=sub,
                fill=(180, 188, 196),
            )
            for j, eye in enumerate(((0, 0, 1), (-0.82, -1, 0.80) if i != 3 else (0.8, 1, 0.9))):
                rot = (
                    Vector(eye).to_track_quat("Z", "Y") if j else Matrix.Identity(3).to_quaternion()
                )
                cam.rotation_euler = rot.to_euler()
                basis = np.array(rot.to_matrix())
                projected = points @ basis
                mid = (projected.min(0) + projected.max(0)) * 0.5
                cam.location = Vector(basis @ mid) + Vector(eye).normalized() * 135
                extent = np.ptp(projected, axis=0)
                cam.data.ortho_scale = max(extent[0], extent[1] * 850 / 660) * 1.06
                scene.render.filepath = str(Path(tmp) / f"{i}-{j}.png")
                bpy.ops.render.render(write_still=True)
                with Image.open(scene.render.filepath) as view:
                    plate.paste(view, (x + j * 850, y + 48), view.getchannel("A"))
    plate.save(OUT / "bastion-slice-bake-qa.png")


if __name__ == "__main__":
    proof(build())
