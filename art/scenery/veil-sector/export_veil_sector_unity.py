"""Export the packed Veil sector. Run with Blender 5.1 as described in README.md."""

import argparse
from collections import defaultdict
from functools import lru_cache
import json
import math
import os
from pathlib import Path
import re
import sys
import uuid

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

args = argparse.ArgumentParser()
args.add_argument(
    "--packages",
    type=Path,
    help="Python 3.13 site-packages with Pillow and Shapely 2.1",
)
args.add_argument("--diagram", type=Path, required=True)
opt = args.parse_args(sys.argv[sys.argv.index("--") + 1 :])
if opt.packages:
    sys.path.append(str(opt.packages))
    dlls = opt.packages.parents[1] / "Library/bin"
    if os.name == "nt" and dlls.exists():
        dll_handle = os.add_dll_directory(str(dlls))
from PIL import Image, ImageDraw, ImageFont
import shapely as sh
from shapely.geometry import Point, Polygon
from shapely.geometry.polygon import orient

ART = Path(__file__).resolve().parent
ROOT = ART.parents[2]
ASSETS = ROOT / "src/Asteroids3D/Assets/Visuals/Environment/Scenery"
DEST = ASSETS / "Veil"
SOURCE = ART / "VeilSectorField.blend"
SITES = [
    "SW_Hint",
    "Refinery",
    "South_Berth",
    "Siphon",
    "Crossing",
    "North_Blade",
    "North_Fault",
    "West_Hook",
    "East_Watch",
    "Arc_Cliff",
    "NE_Berth",
    "NE_Flank",
]
WILD = [f"Wild / drift block {i:02}" for i in range(1, 7)]
RELAY = "Listening Relay"
SPANS = "Service Tethers"
POWER = "Relay Power Lines"
STONE = [
    "Veil_Slate_V3_Calm",
    "Midnight / fracture wall",
    "Contact / deep slate",
    "Ridge break / fresh strip",
]
ACID = np.array([172, 245, 73])
SPAN_ROLES = (
    "Arc / insulated power carrier",
    "Arc / luminous signal core",
    "Signal terminal /",
    "Signal carrier /",
)
SOLIDS = SITES + WILD + [RELAY]
GROUPS = SOLIDS + [SPANS, POWER]
SIDE = 2048
PADDING = 6


def title(group):
    return group.replace("Wild / drift block", "Drift Block").replace("_", " ")


def rgb(linear):
    linear = np.clip(np.asarray(linear), 0, 1)
    return np.uint8(
        np.round(
            255
            * np.where(
                linear <= 0.0031308, 12.92 * linear, 1.055 * linear ** (1 / 2.4) - 0.055
            )
        )
    )


def values(elements, prop, columns, dtype):
    data = np.empty(len(elements) * columns, dtype=dtype)
    elements.foreach_get(prop, data)
    return data.reshape(-1, columns)


def read_mesh(me):
    me.calc_loop_triangles()
    tris = me.loop_triangles
    uv = me.uv_layers.active
    return (
        values(me.vertices, "co", 3, "f"),
        values(tris, "vertices", 3, "i"),
        values(tris, "material_index", 1, "i").ravel(),
        values(uv.data, "uv", 2, "f")[values(tris, "loops", 3, "i")] if uv else None,
    )


def transform(vertices, matrix):
    mat = np.asarray(matrix)
    return vertices @ mat[:3, :3].T + mat[:3, 3]


def intersecting_spurs(site):
    bed = bpy.data.objects[site + " / cleaved bedrock"]

    def tree(o):
        return BVHTree.FromPolygons(
            [o.matrix_world @ v.co for v in o.data.vertices],
            [p.vertices[:] for p in o.data.polygons],
        )

    rock = tree(bed)
    result = set()
    for o in bpy.data.collections[site].objects:
        if "attached_spurs" in o.name:
            hit = rock.overlap(tree(o))
            centre = o.matrix_world.translation
            point, normal, _, _ = rock.find_nearest(centre)
            if hit or (centre - point).dot(normal) < 0:
                result.add(o.name)
    return result


def inventory():
    owners, debris, pivots = {}, [], {}
    beds = set()
    for site in SITES:
        fused = intersecting_spurs(site)
        pivots[site] = np.array(
            [*bpy.data.objects[site + " / cleaved bedrock"].location.xy, 0.0]
        )
        for col in (site, site + " / fittings", "V4 / " + site):
            for o in bpy.data.collections[col].objects:
                if any(
                    w in o.name
                    for w in ("half_calved", "trailing_shards", "fine_rubble")
                ) or ("attached_spurs" in o.name and o.name not in fused):
                    debris.append(o)
                elif "ListeningRelay" in o.name:
                    owners[o.name] = RELAY
                    pivots[RELAY] = np.array(o.location)
                elif o.name.startswith(SPAN_ROLES):
                    owners[o.name] = POWER
                else:
                    owners[o.name] = site
                    if o.type == "MESH" and any(
                        s.material and s.material.name in STONE
                        for s in o.material_slots
                    ):
                        beds.add(o.name)
    for o in bpy.data.collections["Independent drift blocks"].objects:
        if "ejecta" in o.name:
            debris.append(o)
        else:
            owners[o.name] = o.name
            pivots[o.name] = np.array(o.location)
            beds.add(o.name)
    for o in bpy.data.collections["V4 / sector services"].objects:
        owners[o.name] = next(g for g in WILD if o.name.startswith(g))
    for o in bpy.data.collections["Inter-rock tethers"].objects:
        owners[o.name] = SPANS
    return owners, beds, debris, pivots


