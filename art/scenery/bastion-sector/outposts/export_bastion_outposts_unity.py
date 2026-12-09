"""Blender 5.1: export three packed sources, bake DrawnPaint and render FBX proofs.

blender -b -P export_bastion_outposts_unity.py
Append -- --out-dir PATH to redirect Unity meshes and textures. Tops, QA and
manifest live beside this script. --models-dir selects the source library.
Blender needs Pillow in its Python environment or the optional --packages folder.
"""

import argparse
from io import BytesIO
import json
import math
import os
from pathlib import Path
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

OUT = Path(__file__).resolve().parent
REPO = OUT.parents[3]
SOLID = (
    REPO
    / "src"
    / "Asteroids3D"
    / "Assets"
    / "Visuals"
    / "Environment"
    / "Scenery"
    / "Bastion"
    / "Outposts"
)
MODELS = OUT / "source"
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--out-dir", type=Path, default=SOLID)
parser.add_argument("--models-dir", type=Path, default=MODELS)
parser.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
args = parser.parse_args(sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else [])
SOLID, MODELS = args.out_dir.resolve(), args.models_dir.resolve()
sys.path.append(str(args.packages))
dll = args.packages.parents[1] / "Library/bin"
if os.name == "nt" and dll.is_dir():
    dll_handle = os.add_dll_directory(str(dll))
from PIL import Image, ImageDraw, ImageFont, PngImagePlugin

ASSETS = (
    ("04a-split-crag-berth", "Split Crag Berth"),
    ("04b-ring-keep", "Ring Keep"),
    ("04c-cleft-span", "Cleft Span"),
)
PAINT = "Bastion Outposts Paint"
SIDE = 4096
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype=np.float32)
AMBER = np.array((254, 172, 57), dtype=np.uint8)
STONES = ("Block", "Ridge", "Split", "Wedge")
SUN = (0.52, -0.48, 1)
CHANNELS = ("Base", "Ink", "Emission")
GUTTER = 5


def texture_path(channel):
    return SOLID / f"Bastion_Outposts_{channel}.png"


def array(elements, prop, dimensions, dtype="f"):
    data = np.empty(len(elements) * dimensions, dtype)
    elements.foreach_get(prop, data)
    return data.reshape(-1, dimensions)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-16)


def crease_weights(tris, normals, slots):
    edge = np.sort(tris[:, [[1, 2], [2, 0], [0, 1]]], axis=2).reshape(-1, 2)
    _, ids, counts = np.unique(edge, axis=0, return_inverse=True, return_counts=True)
    ids = ids.ravel()
    order = np.argsort(ids, kind="stable")
    left, right = order[:-1], order[1:]
    paired = ids[left] == ids[right]
    left, right = left[paired], right[paired]
    a, b = left // 3, right // 3
    cosine = np.sum(normals[a] * normals[b], axis=1)
    weight = (counts[ids] == 1).astype("f")
    hard = np.clip((0.91 - cosine) * 1.8, 0, 1)
    weight[left] = weight[right] = np.maximum(hard, 0.72 * (slots[a] != slots[b]))
    return weight.reshape(-1, 3)


