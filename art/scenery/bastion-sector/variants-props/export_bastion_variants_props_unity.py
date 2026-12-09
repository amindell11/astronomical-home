"""Export the packed source models and render the atlas-only FBX round trip.

Blender 5.1: blender -b --factory-startup --python-exit-code 1 -P THIS_SCRIPT
Use -- --out-dir PACK_ROOT to stage all outputs together, or --models-dir SOURCE.
For a non-bundled Pillow, pass --packages PATH_TO_SITE_PACKAGES.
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

OUT = Path(__file__).resolve().parent
REPO = OUT.parents[3]
SOLID = OUT.parents[3] / "src/Asteroids3D/Assets/Visuals/Environment/Scenery/Bastion/VariantsAndProps"
MODELS = OUT / "source"
SIDE = 4096
PAINT = "Bastion VariantsProps Paint"
PREFIX = "Bastion_VariantsProps_"
AMBER = (254, 172, 57)
PROOF_SUN = (0.52, -0.48, 1)
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype="f")
# Pixel rectangles measured from the bottom left of the atlas.
SOURCES = (
    ("03a-cantilever-lookout", "Cantilever Lookout A", (2912, 0, 1184, 880)),
    ("03a-cantilever-lookout-varB", "Cantilever Lookout B", (2912, 880, 1184, 888)),
    ("03a-cantilever-lookout-varC", "Cantilever Lookout C", (2912, 1768, 1184, 888)),
    ("13a-fringe-watch-rock-varB", "Fringe Watch Rock B", (0, 0, 1456, 1328)),
    ("13a-fringe-watch-rock-varC", "Fringe Watch Rock C", (0, 1328, 1456, 1328)),
    ("06-banner-casemate-rock-varB", "Banner Casemate Rock B", (1456, 0, 1456, 1328)),
    ("06-banner-casemate-rock-varC", "Banner Casemate Rock C", (1456, 1328, 1456, 1328)),
    ("08-ribbed-cover-slab-varB", "Ribbed Cover Slab B", (0, 2656, 1024, 704)),
    ("08-ribbed-cover-slab-varC", "Ribbed Cover Slab C", (1024, 2656, 1024, 704)),
    ("07-short-shelter-slab-varB", "Short Shelter Slab B", (2048, 2656, 1024, 704)),
    ("07-short-shelter-slab-varC", "Short Shelter Slab C", (3072, 2656, 1024, 704)),
    ("buoy-a", "Approach Buoy A", (0, 3360, 960, 736)),
    ("buoy-b", "Approach Buoy B", (960, 3360, 960, 736)),
    ("clan-standard", "Clan Standard", (1920, 3360, 976, 736)),
    ("conduit-run", "Conduit Run", (2896, 3360, 640, 736)),
    ("caltrops", "Caltrops", (3536, 3360, 560, 736)),
)
arg = argparse.ArgumentParser()
arg.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
arg.add_argument("--out-dir", type=Path, help="Stage the complete pack under this directory")
arg.add_argument("--models-dir", type=Path, default=MODELS)
options = arg.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
MODELS = options.models_dir.resolve()
if options.out_dir:
    OUT = options.out_dir.resolve()
    SOLID = OUT / "VariantsAndProps"
elif not (REPO / "src/Asteroids3D/Assets").is_dir():
    SOLID = OUT / "VariantsAndProps"
sys.path.append(str(options.packages))
dlls = options.packages.parents[1] / "Library/bin"
if os.name == "nt" and dlls.is_dir():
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


def gather():
    deps = bpy.context.evaluated_depsgraph_get()
    buffers = defaultdict(list)
    mats = []
    vertex_offset = 0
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
            local_edges = np.diff(local[t].astype(np.float64), axis=1)
            local_area = np.cross(local_edges[:, 0], local_edges[:, 1])
            keep = (np.linalg.norm(area, axis=1) > 1e-9) & (np.linalg.norm(local_area, axis=1) > 1e-14)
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
                array((me.uv_layers.get("Enamel registration") or me.uv_layers.active).data, "uv", 2)[loops]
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
                ("inlay", np.array(["inlaid Bastion arms" in mats[i].name for i in mi])),
            ):
                buffers[key].append(data)
        finally:
            ev.to_mesh_clear()
    return {key: np.concatenate(v) for key, v in buffers.items()}, mats


def paint_sockets(mat):
    tree = mat.node_tree
    out = next(n for n in tree.nodes if n.type == "OUTPUT_MATERIAL" and n.is_active_output)
    shader = out.inputs["Surface"].links[0].from_node
    if shader.type == "EMISSION":
        base = shader.inputs["Color"]
        strength = shader.inputs["Strength"].default_value
    else:
        assert shader.type == "BSDF_PRINCIPLED" and not shader.inputs["Alpha"].is_linked
        base = shader.inputs["Base Color"]
        strength = shader.inputs["Emission Strength"].default_value
        if mat.name == "Optics / slate glass":
            strength = 0
    for edge in list(tree.links):
        if edge.from_node.type == "UVMAP":
            attribute = "SourceUV"
        elif edge.from_node.type == "TEX_COORD":
            attribute = {"Generated": "SourceGenerated", "Object": "SourceObject", "UV": "SourceUV"}[edge.from_socket.name]
        else:
            continue
        attr = tree.nodes.new("ShaderNodeAttribute")
        attr.attribute_name = attribute
        tree.links.new(attr.outputs["Vector"], edge.to_socket)
    for tex in list(tree.nodes):
        if tex.type == "TEX_IMAGE" and not tex.inputs["Vector"].is_linked:
            attr = tree.nodes.new("ShaderNodeAttribute")
            attr.attribute_name = "SourceUV"
            tree.links.new(attr.outputs["Vector"], tex.inputs["Vector"])
    output = tree.nodes.new("ShaderNodeEmission")
    tree.links.new(output.outputs[0], out.inputs["Surface"])
    if base.is_linked:
        tree.links.new(base.links[0].from_socket, output.inputs["Color"])
    else:
        output.inputs["Color"].default_value = base.default_value
    return base, strength > 0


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


def atlas(data, mats, region):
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
    xy, size = rect_pack(extents, (width, height), np.where(data["inlay"], 7.0, 1.0))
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
        "SourceObject": verts,
        "SourceGenerated": project("gen"),
        "SourceUV": np.pad(project("uv"), ((0, 0), (0, 0), (0, 1))),
    }
    ids = data["mat"]
    tri_uv = triangulated_quads(rect)
    # Unit quads preserve BOX projection normals even for submicron source bevels.
    local = data["local"].astype(np.float64)
    tangent = unit(local[:, 1] - local[:, 0])
    normal = unit(np.cross(tangent, local[:, 2] - local[:, 0]))
    bitangent = np.cross(normal, tangent)
    assert np.linalg.norm(bitangent, axis=1).min() > 0.99
    bake_quads = np.stack((np.zeros_like(tangent), tangent, tangent + bitangent, bitangent), axis=1)
    tri_vert = triangulated_quads(bake_quads)
    coords = {k: triangulated_quads(v) for k, v in attributes.items()}
    ids = np.repeat(ids, 2)
    sockets = [paint_sockets(m) for m in mats]
    glow = np.array([lit for _, lit in sockets])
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
    occupied = np.zeros((height, width), dtype=bool)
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
            assert not occupied[py, px].any()
            occupied[py, px] = True
            ink[py, px] = np.rint(153 * line * (~illuminated[ix])[:, None, None]).astype("uint8")
            emission[py, px] = illuminated[ix, None, None, None] * np.asarray(AMBER, dtype="uint8")
    assert occupied.sum() == (size[:, 0] * size[:, 1]).sum()
    assert np.all(pixel_tris >= 1.999) and np.all(pixel_tris <= size[:, None] - 1.999)
    centers = np.floor(all_uv.mean(axis=1)).astype(int)
    samples = base_map[centers[:, 1], centers[:, 0]]
    assert samples.max(axis=1).min() > 0
    assert np.array_equal(
        emission[centers[:, 1], centers[:, 0]], glow[data["mat"]][:, None] * AMBER
    )
    for index, m in enumerate(mats):
        socket = sockets[index][0]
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
    vertices = vertices - (vertices.min(0) + vertices.max(0)) * 0.5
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
    SOLID.mkdir(exist_ok=True, parents=True)
    maps = [
        np.zeros((SIDE, SIDE, 3), "uint8"),
        np.zeros((SIDE, SIDE), "uint8"),
        np.zeros((SIDE, SIDE, 3), "uint8"),
    ]
    regions = np.zeros((SIDE, SIDE), dtype=bool)
    for _, name, (x, y, w, h) in SOURCES:
        assert 0 <= x < x + w <= SIDE and 0 <= y < y + h <= SIDE, name
        tile = regions[y:y + h, x:x + w]
        assert not tile.any(), f"Overlapping atlas region for {name}"
        tile[:] = True
    assert regions.all(), "Unassigned atlas pixels"
    formed, clouds = [], []
    for stem, name, region in SOURCES:
        bpy.ops.wm.open_mainfile(filepath=str(MODELS / (stem + ".blend")), load_ui=False)
        assert not bpy.data.libraries
        unpacked = [i.name for i in bpy.data.images if i.source == "FILE" and i.users and not i.packed_file]
        assert not unpacked, (stem, unpacked)
        data, mats = gather()
        base, ink, emission, uv = atlas(data, mats, region)
        x, y, w, h = region
        for image, tile in zip(maps, (base, ink, emission)):
            image[y : y + h, x : x + w] = tile
        v = export_model(name, data, uv)
        clouds.append(v)
        formed.append(dict(
            name=name, fbx=f"VariantsAndProps/{name}.fbx", source=stem + ".blend",
            dimensions_unity_xyz=[round(float(d), 5) for d in np.ptp(v, axis=0)],
            triangles=len(uv),
        ))
        print("Exported", formed[-1], flush=True)
    assert maps[0].max(axis=2).min() > 0, "Black pigment texel"
    assert maps[1].max() > 0 and maps[1].min() == 0
    for name, values in zip(("Base", "Ink", "Emission"), maps):
        metadata = PngImagePlugin.PngInfo()
        if name == "Ink":
            metadata.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            metadata.add(b"sRGB", bytes([0]))
        Image.fromarray(values[::-1]).save(SOLID / f"{PREFIX}{name}.png", pnginfo=metadata)
    (OUT / "manifest.json").write_text(json.dumps({
        "axes": "+X right, +Y up, -Z toward flight camera",
        "pivot": "bounding-box center", "material": PAINT, "assets": formed, "top_pixels_per_unit": 64,
    }, indent=2) + "\n", encoding="utf-8")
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


def proof(clouds):
    from mathutils.kdtree import KDTree

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    mat = proof_material()
    objects = []
    for (_, name, region), expected in zip(SOURCES, clouds):
        bpy.ops.import_scene.fbx(filepath=str(SOLID / (name + ".fbx")), use_image_search=False)
        [ob] = bpy.context.selected_objects
        assert ob.type == "MESH" and not ob.modifiers and not ob.animation_data
        me = ob.data
        assert me.uv_layers.keys() == ["PaintUV"] and len(me.materials) == 1
        assert me.materials[0].name.split(".")[0] == PAINT
        assert all(len(p.vertices) == 3 for p in me.polygons)
        uv = array(me.uv_layers.active.data, "uv", 2)
        assert np.isfinite(uv).all() and uv.min() >= 0 and uv.max() <= 1
        x, y, w, h = region
        assert (uv * SIDE >= (x + 1.99, y + 1.99)).all()
        assert (uv * SIDE <= (x + w - 1.99, y + h - 1.99)).all()
        assert len(me.polygons) == next(
            r["triangles"]
            for r in json.loads((OUT / "manifest.json").read_text())["assets"]
            if r["name"] == name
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
    scene.cycles.samples = 20
    scene.cycles.use_denoising = True
    pref = bpy.context.preferences.addons["cycles"].preferences
    try:
        pref.compute_device_type = "OPTIX"
    except TypeError:
        pass
    else:
        pref.refresh_devices()
        if any(d.type == "OPTIX" for d in pref.devices):
            for d in pref.devices:
                d.use = d.type == "OPTIX"
            scene.cycles.device = "GPU"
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
    tops = OUT / "tops"
    tops.mkdir(exist_ok=True)
    view_w, view_h = 500, 346
    cell_w, cell_h = 1040, 422
    plate = Image.new("RGB", (4 * cell_w + 32, math.ceil(len(SOURCES) / 4) * cell_h + 102), (23, 29, 36))
    draw = ImageDraw.Draw(plate)
    fonts = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
    def font(file, size):
        return ImageFont.truetype(str(file), size) if file.exists() else ImageFont.load_default(size=size)
    title = font(fonts / "segoeuib.ttf", 36)
    label = font(fonts / "segoeuib.ttf", 25)
    small = font(fonts / "segoeui.ttf", 20)
    draw.text((24, 14), "Bastion  /  Rock cradles and returning props", font=title, fill=(241,220,193))
    draw.text((25, 63), "FBX round trip    /    Flight view at left, oblique at right    /    Shared 4K pigment, ink and emission", font=small, fill=(176,186,198))
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        for i, (ob, points, (stem, name, _)) in enumerate(zip(objects, clouds, SOURCES)):
            for target in objects:
                target.hide_render = target != ob
            col, row = i % 4, i // 4
            x, y = 16 + col * cell_w, 96 + row * cell_h
            draw.rounded_rectangle((x,y,x+cell_w-12,y+cell_h-12), radius=9, fill=(34,42,51))
            draw.text((x+14,y+6), name, font=label, fill=(239,225,205))
            dims = " × ".join(f"{d:.2f}" for d in np.ptp(points, axis=0))
            draw.text((x+cell_w-24,y+11), dims + " u", font=small, fill=(181,193,203), anchor="ra")
            for j, eye in enumerate(((0,0,1), (0.82,-1,0.92))):
                rot = Vector(eye).to_track_quat("Z","Y") if j else Matrix.Identity(3).to_quaternion()
                basis = np.array(rot.to_matrix())
                projected = points @ basis
                center = (projected.min(0) + projected.max(0)) * 0.5
                extent = np.ptp(projected, axis=0)
                cam.rotation_euler = rot.to_euler()
                cam.location = Vector(basis @ center) + Vector(eye).normalized()*100
                if j == 0 and stem in {"buoy-a", "buoy-b", "clan-standard", "conduit-run", "caltrops"}:
                    w,h = (int(math.ceil(v*64))+8 for v in extent[:2])
                    scene.render.resolution_x, scene.render.resolution_y = w,h
                    cam.data.ortho_scale = max(w,h)/64
                    scene.render.filepath = str(tops / f"old-{stem}-3d-top.png")
                    bpy.ops.render.render(write_still=True)
                scene.render.resolution_x, scene.render.resolution_y = view_w, view_h
                cam.data.ortho_scale = max(extent[0],extent[1]*view_w/view_h)*1.09
                scene.render.filepath = str(Path(tmp)/f"{i}-{j}.png")
                bpy.ops.render.render(write_still=True)
                with Image.open(scene.render.filepath) as view:
                    plate.paste(view,(x+12+j*(view_w+7),y+49),view.getchannel("A"))
    plate.save(OUT / "bastion-variants-props-bake-qa.png")


if __name__ == "__main__":
    proof(build())

