"""Blender 5.1 CLI: blender -b --factory-startup --python-exit-code 1 -P export_bastion_structures_unity.py

Reads source/ beside this file. Use -- --packages PATH for Python 3.13 Pillow. The proof requires OptiX.
"""

import argparse
from collections import defaultdict
import json
import math
import os
from pathlib import Path
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

OUT = Path(__file__).resolve().parent
REPO = OUT.parents[3]
STRUCTURE_DIR = REPO / "src" / "Asteroids3D" / "Assets" / "Visuals" / "Environment" / "Scenery" / "Bastion" / "Structures"
MODELS = OUT / "source"
SIDE = 4096
PAINT = "Bastion Structures Paint"
PROOF_SUN = (0.52, -0.48, 1)
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype="f")
# Atlas rectangles use Blender's bottom-left origin.
STRUCTURES = (
    ("03a-cantilever-lookout", "Cantilever Lookout", (0, 1536, 1552, 1536)),
    ("05a-furnace-intake-and-casting-rack", "Furnace Intake And Casting Rack", (1552, 1536, 1376, 1536)),
    ("07-short-shelter-slab", "Short Shelter Slab", (0, 3072, 1424, 1024)),
    ("08-ribbed-cover-slab", "Ribbed Cover Slab", (2928, 1536, 1168, 1536)),
    ("10-approach-lamp", "Approach Lamp", (3008, 3072, 1088, 1024)),
    ("11-recessed-rack", "Recessed Rack", (1424, 3072, 1584, 1024)),
    ("12-melt-rock", "Melt Rock", (0, 0, 2560, 1536)),
    ("13a-fringe-watch-rock", "Fringe Watch Rock", (2560, 0, 1536, 1536)),
)
arg = argparse.ArgumentParser()
arg.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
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
        base = light = shader.inputs["Color"]
        strength = shader.inputs["Strength"].default_value
    else:
        assert shader.type == "BSDF_PRINCIPLED" and not shader.inputs["Alpha"].is_linked
        base = shader.inputs["Base Color"]
        light = shader.inputs["Emission Color"]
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
    output = tree.nodes.new("ShaderNodeEmission")
    tree.links.new(output.outputs[0], out.inputs["Surface"])
    return base, light, strength, output


def set_bake_pass(mat, sockets, emission):
    base, light, strength, output = sockets
    color = light if emission else base
    dest = output.inputs["Color"]
    if dest.is_linked:
        mat.node_tree.links.remove(dest.links[0])
    if color.is_linked:
        mat.node_tree.links.new(color.links[0].from_socket, dest)
    else:
        dest.default_value = color.default_value
    output.inputs["Strength"].default_value = strength if emission else 1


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


