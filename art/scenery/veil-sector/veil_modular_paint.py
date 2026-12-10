"""Bake Veil DrawnPaint atlases and export centered scenery meshes.

Hardware faces use shelf-packed triangle charts. Congruent panels can share pigment,
and slivers under 0.08 units share matching crease profiles. Authored slate and
cable tiles retain their source UVs. Stock ship paint is copied at native resolution.
"""

import argparse
from io import BytesIO
import json
import os
from pathlib import Path
import sys

import bpy
import numpy as np


SIZE = 4096
CHANNELS = ("Base", "Ink", "Emission")
AXES = np.array([[-1, 0, 0], [0, 0, 1], [0, 1, 0]], dtype="f")


def array(items, key, columns, dtype="f"):
    result = np.empty(len(items) * columns, dtype=dtype)
    items.foreach_get(key, result)
    return result.reshape(-1, columns)


def srgb(linear):
    values = np.clip(linear, 0, 1)
    return tuple(
        np.rint(
            255
            * np.where(
                values <= 0.0031308, values * 12.92, 1.055 * values ** (1 / 2.4) - 0.055
            )
        ).astype(int)
    )


GUTTER = 4
LIME = (172, 245, 73)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def crease_weights(tris, normals, slots):
    edges = np.sort(tris[:, [[1, 2], [2, 0], [0, 1]]], axis=2).reshape(-1, 2)
    _, ids, counts = np.unique(edges, axis=0, return_inverse=True, return_counts=True)
    ids = ids.ravel()
    order = np.argsort(ids, kind="stable")
    a, b = order[:-1], order[1:]
    pair = ids[a] == ids[b]
    a, b = a[pair], b[pair]
    sharp = ((normals[a // 3] * normals[b // 3]).sum(1) < np.cos(np.deg2rad(27))) | (
        slots[a // 3] != slots[b // 3]
    )
    weights = counts[ids] != 2
    weights[a[sharp]] = weights[b[sharp]] = True
    return weights.reshape(-1, 3)


class Sources:
    def __init__(self):
        self.keys = {}
        self.items = []
        self.images = {}

    def register(self, mat):
        import hashlib
        from PIL import Image

        nodes = mat.node_tree.nodes if mat.node_tree else {}
        bs = nodes.get("Principled BSDF")
        color = srgb(
            bs.inputs["Base Color"].default_value[:3] if bs else mat.diffuse_color[:3]
        )
        glow = bool(bs and bs.inputs["Emission Strength"].default_value > 0)
        keys = []
        for channel in CHANNELS:
            node = nodes.get(channel)
            if not node or not getattr(node, "image", None):
                keys.append(None)
                continue
            raw = node.image.packed_file.data
            key = hashlib.sha256(raw).hexdigest()
            if key not in self.images:
                with Image.open(BytesIO(raw)) as im:
                    self.images[key] = np.array(
                        im.convert("L" if channel == "Ink" else "RGB")
                    )[::-1].copy()
            keys.append(key)
        stock = bool(keys[0] and "nightshade" in mat.name.lower())
        rock = "slate" in mat.name.lower()
        record = (tuple(color), glow, tuple(keys), stock, rock)
        if record not in self.keys:
            self.keys[record] = len(self.items)
            self.items.append(record)
        return self.keys[record]


def gather(sources, objects):
    buffers = [[] for _ in range(6)]
    offset = 0
    deps = bpy.context.evaluated_depsgraph_get()
    for obj in sorted(objects, key=lambda o: o.name):
        ev = obj.evaluated_get(deps)
        me = ev.to_mesh()
        try:
            me.calc_loop_triangles()
            mat = np.asarray(ev.matrix_world)
            linear = mat[:3, :3]
            points = array(me.vertices, "co", 3) @ linear.T + mat[:3, 3]
            tris = array(me.loop_triangles, "vertices", 3, "i")
            loops = array(me.loop_triangles, "loops", 3, "i")
            slots = array(me.loop_triangles, "material_index", 1, "i").ravel()
            face = points[tris]
            cross = np.cross(face[:, 1] - face[:, 0], face[:, 2] - face[:, 0])
            _, first = np.unique(np.sort(tris, axis=1), axis=0, return_index=True)
            first = np.sort(first[np.linalg.norm(cross[first], axis=1) > 1e-10])
            if not len(first):
                continue
            tris, loops, slots = tris[first], loops[first], slots[first]
            normals = unit(
                array(me.corner_normals, "vector", 3)[loops] @ np.linalg.inv(linear)
            )
            weights = crease_weights(tris, unit(cross[first]), slots)
            mid = np.empty_like(slots)
            for k in np.unique(slots):
                mid[slots == k] = sources.register(ev.material_slots[k].material)
            layer = me.uv_layers.active
            uv = (
                array(layer.data, "uv", 2)[loops]
                if layer
                else np.zeros((*tris.shape, 2), "f")
            )
            for out, value in zip(
                buffers, (points, tris + offset, uv, normals, weights, mid)
            ):
                out.append(value)
            offset += len(points)
        finally:
            ev.to_mesh_clear()
    return tuple(np.concatenate(buf) for buf in buffers)


def painted_tile(k, sources, srcuv, edge, mats, target):
    from PIL import Image, ImageDraw
    from scipy.ndimage import distance_transform_edt

    _, _, keys, stock, rock = sources.items[k]
    w, h = target
    tiles = []
    for channel, key in zip(CHANNELS, keys):
        if key is None:
            tiles.append(np.zeros((h, w) if channel == "Ink" else (h, w, 3), "u1"))
        else:
            im = Image.fromarray(sources.images[key])
            tiles.append(
                np.array(
                    im
                    if im.size == (w, h)
                    else im.resize((w, h), Image.Resampling.LANCZOS)
                )
            )
    if not stock:
        uv = srcuv[mats == k] * [w, h]
        weighted = edge[mats == k]
        pairs = uv[:, [[1, 2], [2, 0], [0, 1]]][weighted]
        ends = np.rint(pairs * 4).astype("i")
        ends = ends[
            np.lexsort((ends[:, 1, 1], ends[:, 1, 0], ends[:, 0, 1], ends[:, 0, 0]))
        ]
        segments = np.unique(ends.reshape(-1, 4), axis=0) / 4
        line = Image.new("L", (w * 2, h * 2))
        pen = ImageDraw.Draw(line)
        for x, y, X, Y in segments:
            pen.line((2 * x, 2 * y, 2 * X, 2 * Y), fill=231, width=4)
        seam = np.asarray(line.resize((w, h), Image.Resampling.LANCZOS))
        seam = np.minimum(seam, 231)
        if rock:
            # Different instances cut the same authored slate. Constrain shared ink to its original ridge UVs.
            seam = np.where(
                distance_transform_edt(tiles[1] < 40) <= 2.3, seam, 0
            ).astype("u1")
        tiles[1] = np.maximum(seam, np.minimum(231, np.rint(tiles[1] * 1.17))).astype(
            "u1"
        )
        if not rock and not keys[1]:
            luminance = tiles[0].mean(2)
            rib = np.maximum(
                abs(np.gradient(luminance, axis=0)), abs(np.gradient(luminance, axis=1))
            )
            tiles[1] = np.maximum(tiles[1], np.clip(rib * 7, 0, 220).astype("u1"))
        distance = distance_transform_edt(seam < 100)
        yy, xx = np.ogrid[:h, :w]
        wear = np.exp(-(((distance - 2.6) / 1.15) ** 2)) * (
            0.50 + 0.32 * np.sin(xx * 0.31 + yy * 0.12)
        )
        tiles[0] = np.clip(tiles[0] + wear[:, :, None] * [22, 19, 24], 0, 255).astype(
            "u1"
        )
    return tiles


def shelf_pack(extent, fixed):
    # Reserve the image rectangles before packing face shelves into the remaining regions.
    free = [(0, 0, SIZE, SIZE)]
    fixed_size = np.array(fixed, "i") + 2 * GUTTER
    fixed_xy = np.zeros_like(fixed_size)
    for i in np.argsort(-fixed_size.prod(1)):
        w, h = fixed_size[i].tolist()
        fit = [j for j, (_, _, rw, rh) in enumerate(free) if rw >= w and rh >= h]
        j = min(fit, key=lambda j: free[j][2] * free[j][3])
        x, y, rw, rh = free.pop(j)
        fixed_xy[i] = (x, y)
        if rw > w:
            free.append((x + w, y, rw - w, h))
        if rh > h:
            free.append((x, y + h, rw, rh - h))
    free.sort(key=lambda r: r[2] * r[3])

    def attempt(density, layout=False):
        size = np.maximum(1, np.ceil(extent * density)).astype("i") + 2 * GUTTER
        order = np.lexsort((-size[:, 0], -size[:, 1]))
        xy = np.zeros_like(size) if layout else None
        shelves = [[x, y, x, y, w, h, 0] for x, y, w, h in free]
        for i, (w, h) in zip(order, size[order].tolist()):
            for reg in shelves:
                x, y, l, b, rw, rh, row = reg
                if w > rw:
                    continue
                if x + w > l + rw:
                    x, y, row = l, y + row, 0
                if y + h > b + rh:
                    continue
                if layout:
                    xy[i] = (x, y)
                reg[:2] = [x + w, y]
                reg[-1] = max(row, h)
                break
            else:
                return None
        return (
            (np.vstack((xy, fixed_xy)), np.vstack((size, fixed_size)))
            if layout
            else True
        )

    low, high = 0.0, 500.0
    if not attempt(0):
        raise ValueError("Triangle chart gutters exceed 4K capacity")
    for _ in range(15):
        mid = (low + high) * 0.5
        if attempt(mid):
            low = mid
        else:
            high = mid
    return *attempt(low, True), low


def sample_pigment(p, color, wear):
    x, y, z = p.T
    band = np.sin(0.81 * x + 0.29 * y + np.sin(0.56 * y + 0.34 * z)) * np.cos(
        0.59 * y - 0.47 * z
    )
    stroke = np.sin(10.4 * x + 3.2 * y + 6.3 * z + 2.6 * np.sin(1.6 * y + 0.9 * x))
    tooth = np.sin(31.7 * x + 12.8 * y + 9.5 * z) * np.cos(23.4 * y - 5.3 * x)
    scratches = np.clip((stroke + 0.38 * tooth - 0.89) * 4, 0, 1)
    gain = 1 + 0.049 * band + 0.021 * stroke + 0.010 * tooth
    chipped = wear * (0.38 + 0.62 * np.clip(0.44 * stroke + 0.36 * tooth + 0.32, 0, 1))
    return np.clip(
        color * gain[:, None]
        + (scratches * 2.8)[:, None]
        + chipped[:, None] * [22, 20, 22]
        + np.maximum(-band - 0.45, 0)[:, None] * [6, 1, -4],
        1,
        255,
    )


def bake(groups, sources):
    shapes = np.concatenate([p[t] for p, t, *_ in groups])
    srcuv = np.concatenate([g[2] for g in groups])
    edge = np.concatenate([g[4] for g in groups])
    mats = np.concatenate([g[5] for g in groups])
    uv = np.empty_like(srcuv)
    ids = np.arange(len(mats))
    colors = np.array([m[0] for m in sources.items])
    glow = np.array([m[1] and not m[2][0] for m in sources.items])
    stock = np.array([m[3] for m in sources.items])
    rock = np.array([m[4] for m in sources.items])
    image_mat = np.array([bool(m[2][0]) for m in sources.items])
    painted = ids[~(glow | image_mat)[mats]]
    image_materials = np.flatnonzero(image_mat)
    length = np.linalg.norm(
        np.roll(shapes[painted], -1, axis=1) - shapes[painted], axis=2
    )
    order = (length.argmax(1)[:, None] + np.arange(3)) % 3
    idx = painted[:, None]
    shape = shapes[idx, order]
    a, b, c = shape.transpose(1, 0, 2)
    base = length.max(1)
    direction = unit(b - a)
    along = ((c - a) * direction).sum(1)
    height = np.linalg.norm(c - a - along[:, None] * direction, axis=1)
    fraction = np.clip(along / base, 0, 1)
    area = base * height
    alt = area[:, None] / np.maximum(
        np.linalg.norm(shape[:, [2, 0, 1]] - shape[:, [1, 2, 0]], axis=2), 1e-12
    )
    weights = edge[idx, order]
    ext = np.stack((base, height), axis=1)
    fixed = []
    for k in image_materials:
        w, h = sources.images[sources.items[k][2][0]].shape[:2][::-1]
        if rock[k] and stock.any():
            w = h = 896
        fixed.append((w, h))
    fixed.append((16, 16))
    # Tiny slivers share like-shaped edge samples. Larger congruent panels reuse the identical face chart.
    small = height < 0.08
    precise = np.round(np.stack((fraction, base, height), axis=1) * 10000).astype("i")
    coarse = np.column_stack(
        (
            np.round(fraction * 16),
            np.round(np.log2(np.maximum(0.001, base)) * 4),
            np.round(np.log2(np.maximum(0.001, height)) * 4),
        )
    ).astype("i")
    precise[small] = 0
    coarse[~small] = 0
    key = np.column_stack((mats[painted], weights.astype("i"), precise, coarse))
    _, exemplar, assignment = np.unique(
        key, axis=0, return_index=True, return_inverse=True
    )
    assignment = assignment.ravel()
    extent = np.zeros((len(exemplar), 2))
    np.maximum.at(extent, assignment, ext)
    xy, size, density = shelf_pack(extent, fixed)
    n_charts = len(exemplar)
    all_painted = painted
    all_order = order
    shape = shape[exemplar]
    alt = alt[exemplar]
    weights = weights[exemplar]
    fraction = fraction[exemplar]
    painted = painted[exemplar]
    occupied = np.zeros((SIZE, SIZE), bool)
    for (x, y), (w, h) in zip(xy, size):
        assert x >= 0 and y >= 0 and x + w <= SIZE and y + h <= SIZE
        patch = occupied[y : y + h, x : x + w]
        assert not patch.any()
        patch[:] = True
    print("Painted triangles", len(painted), "density", density, flush=True)
    maps = [
        np.zeros((SIZE, SIZE, 3), "u1"),
        np.zeros((SIZE, SIZE), "u1"),
        np.zeros((SIZE, SIZE, 3), "u1"),
    ]
    maps[0][:] = (37, 36, 48)
    image_layout = []
    for k, (x, y), (w, h) in zip(image_materials, xy[len(painted) :], fixed):
        mask = mats == k
        keys = sources.items[k][2]
        tiles = painted_tile(k, sources, srcuv, edge, mats, (w, h))
        for target, im in zip(maps, tiles):
            pad = ((GUTTER, GUTTER),) * 2 + (((0, 0),) if im.ndim == 3 else ())
            target[y : y + h + 2 * GUTTER, x : x + w + 2 * GUTTER] = np.pad(
                im, pad, mode="edge"
            )
        if (
            not np.isfinite(srcuv[mask]).all()
            or np.min(srcuv[mask]) < -1e-4
            or np.max(srcuv[mask]) > 1.0001
        ):
            raise ValueError("Authored image UVs must lie within the source tile")
        uv[mask] = (
            np.clip(srcuv[mask], 0, 1) * [w, h] + [x + GUTTER, y + GUTTER]
        ) / SIZE
        if stock[k]:
            assert np.array_equal(
                maps[0][y + GUTTER : y + GUTTER + h, x + GUTTER : x + GUTTER + w],
                sources.images[keys[0]],
            )
        image_layout.append(
            dict(
                stock=bool(stock[k]),
                slate=bool(rock[k]),
                base_sha256=keys[0],
                x=int(x + GUTTER),
                y=int(y + GUTTER),
                width=w,
                height=h,
            )
        )
    x, y = xy[-1]
    w, h = size[-1]
    for target in (maps[0], maps[2]):
        target[y : y + h, x : x + w] = LIME
    uv[glow[mats]] = (np.array([[8, 8], [16, 8], [8, 16]]) + [x, y]) / SIZE
    xy, size = xy[: len(painted)], size[: len(painted)]
    inner = size - 2 * GUTTER
    chart = np.zeros((len(painted), 3, 2))
    chart[:, 1, 0] = chart[:, 2, 1] = 1
    chart[:, 2, 0] = fraction
    uv[all_painted[:, None], all_order] = (
        xy[assignment, None] + GUTTER + chart[assignment] * inner[assignment, None]
    ) / SIZE
    interior_peak = np.zeros(len(painted), "u1")
    sizes = size.prod(1)
    batch = np.cumsum(sizes) // 100000
    stops = np.r_[0, np.flatnonzero(np.diff(batch)) + 1, len(batch)]
    for start, end in zip(stops[:-1], stops[1:]):
        j = np.repeat(np.arange(start, end), sizes[start:end])
        linear = np.arange(len(j)) - np.repeat(
            np.cumsum(sizes[start:end]) - sizes[start:end], sizes[start:end]
        )
        gx = linear % size[j, 0]
        gy = linear // size[j, 0]
        v = (gy + 0.5 - GUTTER) / inner[j, 1]
        u = (gx + 0.5 - GUTTER) / inner[j, 0] - v * fraction[j]
        bary = np.stack((1 - u - v, u, v), axis=1)
        bounded = np.maximum(bary, 0)
        bounded /= bounded.sum(1, keepdims=True)
        pos = np.einsum("ij,ijk->ik", bounded, shape[j])
        dist = bounded * alt[j]
        mid = mats[painted[j]]
        # Resolve narrow panels at the achieved density without flooding their entire face.
        width = max(0.040, 0.82 / density)
        width = np.minimum(width, np.maximum(0.005, alt[j] * 0.145))
        lines = (np.exp(-((dist / width) ** 2)) * weights[j]).max(1)
        wear = (
            np.exp(-(((dist - 1.9 * width) / (width * 1.14)) ** 2)) * weights[j]
        ).max(1)
        color = colors[mid].astype("f")
        ink = lines * 222
        x, y = xy[j].T
        maps[0][y + gy, x + gx] = np.rint(sample_pigment(pos, color, wear)).astype("u1")
        maps[1][y + gy, x + gx] = np.rint(ink).astype("u1")
        np.maximum.at(interior_peak, j, np.where(bary.min(1) >= 0, ink, 0).astype("u1"))
    assert np.isfinite(uv).all() and uv.min() >= 0 and uv.max() <= 1
    info = dict(
        hardware_px_per_unit=round(density, 3),
        image_tiles=image_layout,
        gutter=GUTTER,
        charted_triangles=len(all_painted),
        distinct_face_charts=n_charts,
        image_mapped_triangles=int(image_mat[mats].sum()),
        stock_triangles=int(stock[mats].sum()),
        pure_glow_triangles=int(glow[mats].sum()),
        hardware_ink_peak=222,
        hardware_ink_width_units=max(0.04, 0.82 / density),
        material_coverage=[],
    )
    for k in np.unique(mats[painted]):
        take = mats[painted] == k
        info["material_coverage"].append(
            dict(
                srgb=colors[k].tolist(),
                triangles=int(take.sum()),
                crease_edges=int(weights[take].sum()),
                interior_peak=int(interior_peak[take].max()),
            )
        )
    return np.split(uv, np.cumsum([len(g[1]) for g in groups])[:-1]), maps, info


def painted_mesh(name, points, faces, uv, normals, material):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata((points @ AXES.T).tolist(), [], faces.tolist())
    mesh.update()
    mesh.uv_layers.new(name="PaintUV").data.foreach_set("uv", uv.ravel())
    mesh.normals_split_custom_set((normals.reshape(-1, 3) @ AXES.T).tolist())
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def export(kit, path, cell=None):
    from collections import defaultdict

    folder = Path(path).absolute().parent
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=folder.parents[3]
        / "src/Asteroids3D/Assets/Visuals/Environment/Scenery/Veil"
        / kit,
    )
    parser.add_argument(
        "--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages"
    )
    args = parser.parse_args(
        sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    )
    sys.path.append(str(args.packages))
    if os.name == "nt":
        _dll_handle = os.add_dll_directory(str(args.packages.parents[1] / "Library/bin"))
    from PIL import Image, PngImagePlugin

    out = args.out_dir
    out.mkdir(parents=True, exist_ok=True)
    sources = Sources()
    models = []
    groups = []
    for src in sorted((folder / "source").glob("*.blend")):
        bpy.ops.wm.open_mainfile(filepath=str(src), load_ui=False)
        name = src.stem.split("-", 1)[1].replace("-", " ").title()
        key = bpy.context.scene.get("export_variant_key")
        variants = defaultdict(list)
        for ob in bpy.context.scene.objects:
            if ob.type == "MESH" and not ob.hide_render:
                variants[ob[key] if key else name].append(ob)
        records = []
        for variant, objects in sorted(variants.items()):
            records.append((variant, len(groups)))
            groups.append(gather(sources, objects))
        models.append((src.name, name, records, key))
    mapped, maps, proof = bake(groups, sources)
    material_name = f"Veil {kit} Paint"
    manifest = []
    for src, name, records, key in models:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bounds = []
        for _, i in records:
            p, t, *_ = groups[i]
            used = p[np.unique(t)]
            bounds.extend([used.min(0), used.max(0)])
        center = (np.min(bounds, 0) + np.max(bounds, 0)) * 0.5
        material = bpy.data.materials.new(material_name)
        variants = []
        for variant, i in records:
            p, t, _, norm, _, _ = groups[i]
            used, remap = np.unique(t, return_inverse=True)
            pts = p[used]
            origin = (pts.min(0) + pts.max(0)) * 0.5
            obj = painted_mesh(
                variant, pts - origin, remap.reshape(-1, 3), mapped[i], norm, material
            )
            obj.location = AXES @ (origin - center)
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            variants.append(dict(name=variant, triangles=len(t)))
        bpy.ops.export_scene.fbx(
            filepath=str(out / (name + ".fbx")),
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
        rec = dict(
            source=src,
            fbx=name + ".fbx",
            triangles=sum(v["triangles"] for v in variants),
            dimensions_unity_xyz=np.round(
                np.ptp(bounds, axis=0).astype(float), 4
            ).tolist(),
        )
        if key:
            rec["variants"] = variants
        manifest.append(rec)
    paths = []
    for channel, data in zip(CHANNELS, maps):
        name = f"Veil_{kit}_{channel}.png"
        tags = PngImagePlugin.PngInfo()
        if channel == "Ink":
            tags.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            tags.add(b"sRGB", bytes([0]))
        Image.fromarray(data[::-1]).save(out / name, pnginfo=tags)
        paths.append(name)
    (folder / "manifest.json").write_text(
        json.dumps(
            dict(
                units="Unity units",
                axes={"x": "right", "y": "up", "negative_z": "toward flight camera"},
                material=material_name,
                uv="PaintUV",
                atlases=paths,
                models=manifest,
                paint=proof,
            ),
            indent=2,
        )
        + "\n"
    )