def gather():
    verts, faces, colors, emission, edges, atlas_uv, corner_normals, solid_print = (
        [],
        [],
        [],
        [],
        [],
        [],
        [],
        [],
    )
    offset = 0
    deps = bpy.context.evaluated_depsgraph_get()
    for src in sorted(bpy.context.scene.objects, key=lambda o: o.name):
        if src.type != "MESH" or src.hide_render:
            continue
        o = src.evaluated_get(deps)
        me = o.to_mesh()
        try:
            me.calc_loop_triangles()
            m = np.array(o.matrix_world)
            pts = array(me.vertices, "co", 3) @ m[:3, :3].T + m[:3, 3]
            t = array(me.loop_triangles, "vertices", 3, "i")
            loops = array(me.loop_triangles, "loops", 3, "i")
            slots = array(me.loop_triangles, "material_index", 1, "i").ravel()
            if np.linalg.det(m[:3, :3]) < 0:
                t, loops = t[:, ::-1], loops[:, ::-1]
            cross = np.cross(pts[t[:, 1]] - pts[t[:, 0]], pts[t[:, 2]] - pts[t[:, 0]])
            use = np.linalg.norm(cross, axis=1) > 1e-9
            t, loops, slots, n = t[use], loops[use], slots[use], unit(cross[use])
            if not len(t):
                continue
            normal = unit(array(me.corner_normals, "vector", 3)[loops] @ np.linalg.inv(m[:3, :3]))
            rock = src.get("stone")
            uv = np.full((len(t), 3, 2), -1.0, dtype="f")
            col = np.zeros((len(t), 3), dtype="u1")
            lit = np.zeros(len(t), dtype=bool)
            flat = np.zeros_like(lit)
            if rock:
                index = STONES.index(rock)
                # Two-pixel chart extension already lives in each approved stone atlas.
                uv = (array(me.uv_layers["Atlas"].data, "uv", 2)[loops] + (index, 0)) / 4
            else:
                for slot in np.unique(slots):
                    mat = o.material_slots[slot].material
                    select = slots == slot
                    col[select] = tuple(bytes.fromhex(mat["pigment"]))
                    lit[select] = mat.name in ("amber", "amber_dim")
                    flat[select] = mat.name == "emblem" or src.name.startswith("Stencil")
            verts.append(pts)
            faces.append(t + offset)
            offset += len(pts)
            colors.append(col)
            emission.append(lit)
            solid_print.append(flat)
            atlas_uv.append(uv)
            edges.append(crease_weights(t, n, slots))
            corner_normals.append(normal)
        finally:
            o.to_mesh_clear()
    return tuple(
        np.concatenate(items)
        for items in (verts, faces, colors, emission, edges, atlas_uv, corner_normals, solid_print)
    )


def store_rocks(maps):
    for i, kind in enumerate(STONES):
        image = bpy.data.images["Bastion " + kind + " Paint"]
        source = np.asarray(Image.open(BytesIO(image.packed_file.data)).convert("RGB"))[::-1]
        assert source.shape == (1024, 1024, 3) and source.max(axis=2).min() > 0
        maps[0][:1024, i * 1024 : (i + 1) * 1024] = source
        # Broken mineral seams take the heavier line. Exposed mineral planes carry little ink.
        luma = source @ np.array([0.24, 0.59, 0.17], dtype="f")
        maps[1][:1024, i * 1024 : (i + 1) * 1024] = np.clip((63 - luma) * 1.75, 0, 93).astype("u1")


def pack(extent):
    width, height = SIDE, 984

    def shelves(density):
        size = np.maximum(1, np.ceil(extent * density)).astype("i") + 2 * GUTTER
        if size[:, 0].max() > width:
            return None
        xy = np.zeros_like(size)
        x = y = row = 0
        for i in np.lexsort((-size[:, 0], -size[:, 1])):
            w, h = size[i]
            if x + w > width:
                x, y, row = 0, y + row, 0
            if y + h > height:
                return None
            xy[i] = (x, y)
            x += w
            row = max(row, h)
        return xy, size

    lo, hi = 0.0, 200.0
    best = shelves(lo)
    if best is None:
        raise ValueError("Armor charts exceed their atlas strip")
    for _ in range(12):
        mid = (hi + lo) * 0.5
        trial = shelves(mid)
        if trial is None:
            hi = mid
        else:
            lo, best = mid, trial
    print(f"Armor paint: {lo:.1f} texels per unit", flush=True)
    return best