def parts(owners):
    seen = set()
    result = defaultdict(list)
    dg = bpy.context.evaluated_depsgraph_get()
    # Capture evaluated placements before creating any export objects in the scene.
    for inst in dg.object_instances:
        o = inst.object
        if inst.is_instance and not inst.parent.original.instance_collection:
            continue
        parent = inst.parent.original if inst.is_instance else o.original
        if (
            parent.name in owners
            and o.type in ("MESH", "CURVE")
            and not o.original.hide_render
        ):
            key = (
                parent.name,
                o.original.name,
                np.asarray(inst.matrix_world).tobytes(),
            )
            if key in seen:
                continue
            seen.add(key)
            result[owners[parent.name]].append(
                (o.original, parent, inst.matrix_world.copy())
            )
    return result


@lru_cache(None)
def geometry(o):
    dg = bpy.context.evaluated_depsgraph_get()
    evaluated = o.evaluated_get(dg)
    if o.type == "MESH" and " original " in o.name and len(o.data.polygons) > 6000:
        return reduced_ship(o.data)
    mesh = evaluated.to_mesh()
    try:
        return read_mesh(mesh)
    finally:
        evaluated.to_mesh_clear()


@lru_cache(None)
def reduced_ship(data):
    tmp = bpy.data.objects.new("Berth mesh reduction", data)
    bpy.context.scene.collection.objects.link(tmp)
    mod = tmp.modifiers.new("Flight distance silhouette", "DECIMATE")
    mod.ratio = 0.025 if "canopy" in data.name.lower() else 0.08
    dg = bpy.context.evaluated_depsgraph_get()
    obj = tmp.evaluated_get(dg)
    me = obj.to_mesh()
    buffers = read_mesh(me)
    obj.to_mesh_clear()
    bpy.data.objects.remove(tmp, do_unlink=True)
    return buffers


def flight_slice(vertices, faces):
    tri = np.asarray(vertices, dtype="d")[faces]
    cross = tri[(tri[:, :, 2].min(1) < 0) & (tri[:, :, 2].max(1) >= 0)]
    segments = []
    for t in cross:
        pts = []
        for a, b in zip(t, np.roll(t, -1, axis=0)):
            if (a[2] < 0) != (b[2] < 0):
                pts.append(a[:2] + (b[:2] - a[:2]) * a[2] / (a[2] - b[2]))
        if len(pts) == 2 and np.linalg.norm(pts[0] - pts[1]) > 1e-8:
            segments.append(pts)
    if not segments:
        return Polygon()
    lines = sh.linestrings(np.round(segments, 5))
    return sh.build_area(sh.union_all(lines))


def convex_pieces(outline):
    # Simplification trims sub-unit cleavage. Keep disconnected islands separate when merging.
    shapes = [p for p in sh.get_parts(outline.simplify(0.33)) if p.area > 0.10]
    pieces = [
        t for p in shapes for t in sh.get_parts(sh.constrained_delaunay_triangles(p))
    ]
    import heapq

    active = dict(enumerate(pieces))
    next_id = len(active)
    queue = []

    def offer(i, j):
        a, b = active[i], active[j]
        distance = a.distance(b)
        hull = sh.union_all([a, b]).convex_hull
        cost = hull.area - a.area - b.area + a.intersection(b).area + 3 * distance**2
        heapq.heappush(queue, (round(cost, 8), i, j, hull))

    for i in active:
        for j in range(i):
            if active[i].distance(active[j]) < 0.001:
                offer(i, j)
    while len(active) > 2:
        if not queue:
            if len(active) <= 10:
                break
            ids = list(active)
            for k, i in enumerate(ids):
                for j in ids[:k]:
                    offer(i, j)
        cost, i, j, hull = heapq.heappop(queue)
        if i not in active or j not in active:
            continue
        if cost > 0.04 and len(active) <= 10:
            break
        del active[i], active[j]
        active[next_id] = hull
        for j in active:
            if j != next_id and hull.distance(active[j]) < 0.001:
                offer(next_id, j)
        next_id += 1
    pieces = list(active.values())
    if len(pieces) == 1:
        p = pieces[0]
        from shapely.ops import split
        from shapely.geometry import LineString

        x = p.centroid.x
        pieces = list(split(p, LineString([(x, -500), (x, 500)])).geoms)
    assert 2 <= len(pieces) <= 10
    from shapely.affinity import rotate

    @lru_cache(None)
    def best_cut(shape):
        best = (0, None)
        for angle in range(0, 180, 15):
            rotated = rotate(shape, angle, origin=(0, 0))
            x0, y0, x1, y1 = rotated.bounds
            for x in np.linspace(x0, x1, 15)[1:-1]:
                left = sh.clip_by_rect(rotated, x0 - 1, y0 - 1, x, y1 + 1)
                right = sh.clip_by_rect(rotated, x, y0 - 1, x1 + 1, y1 + 1)
                if left.is_empty or right.is_empty:
                    continue
                gain = (
                    shape.convex_hull.area
                    - left.convex_hull.area
                    - right.convex_hull.area
                )
                if gain > best[0]:
                    best = (
                        gain,
                        [rotate(p, -angle, origin=(0, 0)) for p in (left, right)],
                    )
        return best

    # Broad indivisible islands can hide the channel between matching plates.
    if sh.union_all(pieces).difference(outline).area > outline.area * 0.055:
        alternate = [sh.union_all(shapes)]
        while len(alternate) < 10:
            candidates = [
                (*best_cut(p), i)
                for i, p in enumerate(alternate)
                if p.convex_hull.area - p.area > 0.1
            ]
            if not candidates:
                break
            gain, pair, i = max(candidates, key=lambda c: c[0])
            if gain < 0.025:
                break
            alternate[i : i + 1] = pair
        new = [p.convex_hull for p in alternate]
        if (
            len(new) >= 2
            and sh.union_all(new).symmetric_difference(outline).area
            < sh.union_all(pieces).symmetric_difference(outline).area
        ):
            pieces = new
    return [orient(p, sign=1) for p in pieces]