def bake_maps(vertices, faces, paint_uv, coords, material_ids, mats, resolution):
    source = mesh("Pigment bake", vertices, faces)
    me = source.data
    for mat in mats:
        me.materials.append(mat)
    me.polygons.foreach_set("material_index", np.ascontiguousarray(material_ids, dtype="i"))
    uv_layer(me, "PaintUV", paint_uv)
    for key, values in coords.items():
        vector_attr(me, key, values)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    bpy.ops.object.select_all(action="DESELECT")
    source.select_set(True)
    bpy.context.view_layer.objects.active = source
    sockets = [paint_sockets(mat) for mat in mats]
    targets = [mat.node_tree.nodes.new("ShaderNodeTexImage") for mat in mats]
    passes = []
    for is_emission in (False, True):
        target = bpy.data.images.new("Warm emission" if is_emission else "Pigment", *resolution, alpha=False)
        target.generated_color = (0, 0, 0, 1) if is_emission else (0.095, 0.10, 0.12, 1)
        for mat, inputs, node in zip(mats, sockets, targets):
            set_bake_pass(mat, inputs, is_emission)
            node.image = target
            mat.node_tree.nodes.active = node
        bpy.ops.object.bake(type="EMIT", margin=0, use_clear=False, use_selected_to_active=False)
        raw = np.empty(resolution[0] * resolution[1] * 4, "f")
        target.pixels.foreach_get(raw)
        rgb = raw.reshape(resolution[1], resolution[0], 4)[..., :3]
        passes.append(np.uint8(np.rint(255 * np.clip(rgb, 0, 1))))
    return *passes, sockets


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
    xy, size = rect_pack(extents, (width, height), np.where(data["inlay"], 3.5, 1.0))
    n = len(world)
    inner = size - 4
    norm_uv = np.zeros((n, 3, 2))
    norm_uv[:, 1, 0] = norm_uv[:, 2, 1] = 1
    norm_uv[:, 2, 0] = along / base
    pix = xy[:, None] + 2 + norm_uv * inner[:, None]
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
    tri_vert = triangulated_quads(verts)
    coords = {k: triangulated_quads(v) for k, v in attributes.items()}
    ids = np.repeat(ids, 2)
    for ob in list(bpy.context.scene.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    count = tri_vert.size // 3
    base_map, emission, sockets = bake_maps(
        tri_vert.reshape(-1, 3),
        np.arange(count, dtype="i").reshape(-1, 3),
        tri_uv / (width, height),
        {k: v.reshape(-1, 3) for k, v in coords.items()},
        ids,
        mats,
        (width, height),
    )
    # The cooling crust retains its pigment; keep its emitted light in the kiln palette.
    emission[..., 2] = np.minimum(emission[..., 2], np.rint(0.75 * emission[..., 1]).astype("uint8"))
    lit = emission[emission.any(axis=2)]
    assert (lit[:, 0] > lit[:, 1]).all() and (lit[:, 1] > lit[:, 2]).all()
    ink = np.zeros((height, width), dtype="uint8")
    glow = np.array([strength > 0 for _, _, strength, _ in sockets])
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
            assert not emission[py[~illuminated[ix]], px[~illuminated[ix]]].any()
            ink[py, px] = np.rint(153 * line * (~illuminated[ix])[:, None, None]).astype("uint8")

    centers = np.floor(pix.mean(axis=1)).astype(int)
    samples = base_map[centers[:, 1], centers[:, 0]]
    assert samples.max(axis=1).min() > 0
    assert np.array_equal(emission[centers[:, 1], centers[:, 0]].any(axis=1), glow[data["mat"]])
    for index, m in enumerate(mats):
        socket = sockets[index][0]
        if not socket.is_linked:
            lin = np.array(socket.default_value[:3])
            expected = np.rint(
                255 * np.where(lin < 0.0031308, 12.92 * lin, 1.055 * lin ** (1 / 2.4) - 0.055)
            )
            assert np.max(abs(samples[data["mat"] == index].astype(float) - expected)) <= 2, m.name
    return base_map, ink, emission, (pix + (x0, y0)) / SIDE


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
        filepath=str(STRUCTURE_DIR / (name + ".fbx")),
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
    STRUCTURE_DIR.mkdir(exist_ok=True)
    maps = [
        np.zeros((SIDE, SIDE, 3), "uint8"),
        np.zeros((SIDE, SIDE), "uint8"),
        np.zeros((SIDE, SIDE, 3), "uint8"),
    ]
    formed, clouds = [], []
    for stem, name, region in STRUCTURES:
        bpy.ops.wm.open_mainfile(filepath=str(MODELS / (stem + ".blend")), load_ui=False)
        data, mats = gather()
        base, ink, emission, uv = atlas(data, mats, region)
        x, y, w, h = region
        for image, tile in zip(maps, (base, ink, emission)):
            image[y : y + h, x : x + w] = tile
        v = export_model(name, data, uv)
        clouds.append(v)
        formed.append(dict(
            name=name, fbx=f"Structures/{name}.fbx", source=stem + ".blend",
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
        Image.fromarray(values[::-1]).save(STRUCTURE_DIR / f"Bastion_Structures_{name}.png", pnginfo=metadata)
    (OUT / "manifest.json").write_text(json.dumps({
        "axes": "+X right, +Y up, -Z toward flight camera",
        "pivot": "bounding-box center", "material": PAINT, "structures": formed,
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
        tex.image = bpy.data.images.load(str(STRUCTURE_DIR / f"Bastion_Structures_{name}.png"))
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
    for (_, name, region), expected in zip(STRUCTURES, clouds):
        bpy.ops.import_scene.fbx(filepath=str(STRUCTURE_DIR / (name + ".fbx")), use_image_search=False)
        [ob] = [o for o in bpy.context.selected_objects if o.type == "MESH"]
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
            for r in json.loads((OUT / "manifest.json").read_text())["structures"]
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
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    pref = bpy.context.preferences.addons["cycles"].preferences
    pref.compute_device_type = "OPTIX"
    pref.refresh_devices()
    devices = [d.name for d in pref.devices if d.type == "OPTIX"]
    assert devices, "An OptiX GPU is required for the proof sheet"
    for d in pref.devices:
        d.use = d.type == "OPTIX"
    scene.cycles.device = "GPU"
    print("Cycles OptiX", devices, flush=True)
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
    plate = Image.new("RGB", (3448, 3050), (22, 28, 36))
    draw = ImageDraw.Draw(plate)
    fonts = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
    font = ImageFont.truetype(str(fonts / "segoeuib.ttf"), 34)
    sub = ImageFont.truetype(str(fonts / "segoeui.ttf"), 24)
    draw.text((28, 16), "Bastion structures", font=font, fill=(242, 232, 213))
    draw.text(
        (375, 24),
        "FBX round trip   /   Left: flight camera     Right: oblique   /   Cycles OptiX",
        font=sub,
        fill=(182, 190, 196),
    )
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        for i, (ob, points, (_, name, _)) in enumerate(zip(objects, clouds, STRUCTURES)):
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
            oblique = (-0.82, 1, 0.8) if name == "Approach Lamp" else (-0.82, -1, 0.8)
            for j, eye in enumerate(((0, 0, 1), oblique)):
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
    plate.save(OUT / "bastion-structures-bake-qa.png")


if __name__ == "__main__":
    proof(build())