def sample_pigment(position, color, edge, wear):
    # Bands run across adjacent faces in authoring space. No scene light enters pigment.
    x, y, z = position.transpose(2, 0, 1)
    broad = np.sin(x * 0.83 + y * 0.19 + np.sin(y * 0.57 + z * 0.28)) * np.cos(y * 0.63 - z * 0.41)
    brush = np.sin(x * 13.2 + y * 3.6 + z * 7.1 + 2.8 * np.sin(y * 2.1 + x * 0.8))
    tooth = np.sin(x * 51.2 + y * 18.7 + z * 11.1) * np.cos(y * 37.3 - x * 5.5)
    gain = 1 + 0.032 * broad + 0.009 * brush + 0.007 * tooth
    patina = np.maximum(0.0, -broad - 0.46) * 3.0
    chip = np.clip((brush * 0.54 + tooth * 0.46 - 0.20) * 2.7, 0, 1) * edge * wear
    return np.clip(
        color * gain[..., None]
        + patina[..., None] * [1, 0.1, -1.1]
        + chip[..., None] * [19, 16, 13],
        1,
        255,
    )


def paint_hardware(maps, data, index):
    pts, t, color, lit, creases, uv, normal, print_face = data
    tri = pts[t]
    length = np.linalg.norm(np.roll(tri, -1, axis=1) - tri, axis=2)
    longest = length.max(axis=1)
    area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1)
    height = area / np.maximum(longest, 1e-12)
    hw = uv[:, 0, 0] < 0
    uniform = hw & (lit | print_face | (longest < 0.8) | (height < 0.105))
    # Swatch centers protect tiny lettering and point lights from neighboring charts.
    swatches = np.unique(np.column_stack((color[uniform], lit[uniform])), axis=0)
    for i, swatch in enumerate(swatches):
        select = uniform & np.all(color == swatch[:3], axis=1) & (lit == bool(swatch[3]))
        x = i * 192
        y = 3976 + index * 40
        maps[0][y : y + 40, x : x + 192] = swatch[:3]
        if swatch[3]:
            maps[2][y : y + 40, x : x + 192] = AMBER
        uv[select] = np.array([[x + 84, y + 16], [x + 108, y + 16], [x + 84, y + 25]]) / SIDE
    ids = np.flatnonzero(hw & ~uniform)
    order = (np.argmax(length[ids], axis=1)[:, None] + np.arange(3)) % 3
    shape = tri[ids[:, None], order]
    a, b, c = shape.transpose(1, 0, 2)
    proportion = np.sum((c - a) * unit(b - a), axis=1) / longest[ids]
    origins, sizes = pack(np.stack((longest[ids], height[ids]), axis=1))
    origins[:, 1] += 1024 + index * 984
    for j, face in enumerate(ids):
        x, y = origins[j]
        w, h = sizes[j]
        inner = sizes[j] - 2 * GUTTER
        frac = proportion[j]
        chart = np.array([[0.0, 0.0], [1.0, 0.0], [frac, 1.0]]) * inner + GUTTER
        uv[face, order[j]] = (chart + (x, y)) / SIDE
        gy, gx = np.mgrid[:h, :w]
        v = (gy + 0.5 - GUTTER) / inner[1]
        u = (gx + 0.5 - GUTTER) / inner[0] - v * frac
        bary = np.stack((1 - u - v, u, v), axis=2)
        # Extend the nearest face pigment across the entire rectangle, including its gutter.
        bounded = np.maximum(0, bary)
        bounded /= bounded.sum(axis=2, keepdims=True)
        pos = bounded @ shape[j]
        opp = np.linalg.norm(shape[j, [2, 0, 1]] - shape[j, [1, 2, 0]], axis=1)
        dist = np.maximum(0, bary) * (area[face] / opp)
        edge_weights = creases[face, order[j]]
        lines = (np.exp(-((dist / 0.042) ** 2)) * edge_weights).max(axis=2)
        wear = (np.exp(-(((dist - 0.073) / 0.070) ** 2)) * edge_weights).max(axis=2)
        maps[0][y : y + h, x : x + w] = np.rint(sample_pigment(pos, color[face], wear, 1)).astype(
            "u1"
        )
        maps[1][y : y + h, x : x + w] = np.rint(lines * 126).astype("u1")
    assert np.all(uv >= 0) and np.all(uv <= 1)
    # Validate all face corners and centroids against the four bilinear texture taps.
    for samples in [uv[:, 0], uv[:, 1], uv[:, 2], uv.mean(axis=1)]:
        xy = np.floor(samples * SIDE - 0.5).astype(int)
        for dx, dy in [(0, 0), (0, 1), (1, 0), (1, 1)]:
            x, y = (xy + (dx, dy)).T
            assert np.array_equal(maps[2][y, x], lit[:, None] * AMBER)
            assert np.all(maps[0][y[print_face], x[print_face]] == color[print_face])