def collisions(groups, beds):
    outlines, pieces = {}, {}
    for key in SOLIDS:
        sections = []
        for o, parent, mat in groups[key]:
            if o.name not in beds and key != RELAY:
                continue
            verts, tris, _, _ = geometry(o)
            world = transform(verts, mat)
            shape = flight_slice(world, tris)
            if not shape.is_empty:
                sections.append(shape)
        outline = sh.union_all(sections)
        if outline.is_empty:
            raise ValueError(f"No flight-plane intersection on {key}")
        outlines[key] = outline
        pieces[key] = convex_pieces(outline)
        print("SECTION", key, round(outline.area, 2), len(pieces[key]), flush=True)
    return outlines, pieces


def pixel_image(img):
    buf = np.empty(len(img.pixels), np.float32)
    img.pixels.foreach_get(buf)
    return Image.fromarray(rgb(buf.reshape(img.size[1], img.size[0], 4)[::-1, :, :3]))


def face_ink(name):
    if any(
        w in name.lower()
        for w in ("recess", "gasket", "rubber", "sealing", "inset", "fracture wall")
    ):
        return 145
    return 215 if name == STONE[2] else 0


def glows(mat, obj, parent):
    if parent.get("berth_state", "").startswith(("Cold", "Vacant")):
        return False
    if mat.startswith("Online /"):
        return True
    if parent.get("berth_state", "").startswith("Live"):
        return (
            "telltale" in obj.lower() and "socket" not in obj.lower()
        ) or "original Cores" in obj
    if mat == "V4 / powered line ACF549":
        return True
    if "Tap status" in obj:
        return False
    if mat in (
        "V4 / exposed ore",
        "V4 / shaded olivine",
        "Mineral / exposed olivine",
        "Mineral / olivine cleavage",
        "Mineral / shaded fracture",
    ):
        return True
    if "VeinSiphon" in parent.name:
        return mat.startswith("Pulse") and any(
            s in obj.lower() for s in ("beam", "halo", "core")
        )
    return mat.startswith("Pulse") and (
        "Hub" in parent.name and "witness" in obj.lower()
    )