def export_mesh(name, data):
    pts, faces, _, _, _, uv, normals, _ = data
    indices, reverse = np.unique(faces, return_inverse=True)
    vertices = pts[indices]
    faces = reverse.reshape(-1, 3)
    me = bpy.data.meshes.new(name)
    me.from_pydata((vertices @ AXES.T).tolist(), [], faces.tolist())
    me.update()
    layer = me.uv_layers.new(name="PaintUV")
    layer.data.foreach_set("uv", np.ascontiguousarray(uv, dtype="f").ravel())
    me.normals_split_custom_set((normals.reshape(-1, 3) @ AXES.T).tolist())
    me.materials.append(bpy.data.materials.new(PAINT))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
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
    SOLID.mkdir(parents=True, exist_ok=True)
    maps = [
        np.empty((SIDE, SIDE, 3), "u1"),
        np.zeros((SIDE, SIDE), "u1"),
        np.zeros((SIDE, SIDE, 3), "u1"),
    ]
    maps[0][:] = (67, 70, 78)
    records = []
    clouds = []
    detail_clouds = []
    for i, (stem, name) in enumerate(ASSETS):
        bpy.ops.wm.open_mainfile(filepath=str(MODELS / (stem + ".blend")), load_ui=False)
        target = ("emblem", "tier 3", "gatehouse")[i]
        details = []
        for ob in bpy.context.scene.objects:
            if ob.type == "MESH" and ob.name.split(".")[0] == target:
                m = np.array(ob.matrix_world)
                details.append(array(ob.data.vertices, "co", 3) @ m[:3, :3].T + m[:3, 3])
        detail_clouds.append(np.concatenate(details))
        if i == 0:
            store_rocks(maps)
        data = gather()
        paint_hardware(maps, data, i)
        cloud = export_mesh(name, data)
        clouds.append(cloud)
        assert np.max(np.abs(cloud.max(0) + cloud.min(0))) < 0.001
        rec = dict(
            fbx=name + ".fbx",
            source=stem + ".blend",
            dimensions_unity_xyz=np.ptp(cloud, axis=0).round(4).tolist(),
            triangles=len(data[1]),
        )
        print(rec, flush=True)
        records.append(rec)
    assert maps[0].max(axis=2).min() > 0
    for channel, values in zip(CHANNELS, maps):
        info = PngImagePlugin.PngInfo()
        if channel == "Ink":
            info.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            info.add(b"sRGB", bytes([0]))
        Image.fromarray(values[::-1]).save(texture_path(channel), pnginfo=info)
    return records, clouds, detail_clouds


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
        tex.image = bpy.data.images.load(str(texture_path(name)))
        tex.image.colorspace_settings.name = "Non-Color" if name == "Ink" else "sRGB"
        link(uv.outputs[0], tex.inputs[0])
        textures.append(tex.outputs[0])
    # Reproduce DrawnCelPlane for the proof sun; Cycles supplies visibility and cast shadows.
    normal = nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
    facing = nodes.new("ShaderNodeVectorMath")
    facing.operation = "DOT_PRODUCT"
    link(normal, facing.inputs[0])
    facing.inputs[1].default_value = Vector(SUN).normalized()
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