class Paint:
    def __init__(self):
        self.base = Image.new("RGB", (SIDE, SIDE))
        self.ink = Image.new("L", (SIDE, SIDE))
        self.emission = Image.new("RGB", (SIDE, SIDE))
        self.regions = {}
        self.swatches = {}
        self.brush = (
            pixel_image(bpy.data.images["Gunmetal_brush.png"])
            .convert("L")
            .resize((64, 64))
        )
        for index, ship in enumerate(("Minion", "Rival")):
            rect = (index * 512 + 6, 1542, index * 512 + 506, 2042)
            source = pixel_image(bpy.data.images[f"Nightshade{ship} paint.png"]).resize(
                (500, 500), Image.Resampling.LANCZOS
            )
            name = f"Online / {ship} illuminated livery"
            self.regions[name] = rect
            self.base.paste(source, rect)
            px = np.asarray(source) / 255.0
            strength = np.clip((px[:, :, 1] ** 2.2 - px[:, :, 2] ** 2.2) * 4, 0, 1)
            self.emission.paste(
                Image.fromarray(np.uint8(strength[:, :, None] * ACID)), rect
            )
            self.ink.paste(
                Image.fromarray(
                    np.uint8(np.clip((0.14 - px.max(2)) / 0.14, 0, 1) * 130)
                ),
                rect,
            )

    def swatch(self, mat, glow):
        key = (mat.name, glow)
        if key not in self.swatches:
            i = len(self.swatches)
            if i >= 128:
                raise ValueError("Paint swatch bank full")
            x, y = 1024 + (i % 16) * 64, 1536 + (i // 16) * 64
            shader = (
                mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
            )
            lin = (
                shader.inputs["Base Color"].default_value[:3]
                if shader
                else mat.diffuse_color[:3]
            )
            colour = rgb(lin)
            if mat.name == "V4 / powered line ACF549":
                colour = ACID
            strength = (
                0.12
                if mat.node_tree
                and any(n.type == "TEX_IMAGE" for n in mat.node_tree.nodes)
                else 0.035
            )
            pigment = colour * (
                1 + strength * (np.asarray(self.brush)[:, :, None] / 127.5 - 1)
            )
            self.base.paste(Image.fromarray(np.uint8(np.clip(pigment, 0, 255))), (x, y))
            self.ink.paste(face_ink(mat.name), (x, y, x + 64, y + 64))
            if glow:
                self.emission.paste(tuple(ACID), (x, y, x + 64, y + 64))
            self.swatches[key] = (x + 7, y + 7, x + 57, y + 57)
        return self.swatches[key]

    def geology(self, group, items):
        chunks = [(v, t, mi, slots) for v, t, mi, slots in items if len(t)]
        pts = np.concatenate([v for v, _, _, _ in chunks])
        i = SOLIDS.index(group)
        x, y = (i % 4) * 512, (i // 4) * 306
        lo, hi = pts[:, :2].min(0) - 0.35, pts[:, :2].max(0) + 0.35
        factor = min(498 / (hi[0] - lo[0]), 292 / (hi[1] - lo[1]))
        rect = (
            x + 7,
            y + 7,
            x + 7 + (hi[0] - lo[0]) * factor,
            y + 7 + (hi[1] - lo[1]) * factor,
        )

        def project(v):
            return np.stack(
                (
                    rect[0] + (v[..., 0] - lo[0]) * factor,
                    rect[3] - (v[..., 1] - lo[1]) * factor,
                ),
                axis=-1,
            )

        triangles, roles = [], []
        for v, t, mi, slots in chunks:
            triangles.extend(v[t])
            roles.extend(STONE.index(slots[k].name) for k in mi)
        triangle = np.array(triangles)
        projected = project(triangle)
        n = np.cross(triangle[:, 1] - triangle[:, 0], triangle[:, 2] - triangle[:, 0])
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        heights = triangle[:, :, 2].mean(1)
        palette = np.array([[54, 48, 75], [42, 37, 59], [31, 26, 44], [72, 65, 89]])
        base, ink = ImageDraw.Draw(self.base), ImageDraw.Draw(self.ink)
        # Shared concave edges mark real slate fissures across the source's split vertices.
        edge_lookup = {}
        ink_edges = defaultdict(list)
        for j, tri in enumerate(triangle):
            if n[j, 2] < 0.12:
                continue
            for edge in range(3):
                k = (edge + 1) % 3
                key = tuple(sorted((tuple(tri[edge].round(4)), tuple(tri[k].round(4)))))
                prev = edge_lookup.get(key)
                if prev is None:
                    edge_lookup[key] = (j, edge)
                    continue
                other, outer = prev
                if (
                    n[j] @ n[other] < 0.91
                    and (tri[(edge + 2) % 3] - tri[edge]) @ n[other] > 0.035
                ):
                    ink_edges[j].append(edge)
                    ink_edges[other].append(outer)
        for idx in np.argsort(heights):
            face = [tuple(p) for p in projected[idx]]
            role = roles[idx]
            light = 0.92 + 0.20 * n[idx, 2] - 0.115 * n[idx, 0] + 0.08 * n[idx, 1]
            base.polygon(face, fill=tuple(np.uint8(palette[role] * light)))
            ink.polygon(
                face, fill=int([8, 98, 183, 22][role] + 20 * (1 - abs(n[idx, 2])))
            )
            for edge in ink_edges.get(idx, ()):
                ink.line((face[edge], face[(edge + 1) % 3]), fill=135, width=1)
        patch = np.array(self.base.crop((x, y, x + 512, y + 306)), dtype=float)
        yy, xx = np.mgrid[:306, :512]
        bedding = np.sin(0.51 * yy + 0.026 * xx + 1.3 * np.sin(xx * 0.047)) + np.sin(
            0.12 * yy + 0.028 * xx
        )
        patch *= 1 + 0.023 * bedding[:, :, None]
        self.base.paste(Image.fromarray(np.uint8(np.clip(patch, 0, 255))), (x, y))
        return lambda v: project(v) / SIDE * [1, -1] + [0, 1]

    def save(self):
        for suffix, im in [
            ("Base", self.base),
            ("Ink", self.ink),
            ("Emission", self.emission),
        ]:
            im.save(DEST / "Solid" / f"Veil_{suffix}.png")


def map_rect(uv, rect):
    x, y, r, b = rect
    return (uv * [r - x, b - y] + [x, SIDE - b]) / SIDE


def mesh_object(name, v, t, uv=None):
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set(
        "co", np.ascontiguousarray(v[:, [0, 2, 1]] * [-1, 1, 1], dtype="f").ravel()
    )
    mesh.loops.add(t.size)
    mesh.loops.foreach_set("vertex_index", np.ascontiguousarray(t, dtype="i").ravel())
    mesh.polygons.add(len(t))
    mesh.polygons.foreach_set("loop_start", np.arange(0, t.size, 3, dtype="i"))
    mesh.update(calc_edges=True)
    if uv is not None:
        layer = mesh.uv_layers.new(name="PaintUV", do_init=False)
        layer.data.foreach_set("uv", np.ascontiguousarray(uv, dtype="f").ravel())
        mesh.materials.append(bpy.data.materials["Veil Paint"])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def export_fbx(objects, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(path),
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
    for o in objects:
        mesh = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(mesh)


def submerge_services(parts):
    strands = []
    for o, _, mat in parts:
        if o.type == "CURVE" and not o.name.startswith("Tether /"):
            points = np.asarray([p.co[:3] for p in o.data.splines[0].points])
            strands.append((o.name, transform(points, mat)))
    assert len(strands) == 8

    def place(o, world):
        mid = world[:, :2].mean(0)
        _, line = min(
            strands,
            key=lambda a: (
                0
                if a[0] == o.name
                else 1 + np.linalg.norm(a[1][:, :2] - mid, axis=1).min()
            ),
        )
        delta = line[-1, :2] - line[0, :2]
        length = np.linalg.norm(delta)
        t = np.clip((world[:, :2] - line[0, :2]) @ delta / length**2, 0, 1)
        along = np.clip((line[:, :2] - line[0, :2]) @ delta / length**2, 0, 1)
        z = np.interp(t, along, line[:, 2])
        drop = np.maximum(0, z + 0.65 + 1.5 * np.sin(np.pi * t))
        taper = np.minimum(1, np.minimum(t, 1 - t) * length / 1.25)
        world[:, 2] -= drop * taper

    return place


def visual(group, parts, pivot, paint):
    meshes = []
    lower = submerge_services(parts) if group == SPANS else None
    geology = []
    for o, parent, mat in parts:
        verts, faces, indices, src_uv = geometry(o)
        if not len(faces):
            continue
        slots = [s.material for s in o.material_slots]
        keep = np.array([bool(m and "Ignore inverted" not in m.name) for m in slots])
        if not len(keep) or not keep[indices].any():
            continue
        visible = keep[indices]
        faces, indices = faces[visible], indices[visible]
        if src_uv is not None:
            src_uv = src_uv[visible]
        world = transform(verts, mat)
        if lower:
            lower(o, world)
        if mat.to_3x3().determinant() < 0:
            faces = faces[:, ::-1]
            if src_uv is not None:
                src_uv = src_uv[:, ::-1]
        is_stone = all(slots[i].name in STONE for i in np.unique(indices))
        if is_stone:
            geology.append((world, faces, indices, slots))
        meshes.append((world, faces, indices, src_uv, slots, o, parent, is_stone))
    geo_uv = paint.geology(group, geology) if geology else None
    points = []
    triangles = []
    uvs = []
    count = 0
    for world, faces, indices, src_uv, slots, o, parent, is_stone in meshes:
        uv = np.empty((*faces.shape, 2), "f")
        if is_stone:
            uv[:] = geo_uv(world[faces])
        else:
            if src_uv is None:
                span = np.maximum(world.max(0) - world.min(0), 1e-6)
                src_uv = ((world - world.min(0)) / span)[faces, :2]
            for i in np.unique(indices):
                mat = slots[i]
                glow = glows(mat.name, o.name, parent)
                mask = indices == i
                rect = paint.regions.get(mat.name) or paint.swatch(mat, glow)
                uv[mask] = map_rect(np.clip(src_uv[mask], 0, 1), rect)
                if parent.get("berth_state", "").startswith("Cold"):
                    assert not glow and mat.name not in paint.regions
        points.append(world - pivot)
        triangles.append(faces + count)
        uvs.append(uv)
        count += len(world)
    v, t = np.concatenate(points), np.concatenate(triangles)
    tri = v[t]
    keep = (
        np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1)
        > 1e-10
    )
    t, uv = t[keep], np.concatenate(uvs)[keep]
    # Native FBX import discards coincident faces that reuse the same vertex indices.
    _, first = np.unique(np.sort(t, axis=1), axis=0, return_index=True)
    retained = np.sort(first)
    t, uv = t[retained], uv[retained]
    used, inv = np.unique(t, return_inverse=True)
    return mesh_object(title(group), v[used], inv.reshape(-1, 3), uv), len(t)


def prism(group, i, shape, pivot):
    xy = np.array(shape.exterior.coords[:-1]) - pivot[:2]
    n = len(xy)
    assert 4 * n - 4 <= 200
    v = np.vstack([np.column_stack((xy, np.full(n, z - pivot[2]))) for z in (-4, 4)])
    tris = []
    for j in range(1, n - 1):
        tris.extend([(0, j + 1, j), (n, n + j, n + j + 1)])
    for j in range(n):
        k = (j + 1) % n
        tris.extend([(j, k, k + n), (j, k + n, j + n)])
    return mesh_object(f"{title(group)} Hull {i:02}", v, np.asarray(tris))


def sprite_filename(index):
    return f"Slate {['Blade', 'Shelf', 'Wedge', 'Shard', 'Block', 'Spur', 'Flake'][index]}.png"


def render_sprites():
    stock = {}
    for o in bpy.data.collections["BG_Layer1_NearDeep"].objects:
        if o.type == "MESH":
            stock[int(re.search(r"stock (\d+)", o.data.name)[1])] = o
    for index, o in sorted(stock.items()):
        v, t, mi, _ = geometry(o)
        v = v * np.array([1, 0.46, 0.35])
        screen = v[:, :2] * [990, -990] + 512
        tri = v[t]
        normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
        lamp = np.array([-0.46, 0.46, 0.76])
        colour = np.array([rgb(m.diffuse_color[:3]) for m in o.data.materials])
        im = Image.new("RGBA", (1024, 1024))
        pen = ImageDraw.Draw(im)
        for j in np.argsort(tri[:, :, 2].mean(1)):
            light = 0.77 + 0.55 * max(0, normal[j] @ lamp)
            col = tuple(np.uint8(np.clip(colour[mi[j]] * light, 0, 255))) + (255,)
            pen.polygon([tuple(q) for q in screen[t[j]]], fill=col)
        im.resize((512, 512), Image.Resampling.LANCZOS).save(
            DEST / "Sprites" / sprite_filename(index)
        )
    assert len(stock) == 7


def rounded(value):
    return np.asarray(value, dtype=float).round(5).tolist()


def rock_clusters(rocks, layer):
    # Recover the original scatter batches from their ordered members and scale/offset bounds.
    @lru_cache(None)
    def batches(i, remaining):
        if i == len(rocks):
            return () if remaining == 0 else None
        if remaining <= 0:
            return None
        head = rocks[i]
        lo, hi = 6 * (1 + layer * 0.12), 16 * (1 + layer * 0.12)
        if not lo - 0.001 <= head.scale.x <= hi + 0.001:
            return None
        for n in (2, 3, 4, 5, 1):
            if i + n > len(rocks) or (n == 1 and i + n != len(rocks)):
                continue
            if not all(
                2.3 * k - 0.001 <= o.location.x - head.location.x <= 5.1 * k + 0.001
                and -0.9 * k - 0.001
                <= o.location.y - head.location.y
                <= 3.7 * k + 0.001
                and 0.18 - 0.001 <= o.scale.x / head.scale.x <= 0.68 + 0.001
                for k, o in enumerate(rocks[i + 1 : i + n], 1)
            ):
                continue
            tail = batches(i + n, remaining - 1)
            if tail is not None:
                return (n,) + tail
        return None

    return batches(0, (27, 30, 46)[layer])


def parallax(start):
    layers = []
    for layer, col in enumerate(
        sorted(c for c in bpy.data.collections.keys() if c.startswith("BG_Layer"))
    ):
        rocks = sorted(
            (o for o in bpy.data.collections[col].objects if o.type == "MESH"),
            key=lambda o: o.name,
        )
        depth = (0.18, 0.39, 0.62)[layer]
        clusters, placements = [], []
        sizes = rock_clusters(rocks, layer)
        assert sizes is not None, col
        offset = 0
        for n in sizes:
            cluster = rocks[offset : offset + n]
            p = np.array([o.location[:2] for o in cluster]) - start
            ctr = p.mean(0)
            lengths = [o.scale.x for o in cluster]
            clusters.append(
                dict(
                    center=rounded(ctr),
                    radius=round(np.linalg.norm(p - ctr, axis=1).max(), 5),
                    count=n,
                    depth=depth,
                    size=rounded([min(lengths), max(lengths)]),
                )
            )
            for o, where in zip(cluster, p):
                i = int(re.search(r"stock (\d+)", o.data.name)[1])
                placements.append(
                    dict(
                        sprite="Sprites/" + sprite_filename(i),
                        position=rounded(where),
                        depth=depth,
                        size=round(o.scale.x, 5),
                        roll=round(math.degrees(o.rotation_euler.z), 5),
                        source_scale=rounded(o.scale),
                        unity_z=round(-o.location.z, 5),
                    )
                )
            offset += n
        palette = [
            rgb(bpy.data.materials[col + f" / {i}"].diffuse_color[:3]).tolist()
            for i in range(3)
        ]
        layers.append(
            dict(
                name=col,
                depth=depth,
                palette_srgb=palette,
                clusters=clusters,
                rocks=placements,
            )
        )
    return layers


def station_sites(hulls):
    field = sh.union_all([p for pieces in hulls.values() for p in pieces])
    hint = bpy.data.objects["SW_Hint / cleaved bedrock"].location

    def choose(target, radius, clearance, condition):
        pts = [
            (x, y)
            for x in range(target[0] - radius, target[0] + radius + 1)
            for y in range(target[1] - radius, target[1] + radius + 1)
            if condition(x, y)
        ]
        d = sh.distance(sh.points(pts), field)
        eligible = [p for p, c in zip(pts, d) if c >= clearance]
        if not eligible:
            raise ValueError(f"No clear site near {target}")
        return np.array(min(eligible, key=lambda p: math.dist(p, target)))

    start = choose(
        (-135, -111), 12, 25, lambda x, y: x < hint.x - 2 and y < hint.y - 15
    )
    sites = {"Start": start}
    sites["SW repair"] = choose((-69, -99), 25, 24, lambda x, y: True)
    sites["Mod station"] = choose(
        (-100, -43),
        80,
        24,
        lambda x, y: (
            79 <= math.dist(start, (x, y)) <= 81
            and math.dist(sites["SW repair"], (x, y)) >= 30
        ),
    )
    sites["North repair"] = choose((-65, 27), 23, 24, lambda x, y: True)
    sites["Armory"] = choose((40, 27), 25, 24, lambda x, y: True)
    sites["Jump gate"] = choose((149, 125), 30, 24, lambda x, y: x > 119 and y > 96)
    clear = {k: round(field.distance(Point(v)), 5) for k, v in sites.items()}
    pocket = Point(bpy.data.objects["Arc_Cliff / ListeningRelay 04"].location[:2])
    rocks = sh.union_all([p for key in SITES + WILD for p in hulls[key]])
    diameter = 2 * pocket.distance(rocks)
    assert diameter >= 25, diameter
    return start, sites, clear, diameter


def layout_diagram(hulls, outlines, sites, clear, filename):
    im = Image.new("RGB", (1520, 1080), "#111622")
    d = ImageDraw.Draw(im)

    def font(size):
        try:
            return ImageFont.truetype("arial.ttf", size)
        except OSError:
            return ImageFont.load_default(size=size)

    def xy(p):
        return (62 + (p[0] + 210) * 3.28, 80 + (151 - p[1]) * 3.05)

    d.text(
        (36, 20),
        "Veil sector   /   Flight-plane collision",
        font=font(27),
        fill="#f5f1ff",
    )
    for group in SOLIDS:
        for p in hulls[group]:
            d.polygon(
                [xy(v) for v in p.exterior.coords],
                fill="#45415d",
                outline="#cab6ec",
                width=2,
            )
        for p in sh.get_parts(outlines[group]):
            if p.geom_type == "Polygon":
                d.line([xy(v) for v in p.exterior.coords], fill="#79afb0", width=1)
        q = sh.union_all(hulls[group]).centroid
        d.text(
            xy((q.x, q.y)),
            title(group),
            font=font(13),
            anchor="mm",
            fill="white",
            stroke_width=2,
            stroke_fill="#252433",
        )
    for name, p in sites.items():
        x, y = xy(p)
        r = clear[name]
        d.ellipse(
            (x - r * 3.28, y - r * 3.05, x + r * 3.28, y + r * 3.05),
            outline="#77963c",
            width=2,
        )
        if name == "Start":
            d.line((x, y, x, y - 25), fill="#b5fa68", width=3)
            d.polygon([(x, y - 31), (x - 4, y - 23), (x + 4, y - 23)], fill="#b5fa68")
        label = "Start (0, 0)" if name == "Start" else name
        d.ellipse((x - 4, y - 4, x + 4, y + 4), fill="#b5fa68")
        d.text(
            (x, y + 7),
            f"{label}  {r:.1f} u",
            anchor="mt",
            font=font(15),
            fill="#dcffb4",
            stroke_width=2,
            stroke_fill="#111622",
        )
    d.text(
        (36, 1031),
        "North up     |     Violet convex hulls     |     Teal source mesh at Z = 0     |     Green clearance to nearest hull",
        font=font(17),
        fill="#d3cfe0",
    )
    im.save(filename)


def import_settings():
    shoal = ASSETS / "Shoal"

    def meta(path, reference):
        ref = Path(str(reference) + ".meta").read_text()
        dest = Path(str(path) + ".meta")
        old = dest.read_text() if dest.exists() else None
        guid = (
            re.search(r"^guid: (\w+)", old, re.M)[1]
            if old
            else uuid.uuid5(
                uuid.NAMESPACE_URL, "astronomical/" + path.relative_to(ROOT).as_posix()
            ).hex
        )
        ref = re.sub(r"^guid: \w+", f"guid: {guid}", ref, count=1, flags=re.M)
        if path.name == "Veil_Emission.png":
            # A coarse shared mip would lend active-ship emission to dormant swatches.
            ref = ref.replace("enableMipMap: 1", "enableMipMap: 0")
        dest.write_text(ref, encoding="utf-8")
        return guid

    for folder in (DEST, DEST / "Solid", DEST / "Sprites", DEST / "Tethers"):
        meta(folder, shoal / "Solid")
    material = (
        (shoal / "Solid/Shoal Solid.mat")
        .read_text()
        .replace("m_Name: Shoal Solid", "m_Name: Veil Paint")
    )
    for name, basename in [
        ("Base", "Pigment"),
        ("Ink", "Ink"),
        ("Emission", "Indicators"),
    ]:
        reference = shoal / f"Solid/Solid {basename}.png"
        guid = meta(DEST / f"Solid/Veil_{name}.png", reference)
        old = re.search(
            r"^guid: (\w+)", Path(str(reference) + ".meta").read_text(), re.M
        )[1]
        material = material.replace(old, guid)
    matfile = DEST / "Solid/Veil Paint.mat"
    matfile.write_text(material, encoding="utf8")
    paint_guid = meta(matfile, shoal / "Solid/Shoal Solid.mat")
    for f in sorted(DEST.rglob("*.fbx")):
        collision = f.stem.endswith(" Collision")
        ref = shoal / (
            "Solid/Bastioned Bow Collision.fbx"
            if collision
            else "Solid/Bastioned Bow.fbx"
        )
        meta(f, ref)
        if not collision:
            sidecar = Path(str(f) + ".meta")
            sidecar.write_text(
                sidecar.read_text().replace(
                    "  externalObjects: {}",
                    "  externalObjects:\n  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: Veil Paint\n    second: {fileID: 2100000, guid: "
                    + paint_guid
                    + ", type: 2}",
                ),
                encoding="utf8",
            )
    for f in (DEST / "Sprites").glob("*.png"):
        meta(f, shoal / "Capital Warship/Sprites/Wreck Hull.png")


def run():
    if Path(bpy.data.filepath).resolve() != SOURCE:
        bpy.ops.wm.open_mainfile(filepath=str(SOURCE))
    assert all(i.packed_file for i in bpy.data.images if i.source == "FILE")
    for sub in ["Solid", "Tethers", "Sprites"]:
        (DEST / sub).mkdir(parents=True, exist_ok=True)
    owners, beds, debris, pivots = inventory()
    groups = parts(owners)
    outlines, hulls = collisions(groups, beds)
    start, sites, clear, diameter = station_sites(hulls)
    paint = Paint()
    bpy.data.materials.new("Veil Paint")
    shift = np.array([*start, 0])
    layout = dict(
        blender_to_unity="(x + offset_x, y + offset_y, -z)",
        offset_x=int(-start[0]),
        offset_y=int(-start[1]),
        start_point=[0, 0],
        start_heading=[0, 1],
        repair_stations=[
            rounded(sites[k] - start) for k in ("SW repair", "North repair")
        ],
        mod_station=rounded(sites["Mod station"] - start),
        armory=rounded(sites["Armory"] - start),
        jump_gate=rounded(sites["Jump gate"] - start),
        parallax_tint=[1, 1, 1, 1],
        parallax_haze=[0.56, 0.88, 0.69, 1],
        clearance_world_units=clear,
        listening_pocket_rock_clear_diameter=round(diameter, 5),
        formations=[],
        tethers=[],
    )
    for group in GROUPS:
        folder = "Solid" if group in SOLIDS else "Tethers"
        if group not in pivots:
            cloud = np.concatenate(
                [transform(geometry(o)[0], m) for o, _, m in groups[group]]
            )
            pivots[group] = (cloud.min(0) + cloud.max(0)) * 0.5
        pivot = pivots[group]
        obj, count = visual(group, groups[group], pivot, paint)
        path = f"{folder}/{title(group)}.fbx"
        export_fbx([obj], DEST / path)
        record = dict(
            id=group,
            visual=path,
            position=rounded((pivot - shift) * [1, 1, -1]),
            triangles=count,
        )
        if group in SOLIDS:
            coll = f"Solid/{title(group)} Collision.fbx"
            objs = [prism(group, i, p, pivot) for i, p in enumerate(hulls[group], 1)]
            record.update(
                collision=coll, hull_triangles=[len(o.data.polygons) for o in objs]
            )
            export_fbx(objs, DEST / coll)
            layout["formations"].append(record)
        else:
            record["strands"] = 8 if group == SPANS else 2
            layout["tethers"].append(record)
        print("EXPORTED", group, count, flush=True)
    paint.save()
    collision = sh.union_all([p for pieces in hulls.values() for p in pieces])
    loose = []
    for o in debris:
        verts = transform(geometry(o)[0], o.matrix_world)
        center = np.array(o.location[:2])
        rad = np.linalg.norm(verts[:, :2] - center, axis=1).max()
        clearance = collision.distance(Point(center))
        if clearance == 0:
            continue
        loose.append(
            dict(
                id=o.name,
                x=round(center[0] - start[0], 5),
                y=round(center[1] - start[1], 5),
                radius=round(rad, 5),
                solid_clearance=round(clearance, 5),
                scale=rounded(o.scale),
                rot_z=round(math.degrees(o.rotation_euler.z), 5),
            )
        )
    layout["small_floating_rocks"] = loose
    layout["berths"] = [
        dict(
            host=o.name.split(" / ")[0],
            state=o["berth_state"],
            position=rounded((np.array(o.location) - shift) * [1, 1, -1]),
        )
        for o in bpy.context.scene.objects
        if "berth_state" in o
    ]
    layout["parallax_layers"] = parallax(start)
    render_sprites()
    import_settings()
    (ART / "veil_sector_layout.json").write_text(
        json.dumps(layout, indent=2, allow_nan=False) + "\n", encoding="utf8"
    )
    opt.diagram.parent.mkdir(parents=True, exist_ok=True)
    layout_diagram(hulls, outlines, sites, clear, opt.diagram)


if __name__ == "__main__":
    run()