def prepare_studio():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = True
    pref = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA", "HIP", "METAL"):
        try:
            pref.compute_device_type = backend
            pref.refresh_devices()
            if any(d.type == backend for d in pref.devices):
                for d in pref.devices:
                    d.use = d.type == backend
                scene.cycles.device = "GPU"
                break
        except TypeError:
            continue
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.use_nodes = True
    env = scene.world.node_tree.nodes["Background"]
    env.inputs[0].default_value = (0.76, 0.83, 1, 1)
    env.inputs[1].default_value = 0.64
    bpy.ops.object.light_add(type="SUN")
    sun = bpy.context.object
    sun.rotation_euler = Vector(SUN).to_track_quat("Z", "Y").to_euler()
    sun.data.energy = 2.25
    sun.data.angle = 0.08
    bpy.ops.object.camera_add()
    cam = bpy.context.object
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.clip_end = 500
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    return scene, cam


def render(scene, cam, out, eye, cloud, ppu, detail=None):
    v = Vector(eye).normalized()
    rot = Matrix.Identity(3).to_quaternion() if eye == (0, 0, 1) else v.to_track_quat("Z", "Y")
    cam.rotation_euler = rot.to_euler()
    right = rot @ Vector((1, 0, 0))
    up = rot @ Vector((0, 1, 0))
    projected = cloud @ np.array([right, up]).T
    lo = projected.min(0)
    hi = projected.max(0)
    if detail is not None:
        target = detail @ np.array([right, up]).T
        low = target.min(0)
        high = target.max(0)
        mid = (low + high) * 0.5
        center = right * mid[0] + up * mid[1]
        span = max((high[0] - low[0]) * 1.65, (high[1] - low[1]) * 1.40 * 1000 / 420)
        nx, ny = 1000, 420
        cam.data.ortho_scale = span
        cam.location = Vector(center) + v * 140
    else:
        nx, ny = np.ceil(np.round(hi - lo, 4) * ppu).astype(int) + 18
        cam.data.ortho_scale = max(nx, ny) / ppu
        mid = (lo + hi) * 0.5
        cam.location = right * mid[0] + up * mid[1] + v * 140
    scene.render.resolution_x = int(nx)
    scene.render.resolution_y = int(ny)
    scene.render.filepath = str(out)
    bpy.ops.render.render(write_still=True)


def font(size, bold=False):
    names = [
        "segoeuib.ttf" if bold else "segoeui.ttf",
        "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf",
    ]
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default(size=size)


def compose(stage, records):
    plate = Image.new("RGB", (3000, 2260), (19, 24, 31))
    d = ImageDraw.Draw(plate)
    cream = (244, 229, 203)
    grey = (172, 181, 187)
    gold = (226, 173, 103)
    d.text((64, 38), "BASTION   /   STRONGHOLD SCENERY", font=font(25, True), fill=gold)
    d.text((60, 75), "Secondary fortresses", font=font(82, True), fill=cream)
    d.text((2075, 90), "FBX ROUND TRIP     /     DRAWNPAINT", font=font(31, True), fill=cream)
    d.text((2075, 143), "3 meshes     ·     1 shared 4096 px atlas set", font=font(26), fill=grey)
    d.line((64, 213, 2936, 213), fill=(94, 97, 99), width=2)
    captions = [
        "Keystone shield and fan ribs",
        "Oxblood ramparts and muster well",
        "Watch-deck emblem and girder joints",
    ]
    for i, ((stem, name), rec) in enumerate(zip(ASSETS, records)):
        x = 64 + i * 976
        if i:
            d.line((x - 24, 245, x - 24, 2182), fill=(56, 65, 73), width=2)
        d.text((x, 245), stem[:3].upper(), font=font(28, True), fill=gold)
        d.text((x, 294), name, font=font(51, True), fill=cream)
        dims = " × ".join(f"{v:g}" for v in rec["dimensions_unity_xyz"])
        d.text(
            (x, 368), f"{dims} u     /     {rec['triangles']:,} triangles", font=font(28), fill=grey
        )
        for label, path, y, box_height in (
            ("FLIGHT CAMERA", OUT / "tops" / (stem + "-3d-top.png"), 440, 660),
            ("OBLIQUE", stage / (stem + "-oblique.png"), 1195, 460),
            ("DETAIL", stage / (stem + "-detail.png"), 1754, 338),
        ):
            d.text((x, y), label, font=font(23, True), fill=gold)
            view = Image.open(path).convert("RGBA")
            view.thumbnail((925, box_height), Image.Resampling.LANCZOS)
            vx = x + (925 - view.width) // 2
            vy = y + 45 + (box_height - view.height) // 2
            plate.paste(view, (vx, vy), view)
        d.text((x, 2160), captions[i], font=font(27), fill=grey)
    plate.save(OUT / "bastion-outposts-bake-qa.png")


def proof(records, clouds, detail_clouds):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mat = proof_material()
    objects = []
    for (stem, name), record, expected in zip(ASSETS, records, clouds):
        bpy.ops.import_scene.fbx(filepath=str(SOLID / (name + ".fbx")), use_image_search=False)
        (ob,) = bpy.context.selected_objects
        me = ob.data
        assert ob.type == "MESH" and me.uv_layers.keys() == ["PaintUV"]
        assert len(me.materials) == 1 and me.materials[0].name.split(".")[0] == PAINT
        assert len(me.polygons) == record["triangles"] and all(
            len(p.vertices) == 3 for p in me.polygons
        )
        uv = array(me.uv_layers[0].data, "uv", 2)
        assert np.isfinite(uv).all() and uv.min() >= 0 and uv.max() <= 1
        ob.matrix_world = Matrix(AXES.tolist()).to_4x4() @ ob.matrix_world
        m = np.array(ob.matrix_world)
        actual = array(me.vertices, "co", 3) @ m[:3, :3].T + m[:3, 3]
        tree = KDTree(len(actual))
        for i, v in enumerate(actual):
            tree.insert(v, i)
        tree.balance()
        err = max(tree.find(p)[2] for p in expected)
        assert len(actual) == len(expected) and err < 0.0001, (
            name,
            len(actual),
            len(expected),
            err,
        )
        assert np.allclose(np.ptp(actual, axis=0), record["dimensions_unity_xyz"], atol=0.0001)
        me.materials[0] = mat
        objects.append(ob)
        print("Verified", name, "maximum FBX vertex error", err, flush=True)
    scene, cam = prepare_studio()
    (OUT / "tops").mkdir(exist_ok=True)
    eyes = [(0.52, -1, 0.78), (-0.56, -1, 0.73), (0.27, -1, 0.63)]
    with tempfile.TemporaryDirectory(dir=OUT) as subdir:
        stage = Path(subdir)
        for i, ((stem, _), obj, cloud) in enumerate(zip(ASSETS, objects, clouds)):
            for o in objects:
                o.hide_render = o != obj
            render(scene, cam, OUT / "tops" / (stem + "-3d-top.png"), (0, 0, 1), cloud, 64)
            render(scene, cam, stage / (stem + "-oblique.png"), eyes[i], cloud, 32)
            render(
                scene,
                cam,
                stage / (stem + "-detail.png"),
                (0, -0.34, 1),
                cloud,
                0,
                detail_clouds[i],
            )
        compose(stage, records)


if __name__ == "__main__":
    records, clouds, detail_clouds = build()
    proof(records, clouds, detail_clouds)
    manifest = dict(
        units="Unity units",
        axes={"x": "right", "y": "up", "negative_z": "toward flight camera"},
        top_pixels_per_unit=64,
        material=PAINT,
        uv="PaintUV",
        atlases=[texture_path(c).name for c in CHANNELS],
        models=records,
    )
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
