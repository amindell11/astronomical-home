"""Builds the Veil's seven loose field rocks and exports each as painted, drawing and contour FBXs.

Run headless:  blender -b --factory-startup -P build_veil_field_rocks.py -- <out-dir> [--blend <path>] [rock-names...]

Each rock is a hand-placed convex envelope of blue slate, split along one cleavage direction into plates
and across by a few oblique joints, the same fracture language as the Listening Cliff's Far Face. Every
cell's rim is pulled back from the planes it was split on, so neighbours meet at a closed V cleft instead
of a gap; cells then slide along the cleavage and lose a corner or two to chips.

Relief. Whole plates slide past each other in the cleavage plane (overhanging ledges, contacts stay shut),
and the outer face of each column between joints is stepped down by its own height along a slightly tilted
plane (a riser at every joint, terraces that face apart and catch light at different tumbles). A few long
sharp outer edges are chamfered into flat light-catching strips. All of it is real geometry; each rock's
"overhang", "terrace" and "bevels" numbers set how hard it is worked, by silhouette.

  Veil Splinter  - a long tapering blade of three plates with a snapped butt end.
  Veil Wedge     - a calved wedge: a thick heel thinning to a sharp lip, cleavage crossing its top.
  Veil Chunk     - a heavy broken lump with a deep cleft half-splitting it into two masses.
  Veil Fan       - a broad, thin, ragged shale fan: thin plates fanned apart, ribs split from a narrow root.
  Veil Saddle    - a long block notched down in the middle and stepped at one end.
  Veil Lobes     - two blunt rounded lobes, offset in plan and height, pinched at a deep waist.
  Veil Boulder   - a compact equant boulder, one side spalled away in big scars, the other weathered.

Each rock has 1024-square pigment, tangent normal and linear finish mask atlases (R = satin coverage).
Gentle per-plate curvature is authored into each rock's split vertex normals so Astronomical/Drawn/Form's
broad satin lobe, moving highlight and light-facing edge roll smoothly across large hard-edged plates
while preserving crisp crease breaks between plates.

Units are Unity units. +Z faces the game camera at rest; field rocks tumble, so the paint holds no light.
The original FBXs drive collision and volume. The visible plates have more shear, taller steps and deeper
grooves. Projecting their outer vertices onto the collision hull keeps the silhouette within bounds.

Exports per rock under <out-dir>/<ShortName>/:
  <Rock> Slate.fbx    painted surface (atlas UVs, curved split plate normals).
  <Rock> Drawing.fbx  ink ribbons on the long cleft lips.
  <Rock> Contour.fbx  the painted surface with continuous smoothed normals for the DrawnContour shell.
"""

import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# ---------------------------------------------------------------------------------------------------------
# The first study's palette strip, kept as the "basic" A/B surface.

PAINT = {
    "slate": ("#3e4674", "#2c3260"),
    "slate cool": ("#36427a", "#28305e"),
    "slate deep": ("#2a3058", "#1c2046"),
    "slate warm": ("#40386e", "#2e2856"),
    "sheen": ("#525c94", "#3c4478"),
    "break": ("#2e2a5a", "#1e1c44"),
    "chip": ("#8a90c4", "#6c72a8"),
    "chip cool": ("#7a90c8", "#5a6ea8"),
    "cleft": ("#0c0e22", "#04050e"),
}
PAINT_SLOTS = list(PAINT)
PAINT_STRIP = 4
PAINT_HEIGHT = 32
PAINT_WIDTH = PAINT_STRIP * 16
ATLAS = 1024

ROLE_CLEFT, ROLE_CHIP, ROLE_NICK, ROLE_CLEAVE, ROLE_CROSS, ROLE_SKIN, ROLE_BEVEL, ROLE_TERRACE = range(8)


def hex_rgb(code):
    return tuple(int(code[i:i + 2], 16) / 255 for i in (1, 3, 5))


def paint_palette(path):
    image = bpy.data.images.new("Veil Rock Paint", PAINT_WIDTH, PAINT_HEIGHT, alpha=False)
    pixels = [0.0] * (PAINT_WIDTH * PAINT_HEIGHT * 4)
    for slot, name in enumerate(PAINT_SLOTS):
        rim, body = (hex_rgb(c) for c in PAINT[name])
        for row in range(PAINT_HEIGHT):
            t = row / (PAINT_HEIGHT - 1)
            colour = [b + (r - b) * t for r, b in zip(rim, body)]
            for col in range(slot * PAINT_STRIP, (slot + 1) * PAINT_STRIP):
                i = (row * PAINT_WIDTH + col) * 4
                pixels[i:i + 4] = [*colour, 1.0]
    image.pixels = pixels
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    image.pack()
    return image


# ---------------------------------------------------------------------------------------------------------
# Geometry

def hull(points):
    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    return bm


def volume(points):
    bm = hull(points)
    v = bm.calc_volume()
    bm.free()
    return v


def halve(points, co, no):
    """Both halves of a convex point set split by a plane; a sliver half comes back None."""
    halves = []
    for keep_outer in (False, True):
        bm = hull(points)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no,
                               clear_outer=not keep_outer, clear_inner=keep_outer)
        kept = [v.co.copy() for v in bm.verts]
        bm.free()
        halves.append(kept if len(kept) >= 4 and volume(kept) > 0.12 else None)
    return halves


class Cell:
    def __init__(self, points, splits=None):
        self.points = points
        self.splits = list(splits or [])  # (co, normal pointing out of this cell, groove)

    def centre(self):
        return sum(self.points, Vector()) / len(self.points)


def split(cells, co, no, groove):
    out = []
    for cell in cells:
        inner, outer = halve(cell.points, co, no)
        if not (inner and outer):
            out.append(cell)
            continue
        out += [Cell(inner, cell.splits + [(co, no, groove)]), Cell(outer, cell.splits + [(co, -no, groove)])]
    return out


def notch(cells, axis, lo, hi, co, no):
    """Cuts away everything above a plane from the cells whose centre lies in [lo, hi] along an axis."""
    out = []
    for cell in cells:
        along = cell.centre().dot(axis)
        if not lo <= along <= hi:
            out.append(cell)
            continue
        inner, _ = halve(cell.points, co, no)
        if inner:
            out.append(Cell(inner, cell.splits))
    return out


def groove_cell(cell, rng):
    """Pulls the cell's rim back from each split plane and keeps an inset contact patch on it, so two neighbours
    meet in a closed V. Returns the new points and which of them are cleft (groove floor) points."""
    points = [p.copy() for p in cell.points]
    contact = []
    for co, no, (depth, inset) in cell.splits:
        on = [i for i, p in enumerate(cell.points) if abs((p - co).dot(no)) < 1e-3]
        if len(on) < 3:
            continue
        patch = [points[i].copy() for i in on]
        mid = sum(patch, Vector()) / len(patch)
        keep = rng.uniform(0.55, 0.75) * inset
        contact += [mid + (p - mid) * keep for p in patch]
        for i in on:
            points[i] = points[i] - no * depth * rng.uniform(0.8, 1.2)
    return points + contact, contact


def chip(points, rng, count, cuts, bite=(0.18, 0.45), bias=None, keep=0.6):
    """Bites a corner off: a plane through a point just under the rim, facing out and away from the centre."""
    centre = sum(points, Vector()) / len(points)
    for _ in range(count):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized()
        if bias is not None:
            d = (Vector(bias).normalized() + d * 0.75).normalized()
        reach = max((p - centre).dot(d) for p in points)
        depth = rng.uniform(*bite) * reach
        co = centre + d * (reach - depth)
        result = halve(points, co, d)[0]
        if result and volume(result) > keep * volume(points):
            points = result
            cuts.append((co, d))
    return points


def tilted(axis, rng, degrees):
    """The axis turned by a fixed angle about a random perpendicular, so stepped planes face slightly apart."""
    perp = axis.orthogonal().normalized()
    perp.rotate(Matrix.Rotation(rng.uniform(0, 2 * math.pi), 3, axis))
    return (axis * math.cos(math.radians(degrees)) + perp * math.sin(math.radians(degrees))).normalized()


def terrace(cell, cleavage, side, height, tilt, rng, cuts):
    """Steps the cell's outer face (side = +1 top, -1 bottom) down by a height, along a plane near the cleavage.
    Neighbours across a joint step by different heights, so each joint shows a riser; nothing moves, so no gap opens."""
    axis = cleavage * side
    reach = max(p.dot(axis) for p in cell.points)
    no = tilted(axis, rng, tilt)
    centre = cell.centre()
    co = centre + axis * ((reach - centre.dot(axis)) - height)
    inner = halve(cell.points, co, no)[0]
    if inner and volume(inner) > 0.45 * volume(cell.points):
        cell.points = inner
        cuts.append((co, no))


def bevel(points, rng, count, width, splits, cuts):
    """Chamfers some of the long sharp outer edges: a flat strip facing between the two faces, a plane that turns
    into the light as the rock tumbles. Edges onto a split plane are cleft lips and stay sharp."""
    for _ in range(count):
        bm = hull(points)
        def outer(f):
            return not any(f.normal.dot(no) > 0.99 and abs((f.calc_center_median() - co).dot(no)) < 2e-3
                           for co, no, _ in splits)
        edges = []
        for e in bm.edges:
            if len(e.link_faces) != 2:
                continue
            a, b = e.link_faces
            angle = a.normal.angle(b.normal)
            length = e.calc_length()
            if angle > math.radians(40) and length > 0.7 and outer(a) and outer(b):
                edges.append((length * angle, e, a.normal.copy(), b.normal.copy(), angle))
        if not edges:
            bm.free()
            return points
        edges.sort(key=lambda x: -x[0])
        _, e, na, nb, angle = edges[min(int(rng.random() ** 2 * len(edges)), len(edges) - 1)]
        mid = (e.verts[0].co + e.verts[1].co) / 2
        bm.free()
        no = (na + nb).normalized()
        w = rng.uniform(*width)
        depth = w / (2 * math.tan(angle / 2))
        co = mid - no * depth
        result = halve(points, co, no)[0]
        if result and volume(result) > 0.8 * volume(points):
            points = result
            cuts.append((co, no))
    return points


def on_contact(face, contact):
    return any(any((v.co - q).length < 1e-4 for q in contact) for v in face.verts)


def on_cut(face, cuts):
    c = face.calc_center_median()
    return any(face.normal.dot(d) > 0.995 and abs((c - co).dot(d)) < 1e-3 for co, d in cuts)


def paint_role(face, centre, cleavage, cuts, contact, cell_tone, rng):
    """The first study's palette role; kept call-for-call so the existing three rocks rebuild identically."""
    n = face.normal
    c = face.calc_center_median()
    if all(any((v.co - q).length < 1e-4 for q in contact) for v in face.verts):
        return "cleft"
    if sum(1 for v in face.verts if any((v.co - q).length < 1e-4 for q in contact)) >= 1:
        return "cleft"
    for co, d in cuts:
        if n.dot(d) > 0.995 and abs((c - co).dot(d)) < 1e-3:
            return "chip" if rng.random() < 0.6 else "chip cool"
    if face.calc_area() < 0.12:
        return "chip cool"
    along = abs(n.dot(cleavage))
    if along > 0.85:
        return "sheen" if rng.random() < 0.55 else cell_tone
    if along < 0.35:
        return "break" if rng.random() < 0.5 else "slate deep"
    return cell_tone


def texture_role(face, cleavage, big_cuts, nick_cuts, contact, bevel_cuts=(), terrace_cuts=()):
    if on_contact(face, contact):
        return ROLE_CLEFT
    if on_cut(face, bevel_cuts):
        return ROLE_BEVEL
    if on_cut(face, terrace_cuts):
        return ROLE_TERRACE
    if on_cut(face, big_cuts):
        return ROLE_CHIP
    if on_cut(face, nick_cuts) or face.calc_area() < 0.12:
        return ROLE_NICK
    along = abs(face.normal.dot(cleavage))
    if along > 0.85:
        return ROLE_CLEAVE
    if along < 0.45:
        return ROLE_CROSS
    return ROLE_SKIN


def start_cells(spec):
    if "lobes" not in spec:
        return [Cell([Vector(p) for p in spec["envelope"]])]
    co, no, groove = spec["waist"]
    co, no = Vector(co), Vector(no).normalized()
    a = halve(lobe_points(spec["lobes"][0], spec["seed"]), co, no)[0]
    b = halve(lobe_points(spec["lobes"][1], spec["seed"] + 1), co, no)[1]
    return [Cell(a, [(co, no, groove)]), Cell(b, [(co, -no, groove)])]


def lobe_points(lobe, seed):
    """A blunt lobe: points on a squashed ellipsoid with a few flattened facets, jittered."""
    centre, radii, count = Vector(lobe["centre"]), Vector(lobe["radii"]), lobe["points"]
    rng = random.Random(seed * 31 + 5)
    pts = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        r = math.sqrt(1 - y * y)
        t = golden * i + rng.uniform(-0.3, 0.3)
        d = Vector((math.cos(t) * r, y, math.sin(t) * r))
        s = rng.uniform(0.86, 1.04)
        pts.append(centre + Vector((d.x * radii.x, d.y * radii.y, d.z * radii.z)) * s)
    return pts


def build_rock(spec):
    rng = random.Random(spec["seed"])
    cleavage = Vector(spec["cleavage"]).normalized()
    cells = start_cells(spec)
    for offset, (depth, inset) in spec["plates"]:
        cells = split(cells, cleavage * offset, cleavage, (depth, inset))
    for co, no, groove in spec["joints"]:
        cells = split(cells, Vector(co), Vector(no).normalized(), groove)
    for axis, lo, hi, co, no in spec.get("notches", []):
        cells = notch(cells, Vector(axis).normalized(), lo, hi, Vector(co), Vector(no).normalized())

    # Relief: plates slide over each other in the cleavage plane (ledges, no gap), and the outer face of each
    # column between joints steps down by its own height (risers at the joints).
    relief = random.Random(spec["seed"] * 7 + 1)
    offsets = sorted(o for o, _ in spec["plates"])
    joints = [(Vector(co), Vector(no).normalized()) for co, no, _ in spec["joints"]]
    if "waist" in spec:
        joints.append((Vector(spec["waist"][0]), Vector(spec["waist"][1]).normalized()))
    def plate_of(cell):
        return sum(1 for o in offsets if cell.centre().dot(cleavage) > o)
    def column_of(cell):
        return tuple((cell.centre() - co).dot(no) > 0 for co, no in joints)
    in_plane = [cleavage.orthogonal().normalized()]
    in_plane.append(cleavage.cross(in_plane[0]).normalized())
    overhang = spec.get("overhang", 0.0)
    plate_slide = {p: in_plane[0] * relief.uniform(-1, 1) * overhang + in_plane[1] * relief.uniform(-1, 1) * overhang
                   for p in range(len(offsets) + 1)}
    columns = {}
    for cell in cells:
        cell.plate = plate_of(cell)
        columns.setdefault(column_of(cell), []).append(cell)
    lo_h, hi_h = spec.get("terrace", (0.0, 0.0))
    for key in sorted(columns):
        members = columns[key]
        top, bottom = max(c.plate for c in members), min(c.plate for c in members)
        for side, level in ((1, top), (-1, bottom)):
            if hi_h <= 0 or relief.random() > spec.get("terrace_rate", 0.75):
                continue
            height = relief.uniform(lo_h, hi_h)
            for cell in members:
                if cell.plate == level:
                    cell.terraces = getattr(cell, "terraces", [])
                    terrace(cell, cleavage, side, height, spec.get("terrace_tilt", 10), relief, cell.terraces)

    mesh_bm = bmesh.new()
    uv = mesh_bm.loops.layers.uv.new("Paint")
    role_layer = mesh_bm.faces.layers.int.new("role")
    cell_layer = mesh_bm.faces.layers.int.new("cell")
    lips = []
    tones = ["slate", "slate cool", "slate warm", "slate", "slate cool", "slate deep"]
    slide_axes = [cleavage.orthogonal().normalized()]
    slide_axes.append(cleavage.cross(slide_axes[0]).normalized())
    chip_cuts = []
    for index, cell in enumerate(cells):
        points, contact = groove_cell(cell, rng)
        big, nicks = [], []
        points = chip(points, rng, rng.choice(spec["chips"]), big, bite=spec.get("chip_bite", (0.18, 0.45)),
                      bias=spec.get("chip_bias"), keep=spec.get("chip_keep", 0.6))
        # Nicks: shallow bites along the rims that catch light as chipped highlights.
        points = chip(points, rng, rng.randint(*spec.get("nicks", (3, 5))), nicks,
                      bite=spec.get("nick_bite", (0.05, 0.12)))
        bevels = []
        points = bevel(points, rng, relief.randint(*spec.get("bevels", (0, 0))), spec.get("bevel_width", (0.16, 0.26)),
                       cell.splits, bevels)
        terraces = getattr(cell, "terraces", [])
        cuts = big + nicks + bevels + terraces
        slide = slide_axes[0] * rng.uniform(-1, 1) * spec["slide"] + slide_axes[1] * rng.uniform(-1, 1) * spec["slide"]
        slide += plate_slide[cell.plate]
        lift = cleavage * rng.uniform(-0.04, 0.04)
        moved = [p + slide + lift for p in points]
        contact = [p + slide + lift for p in contact if any((p - q).length < 1e-6 for q in points)]
        shift = lambda cs: [(co + slide + lift, d) for co, d in cs]
        cuts, big, nicks, bevels, terraces = shift(cuts), shift(big), shift(nicks), shift(bevels), shift(terraces)
        chip_cuts += [(co, d, index) for co, d in big]
        bm = hull(moved)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2), verts=bm.verts, edges=bm.edges)
        tone = tones[(index + spec["seed"]) % len(tones)]
        verts = {v: mesh_bm.verts.new(v.co) for v in bm.verts}
        centre = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        roles = {}
        for face in bm.faces:
            roles[face] = paint_role(face, centre, cleavage, cuts, contact, tone, rng)
        for face in bm.faces:
            role = roles[face]
            u = (PAINT_SLOTS.index(role) * PAINT_STRIP + PAINT_STRIP / 2) / PAINT_WIDTH
            heights = [v.co.dot(cleavage) for v in face.verts]
            lo, hi = min(heights), max(heights)
            made = mesh_bm.faces.new([verts[v] for v in face.verts])
            made[role_layer] = texture_role(face, cleavage, big, nicks, contact, bevels, terraces)
            made[cell_layer] = index
            for loop, src in zip(made.loops, face.loops):
                t = (src.vert.co.dot(cleavage) - lo) / max(hi - lo, 0.4)
                if role == "cleft":
                    t = 1.0 - t
                loop[uv].uv = (u, 0.04 + 0.92 * max(0.0, min(1.0, t)))
            if role == "cleft":
                continue
            for edge in face.edges:
                other = [f for f in edge.link_faces if f is not face]
                if other and roles[other[0]] == "cleft" and (edge.verts[0].co - edge.verts[1].co).length > 0.5:
                    lips.append((edge.verts[0].co.copy(), edge.verts[1].co.copy(), face.normal.copy()))
        bm.free()

    rest = Euler([math.radians(a) for a in spec.get("rest", (0, 0, 0))]).to_matrix()
    for v in mesh_bm.verts:
        v.co = rest @ v.co
    mesh_bm.normal_update()
    centroid = volume_centroid(mesh_bm)
    for v in mesh_bm.verts:
        v.co -= centroid
    # The painter works in the build frame: build = rest^-1 (final + centroid).
    to_build = rest.inverted().to_4x4() @ Matrix.Translation(centroid)
    lips = [(rest @ a - centroid, rest @ b - centroid, rest @ n) for a, b, n in lips]
    mesh_bm.normal_update()
    surface = bpy.data.meshes.new(spec["name"])
    mesh_bm.to_mesh(surface)
    mesh_bm.free()
    obj = bpy.data.objects.new(spec["name"], surface)
    bpy.context.collection.objects.link(obj)
    for poly in surface.polygons:
        poly.use_smooth = False
    return obj, lips, len(cells), to_build, chip_cuts


def volume_centroid(bm):
    tris = bm.calc_loop_triangles()
    total = 0.0
    acc = Vector()
    for a, b, c in tris:
        p, q, r = a.vert.co, b.vert.co, c.vert.co
        v = p.dot(q.cross(r)) / 6.0
        total += v
        acc += (p + q + r) * (v / 4.0)
    return acc / total


def drawing(name, lips, rng):
    """Tapered ink ribbons lying on each long cleft lip, lifted just off the face that owns it."""
    bm = bmesh.new()
    for a, b, n in lips:
        span = b - a
        side = n.cross(span).normalized()
        lift = n * 0.012
        width = rng.uniform(0.08, 0.13)
        trim = rng.uniform(0.0, 0.18)
        a2, b2 = a + span * trim, b - span * rng.uniform(0.0, 0.18)
        mid = (a2 + b2) / 2
        quad = [a2 + lift, mid + side * width + lift, b2 + lift, mid - side * width * 0.4 + lift]
        bm.faces.new([bm.verts.new(p) for p in quad])
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


# ---------------------------------------------------------------------------------------------------------
# Painter, relief normal baker & mineral glint mask

def srgb(code):
    return np.array(hex_rgb(code), dtype=np.float64)


ROLE_PALETTE = np.array([srgb(c) for c in (
    "#181a26", "#62617c", "#484b64", "#504f6c", "#292b3e", "#3e4058", "#73748b", "#555570",
)])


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
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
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


def unwrap(obj):
    mesh = obj.data
    atlas = mesh.uv_layers.new(name="Atlas")
    mesh.uv_layers.active = atlas
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.012, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(margin=0.008, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    return atlas


def face_edges(mesh, roles):
    """Per polygon, sharp convex edges (for wear, edge micro-bevels & corner ticks) and concave edges (riser feet)."""
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    convex = {f.index: [] for f in bm.faces}
    concave = {f.index: [] for f in bm.faces}
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        a, b = e.link_faces
        ang = a.normal.angle(b.normal)
        if ang < math.radians(28):
            continue
        p0, p1 = np.array(e.verts[0].co), np.array(e.verts[1].co)
        mid = 0.5 * (p0 + p1)
        ca, cb = np.array(a.calc_center_median()), np.array(b.calc_center_median())
        na, nb = np.array(a.normal), np.array(b.normal)
        # Convex if the other face's centre lies behind this face's plane.
        is_convex = float((cb - mid) @ na) < -1e-4
        if is_convex:
            if roles[a.index] == ROLE_CLEFT or roles[b.index] == ROLE_CLEFT:
                continue
            if ang >= math.radians(32):
                convex[a.index].append((p0, p1, nb))
                convex[b.index].append((p0, p1, na))
        else:
            concave[a.index].append((p0, p1, nb))
            concave[b.index].append((p0, p1, na))
    bm.free()
    return convex, concave


def seg_distance_and_param(P, a, b):
    ab = b - a
    len2 = max(float(ab @ ab), 1e-9)
    t_raw = ((P - a) @ ab) / len2
    t = np.clip(t_raw, 0.0, 1.0)
    dist = np.linalg.norm(P - (a + t[:, None] * ab), axis=1)
    along = t * math.sqrt(len2)
    return dist, along


def triangle_tangent_basis(x0, x1, x2, u0, u1, u2, n_face):
    """Exact per-triangle MikkTSpace-aligned tangent (T along +u) and bitangent (B along +v) in final mesh space."""
    dx1, dx2 = x1 - x0, x2 - x0
    du1, dv1 = u1[0] - u0[0], u1[1] - u0[1]
    du2, dv2 = u2[0] - u0[0], u2[1] - u0[1]
    det = du1 * dv2 - du2 * dv1
    n = n_face / max(np.linalg.norm(n_face), 1e-9)
    if abs(det) < 1e-12:
        t = np.array(Vector(n).orthogonal().normalized())
        b = np.cross(n, t)
        return t, b
    dp_du = (dv2 * dx1 - dv1 * dx2) / det
    dp_dv = (-du2 * dx1 + du1 * dx2) / det
    t = dp_du - n * float(n @ dp_du)
    t_len = np.linalg.norm(t)
    t = t / t_len if t_len > 1e-9 else np.array(Vector(n).orthogonal().normalized())
    b_raw = dp_dv - n * float(n @ dp_dv)
    b = b_raw - t * float(t @ b_raw)
    b_len = np.linalg.norm(b)
    if b_len > 1e-9:
        b = b / b_len
    else:
        b = np.cross(n, t)
    # Match MikkTSpace sign: B always aligns with +dP/dv.
    if float(b @ dp_dv) < 0.0:
        b = -b
    return t, b


def paint_atlas(obj, atlas, spec, to_build, chip_cuts, path):
    mesh = obj.data
    roles = np.array([a.value for a in mesh.attributes["role"].data])
    cells = np.array([a.value for a in mesh.attributes["cell"].data])
    convex_e, concave_e = face_edges(mesh, roles)
    mesh.calc_loop_triangles()
    verts = np.array([v.co for v in mesh.vertices])
    m = np.array(to_build)
    build_verts = verts @ m[:3, :3].T + m[:3, 3]
    rot = m[:3, :3]
    uvs = np.array([d.uv for d in mesh.uv_layers["Atlas"].data])
    W = H = ATLAS
    Ps, Ns, Ts, Bs, Rs, Cs, Fs, idx = [], [], [], [], [], [], [], []
    Es, Ets, Enbs, Cs_d, Cs_t = [], [], [], [], []
    for tri in mesh.loop_triangles:
        uv_raw = uvs[list(tri.loops)]
        uv = uv_raw * [W, H]
        x0, y0 = np.floor(uv.min(axis=0) - 1).astype(int)
        x1, y1 = np.ceil(uv.max(axis=0) + 1).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1, W)), np.arange(max(y0, 0), min(y1, H)))
        px = np.stack([xs.ravel() + 0.5, ys.ravel() + 0.5], axis=1)
        a, b, c = uv
        v0, v1 = b - a, c - a
        den = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(den) < 1e-12:
            continue
        d = px - a
        l1 = (d[:, 0] * v1[1] - v1[0] * d[:, 1]) / den
        l2 = (v0[0] * d[:, 1] - d[:, 0] * v0[1]) / den
        l0 = 1 - l1 - l2
        tol = 1.2 / max(np.linalg.norm(v0), np.linalg.norm(v1), 1)
        inside = (l0 > -tol) & (l1 > -tol) & (l2 > -tol)
        if not inside.any():
            continue
        bary = np.clip(np.stack([l0, l1, l2], axis=1)[inside], 0, 1)
        bary /= bary.sum(axis=1, keepdims=True)
        tri_v = list(tri.vertices)
        P = bary @ build_verts[tri_v]
        Pw = bary @ verts[tri_v]
        poly = tri.polygon_index
        n_final = np.array(mesh.polygons[poly].normal, dtype=np.float64)
        t_final, b_final = triangle_tangent_basis(
            verts[tri_v[0]], verts[tri_v[1]], verts[tri_v[2]],
            uv_raw[0], uv_raw[1], uv_raw[2], n_final,
        )
        n_b = rot @ n_final
        t_b = rot @ t_final
        b_b = rot @ b_final

        c_segs = convex_e[poly]
        if c_segs:
            dists, alongs, nbs = [], [], []
            for sa, sb, nb_f in c_segs:
                dd, aa = seg_distance_and_param(Pw, sa, sb)
                dists.append(dd)
                alongs.append(aa)
                nbs.append(rot @ nb_f)
            dists = np.stack(dists, axis=0)
            alongs = np.stack(alongs, axis=0)
            best = np.argmin(dists, axis=0)
            rows = np.arange(len(P))
            e_d = dists[best, rows]
            e_t = alongs[best, rows]
            e_nb = np.array(nbs)[best]
        else:
            e_d = np.full(len(P), 9.0)
            e_t = np.zeros(len(P))
            e_nb = np.repeat(n_b[None], len(P), axis=0)

        v_segs = concave_e[poly]
        if v_segs:
            vdists, valongs = [], []
            for sa, sb, _ in v_segs:
                dd, aa = seg_distance_and_param(Pw, sa, sb)
                vdists.append(dd)
                valongs.append(aa)
            vdists = np.stack(vdists, axis=0)
            valongs = np.stack(valongs, axis=0)
            vbest = np.argmin(vdists, axis=0)
            rows = np.arange(len(P))
            c_d = vdists[vbest, rows]
            c_t = valongs[vbest, rows]
        else:
            c_d = np.full(len(P), 9.0)
            c_t = np.zeros(len(P))

        count = len(P)
        Ps.append(P)
        Ns.append(np.repeat(n_b[None], count, axis=0))
        Ts.append(np.repeat(t_b[None], count, axis=0))
        Bs.append(np.repeat(b_b[None], count, axis=0))
        Rs.append(np.full(count, roles[poly]))
        Cs.append(np.full(count, cells[poly]))
        Fs.append(np.full(count, poly))
        Es.append(e_d)
        Ets.append(e_t)
        Enbs.append(e_nb)
        Cs_d.append(c_d)
        Cs_t.append(c_t)
        idx.append(np.stack([ys.ravel()[inside], xs.ravel()[inside]], axis=1))

    P, N, T, B, R, C, F, E, Et, Enb, Cd, Ct, I = (
        np.concatenate(a) for a in (Ps, Ns, Ts, Bs, Rs, Cs, Fs, Es, Ets, Enbs, Cs_d, Cs_t, idx)
    )
    seed = spec["seed"]
    broad = np.isin(R, (ROLE_CLEAVE, ROLE_TERRACE))
    chipped = np.isin(R, (ROLE_CHIP, ROLE_NICK, ROLE_BEVEL))
    cloud = fbm(P * 0.90, seed, octaves=2)
    cleavage = np.array(Vector(spec["cleavage"]).normalized())
    across = np.cross(cleavage, np.eye(3)[np.argmax(np.ptp(P, axis=0))])
    across /= np.linalg.norm(across)
    grain = P * 0.48 + (P @ cleavage)[:, None] * cleavage * 12 + (P @ across)[:, None] * across * 6
    streak = fbm(grain, seed + 13, octaves=2)
    pigment = 0.78 + 0.30 * cloud + 0.14 * hash3(F, C, 0, seed)
    pigment += np.where(broad, 0.36, 0.30) * (streak - 0.5)
    colour = ROLE_PALETTE[R] * pigment[:, None]
    wear = (1 - smooth(0.008, 0.055, E)) * smooth(0.38, 0.66, streak)
    colour *= (0.48 + 0.52 * smooth(0.002, 0.027, E))[:, None]
    colour += wear[:, None] * np.array([0.14, 0.14, 0.17])
    colour *= (0.56 + 0.44 * smooth(0.015, 0.075, Cd))[:, None]
    ao = bake_ao(obj, W, H)[I[:, 0], I[:, 1]]
    floor = np.maximum(R == ROLE_CLEFT, 1.0 - smooth(0.03, 0.18, Cd))
    shade = 1.0 - 0.42 * floor * smooth(AO_FLOOR, AO_CEIL, 1 - ao)

    img = np.zeros((H, W, 3))
    filled = np.zeros((H, W), bool)
    filled[I[:, 0], I[:, 1]] = True
    img[I[:, 0], I[:, 1]] = colour * shade[:, None]
    paint_img = save_png(f"{spec['name']} Paint", dilate(img, filled, 10), path)

    # Project one smooth object-space height field into each triangle's UV frame.
    eps = 0.025
    def slope(axis):
        pos = vnoise((P + eps * axis) * 0.82, seed + 19)
        neg = vnoise((P - eps * axis) * 0.82, seed + 19)
        return broad * 0.14 * (pos - neg) / (2 * eps)

    tilt = chipped * 0.35 * (1 - smooth(0, 0.085, E))
    nx = -slope(T) + tilt * np.sum(Enb * T, axis=1)
    ny = -slope(B) + tilt * np.sum(Enb * B, axis=1)
    n_ts = np.stack([nx, ny, np.ones_like(nx)], axis=1)
    n_ts /= np.linalg.norm(n_ts, axis=1)[:, None]

    norm_grid = np.zeros((H, W, 3))
    norm_grid[I[:, 0], I[:, 1]] = n_ts * 0.5 + 0.5
    norm_grid = dilate(norm_grid, filled, 10)
    filled_dil = dilate(filled.astype(np.float64)[..., None], filled, 10)[..., 0] > 0.5
    norm_grid[~filled_dil] = np.array([0.5, 0.5, 1.0])
    # Light 3x3 smoothing eliminates single-texel gradient spikes without dark border bleeding.
    smooth_n = norm_grid.copy()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        smooth_n += 0.25 * np.roll(np.roll(norm_grid, dy, 0), dx, 1)
    smooth_n /= 2.0
    nv = smooth_n * 2.0 - 1.0
    nv_len = np.linalg.norm(nv, axis=-1, keepdims=True)
    nv = nv / np.maximum(nv_len, 1e-6)
    norm_final = nv * 0.5 + 0.5
    norm_final[~filled_dil] = np.array([0.5, 0.5, 1.0])
    normal_img = save_png(f"{spec['name']} Normal", norm_final, path.replace(" Paint.png", " Normal.png"), non_color=True)

    satin = np.choose(R, [0.01, 0.18, 0.12, 0.17, 0.01, 0.06, 0.24, 0.18])
    satin += np.where(broad, 0.09, np.where(R == ROLE_SKIN, 0.04, 0.01)) * cloud
    mask = np.zeros((H, W, 3))
    mask[I[:, 0], I[:, 1], 0] = satin
    mask_img = save_png(f"{spec['name']} Mask", dilate(mask, filled, 10),
                        path.replace(" Paint.png", " Mask.png"), non_color=True)
    return paint_img, normal_img, mask_img, float(filled.mean())


AO_DISTANCE = 0.5
AO_FLOOR, AO_CEIL = 0.2, 0.6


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
    image.pack()
    return image


def bake_ao(obj, W, H):
    """Cycles ambient occlusion of the mesh on itself, into the atlas; lightly smoothed against bake noise."""
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 128
    if not scene.world:
        scene.world = bpy.data.worlds.new("Bake World")
    scene.world.light_settings.distance = AO_DISTANCE
    target = bpy.data.images.new(f"{obj.name} AO", W, H, alpha=False, float_buffer=True)
    mat = bpy.data.materials.new(f"{obj.name} AO Bake")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = target
    mat.node_tree.nodes.active = node
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    obj.data.uv_layers.active = obj.data.uv_layers["Atlas"]
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.bake(type="AO", margin=12, use_clear=True)
    ao = np.array(target.pixels[:], dtype=np.float64).reshape(H, W, 4)[..., 0]
    blur = ao.copy()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        blur += np.roll(np.roll(ao, dy, 0), dx, 1)
    obj.data.materials.clear()
    return np.clip(blur / 5, 0, 1)


def dilate(img, filled, steps):
    img, filled = img.copy(), filled.copy()
    for _ in range(steps):
        acc = np.zeros_like(img)
        cnt = np.zeros(filled.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            f = np.roll(np.roll(filled, dy, 0), dx, 1)
            acc += np.roll(np.roll(img, dy, 0), dx, 1) * f[..., None]
            cnt += f
        grow = (~filled) & (cnt > 0)
        img[grow] = acc[grow] / cnt[grow][:, None]
        filled |= grow
    return img


# ---------------------------------------------------------------------------------------------------------
# The rocks

GROOVE_LONG = (0.44, 0.55)
GROOVE_JOINT = (0.3, 0.6)


ROCKS = [
    {
        "name": "Veil Splinter",
        "target_volume": 15.0,
        "seed": 3,
        "envelope": [
            (-3.3, -0.7, -0.55), (-3.0, 0.9, -0.35), (-3.45, 0.55, 0.6), (-2.9, -0.95, 0.4),
            (-1.2, -1.15, -0.7), (-0.8, 1.1, -0.6), (-1.0, 0.95, 0.85), (-1.4, -1.0, 0.7), (-0.6, 0.1, 1.0),
            (1.2, -0.85, -0.5), (1.4, 0.8, -0.45), (1.1, 0.6, 0.7), (1.0, -0.7, 0.55),
            (3.0, -0.25, -0.15), (3.2, 0.3, 0.1), (3.95, 0.15, 0.05),
        ],
        "cleavage": (0.12, 0.35, 1.0),
        "plates": [(-0.15, GROOVE_LONG), (0.45, GROOVE_LONG)],
        "joints": [((-1.6, 0, 0), (1.0, 0.45, 0.35), GROOVE_JOINT), ((1.3, 0, 0), (1.0, -0.3, 0.25), GROOVE_JOINT)],
        "chips": (0, 1, 1, 2),
        "slide": 0.16,
        # Relief: tall steps between the blade's joint blocks, plates sliding past each other, a chamfer or two.
        "overhang": 0.24, "terrace": (0.2, 0.4), "terrace_rate": 0.85, "terrace_tilt": 12, "bevels": (0, 2), "bevel_width": (0.14, 0.22),
    },
    {
        "name": "Veil Wedge",
        "target_volume": 34.0,
        "seed": 7,
        "envelope": [
            (-2.3, -1.9, -1.3), (-2.1, 1.7, -1.2), (-1.9, 1.5, 1.4), (-2.4, -1.5, 1.1), (-1.5, 0.3, 1.6),
            (-0.6, -1.7, -1.0), (0.2, 1.4, 0.7), (-0.3, -1.3, 0.9), (0.4, 1.6, -0.9),
            (2.9, 0.7, -0.35), (2.7, 0.3, 0.15), (2.5, 0.95, 0.0), (1.4, -0.4, -0.5), (1.2, -0.2, 0.45),
        ],
        "cleavage": (0.75, -0.55, 1.0),
        "plates": [(0.1, (0.3, 0.7))],
        "joints": [((-0.6, 0.2, 0), (0.35, 1.0, -0.45), GROOVE_JOINT)],
        "chips": (1, 1, 2),
        "slide": 0.16,
        # Relief: a deep step across the heel, chamfered heel edges that catch light as it turns.
        "overhang": 0.2, "terrace": (0.28, 0.52), "terrace_rate": 0.9, "terrace_tilt": 9, "bevels": (1, 2), "bevel_width": (0.2, 0.32),
        "rest": (90, 0, 0),
    },
    {
        "name": "Veil Chunk",
        "target_volume": 115.0,
        "seed": 11,
        "envelope": [
            (-2.7, -1.7, -1.8), (2.3, -2.1, -1.9), (3.0, 1.1, -1.4), (-1.9, 2.1, -1.7),
            (-2.1, -0.7, 1.7), (1.9, -1.5, 1.3), (0.5, 1.8, 2.0), (3.2, 0.1, -0.1), (-2.9, 0.9, 0.2),
        ],
        "cleavage": (-0.35, 0.3, 1.0),
        "plates": [(-0.3, (0.5, 0.5)), (1.0, GROOVE_LONG)],
        "joints": [((0.7, 0, 0), (1.0, 0.35, -0.25), GROOVE_JOINT)],
        "chips": (1, 2),
        "nicks": (2, 3),
        "slide": 0.2,
        # Relief: the heaviest steps and widest chamfers, so the lump reads as stacked broken blocks.
        "overhang": 0.26, "terrace": (0.32, 0.62), "terrace_rate": 0.85, "terrace_tilt": 14, "bevels": (1, 3), "bevel_width": (0.22, 0.34),
    },
    {
        "name": "Veil Fan",
        "target_volume": 24.0,
        "seed": 19,
        "envelope": [
            (-2.4, -0.5, -0.35), (-2.5, 0.6, -0.3), (-2.3, 0.1, 0.45), (-2.2, -0.6, 0.3),
            (0.0, -1.6, -0.45), (0.2, 1.7, -0.5), (-0.2, 1.4, 0.55), (0.1, -1.5, 0.5),
            (2.6, -3.0, -0.3), (3.4, -1.9, -0.35), (3.7, -0.4, 0.3), (3.2, 1.2, -0.4), (2.9, 2.6, 0.25),
            (2.2, 3.1, -0.2), (2.4, -2.8, 0.3), (3.5, 0.6, 0.35), (2.0, 3.0, 0.3),
        ],
        "cleavage": (0.06, -0.1, 1.0),
        "plates": [(-0.12, (0.18, 0.6)), (0.2, (0.18, 0.6))],
        "joints": [((0.6, 0.3, 0), (0.35, 1.0, 0.0), GROOVE_JOINT), ((0.9, -0.6, 0), (0.5, -1.0, 0.05), GROOVE_JOINT)],
        "chips": (1, 2),
        "nicks": (6, 9),
        "nick_bite": (0.06, 0.18),
        "slide": 0.32,
        # Relief: thin plates fanned well past each other (ledges); only shallow steps, a plate is thin.
        "overhang": 0.36, "terrace": (0.06, 0.1), "terrace_rate": 0.5, "terrace_tilt": 6, "bevels": (0, 1), "bevel_width": (0.12, 0.18),
    },
    {
        "name": "Veil Saddle",
        "target_volume": 50.0,
        "seed": 23,
        "envelope": [
            (-3.3, -1.2, -1.1), (-3.1, 1.3, -1.0), (-3.2, 1.0, 1.3), (-3.4, -0.9, 1.2),
            (0.0, -1.5, -1.2), (0.2, 1.4, -1.1), (0.1, 1.3, 1.2), (-0.1, -1.4, 1.3),
            (3.2, -1.1, -1.0), (3.4, 1.0, -0.9), (3.1, 0.9, 1.0), (3.3, -1.0, 1.1),
        ],
        "cleavage": (0.12, -0.08, 1.0),
        "plates": [(0.45, (0.3, 0.6))],
        "joints": [((-1.0, 0, 0), (1.0, 0.18, 0.1), (0.14, 0.75)), ((1.15, 0, 0), (1.0, -0.12, -0.05), (0.14, 0.75))],
        # The middle block is notched down to a saddle; the right end steps down to a middle shelf.
        "notches": [((1, 0, 0), -1.0, 1.15, (0, 0, -0.05), (0.08, 0.1, 1.0)),
                    ((1, 0, 0), 1.15, 4.0, (0, 0, 0.55), (-0.15, 0.0, 1.0))],
        "chips": (1, 2),
        "nicks": (3, 5),
        "slide": 0.12,
        # Relief: stepped block ends on top of the notches, chamfered block edges.
        "overhang": 0.16, "terrace": (0.22, 0.46), "terrace_rate": 0.85, "terrace_tilt": 8, "bevels": (1, 2), "bevel_width": (0.18, 0.28),
    },
    {
        "name": "Veil Lobes",
        "target_volume": 85.0,
        "seed": 29,
        "lobes": [{"centre": (-1.05, -0.3, 0.0), "radii": (2.0, 1.75, 1.45), "points": 18},
                  {"centre": (1.3, 0.6, 0.35), "radii": (1.7, 1.45, 1.2), "points": 16}],
        "waist": ((0.15, 0.1, 0.2), (1.0, 0.35, 0.12), (0.42, 0.55)),
        "cleavage": (0.25, 0.15, 1.0),
        "plates": [(0.55, (0.28, 0.6))],
        "joints": [],
        "chips": (1, 1, 2),
        "nicks": (2, 4),
        "slide": 0.1,
        # Relief: rounded and weathered, so no chamfers; a deep waist and the odd flat fresh scar.
        "overhang": 0.14, "terrace": (0.18, 0.32), "terrace_rate": 0.5, "terrace_tilt": 16, "bevels": (0, 0),
    },
    {
        "name": "Veil Boulder",
        "target_volume": 7.0,
        "seed": 31,
        "envelope": [
            (-1.6, -1.3, -1.2), (1.5, -1.4, -1.1), (1.6, 1.3, -1.25), (-1.5, 1.4, -1.0),
            (-1.4, -1.2, 1.2), (1.4, -1.3, 1.1), (1.5, 1.2, 1.25), (-1.6, 1.3, 1.1),
            (0.1, -1.7, 0.2), (1.9, 0.1, -0.1), (-0.1, 1.7, 0.1), (-1.9, 0.0, 0.2), (0.2, 0.1, 1.6), (0.0, -0.1, -1.6),
        ],
        "cleavage": (0.5, 0.2, 1.0),
        "plates": [(0.75, (0.25, 0.6))],
        "joints": [((-0.4, 0, 0), (1.0, -0.5, 0.3), (0.16, 0.7))],
        "chips": (3, 4),
        "chip_bite": (0.25, 0.5),
        "chip_bias": (0.8, -0.6, 0.2),
        "chip_keep": 0.5,
        "nicks": (2, 4),
        "slide": 0.08,
        # Relief: one stepped flank beside the spall scars, chamfered weathered edges.
        "overhang": 0.12, "terrace": (0.26, 0.46), "terrace_rate": 0.65, "terrace_tilt": 12, "bevels": (1, 2), "bevel_width": (0.2, 0.3),
    },
]

# Visible multipliers: plate shear, terrace height, groove depth, added tilt in degrees.
SLAB_RELIEF = {
    "Veil Splinter": (1.65, 1.50, 1.25, 4),
    "Veil Wedge": (1.32, 1.2112, 1.1024, 2),
    "Veil Chunk": (1.48, 1.3168, 1.1536, 2),
    "Veil Fan": (1.40, 1.25, 1.18, 2),
    "Veil Saddle": (1.32, 1.2112, 1.1024, 2),
    "Veil Lobes": (1.45, 1.35, 1.48, 2),
    "Veil Boulder": (1.55, 1.45, 1.32, 4),
}


def slab_spec(spec):
    spec = spec.copy()
    shear, step, groove, tilt = SLAB_RELIEF[spec["name"]]
    spec["overhang"] = spec.get("overhang", 0.0) * shear
    lo, hi = spec.get("terrace", (0.0, 0.0))
    spec["terrace"] = (lo * step, hi * step)
    spec["terrace_tilt"] = spec.get("terrace_tilt", 10) + tilt

    def deepen(g):
        depth, inset = g
        return (depth * groove, inset)

    spec["plates"] = [(offset, deepen(g)) for offset, g in spec["plates"]]
    spec["joints"] = [(co, no, deepen(g)) for co, no, g in spec["joints"]]
    if "waist" in spec:
        co, no, g = spec["waist"]
        spec["waist"] = (co, no, deepen(g))
    return spec


# Hand-checked stock mesh slot each rock stands in for, in the scenario's appearance table (see README).


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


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
    if mask_image is not None:
        gtex = nodes.new("ShaderNodeTexImage")
        gtex.image = mask_image
        rmap = nodes.new("ShaderNodeMapRange")
        rmap.inputs["From Min"].default_value = 0.0
        rmap.inputs["From Max"].default_value = 1.0
        rmap.inputs["To Min"].default_value = 0.92
        rmap.inputs["To Max"].default_value = 0.22
        links.new(gtex.outputs["Color"], rmap.inputs["Value"])
        links.new(rmap.outputs["Result"], bsdf.inputs["Roughness"])
    return mat


def ink_material():
    mat = bpy.data.materials.new("Veil Rock Ink")
    mat.diffuse_color = (0.01, 0.012, 0.02, 1.0)
    mat.use_nodes = True
    mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.01, 0.012, 0.02, 1.0)
    return mat


def export(objects, path, smooth_type="FACE"):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type=smooth_type, bake_space_transform=True,
                             add_leaf_bones=False, use_mesh_modifiers=True, path_mode="STRIP")


def variant(obj, name, keep_uv, material):
    """A copy of the surface carrying one UV layer and one material."""
    mesh = obj.data.copy()
    mesh.name = name
    for layer in [l for l in mesh.uv_layers if l.name != keep_uv]:
        mesh.uv_layers.remove(layer)
    mesh.materials.clear()
    mesh.materials.append(material)
    dup = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(dup)
    return dup


def scale_mesh(obj, factor):
    for v in obj.data.vertices:
        v.co *= factor
    obj.data.update()


def apply_plate_curvature(obj, roles):
    """Bend each non-cleft polygon's corner split normals gently outward along the plate plane so Drawn/Form's
    broad satin lobe rolls across large plates without softening the sharp crease breaks between plates."""
    mesh = obj.data
    loop_normals = [Vector((0.0, 0.0, 1.0))] * len(mesh.loops)
    for poly in mesh.polygons:
        poly.use_smooth = True
        k = 0.0 if int(roles[poly.index]) == ROLE_CLEFT else 0.45
        n_f = poly.normal
        for li in poly.loop_indices:
            v_co = mesh.vertices[mesh.loops[li].vertex_index].co
            if k > 0.0 and v_co.length > 1e-6:
                radial = v_co.normalized()
                tilt = radial - n_f * radial.dot(n_f)
                loop_normals[li] = (n_f + k * tilt).normalized()
            else:
                loop_normals[li] = n_f.copy()
    mesh.normals_split_custom_set(loop_normals)


def build_collider(surface_obj, name):
    """Closed low-poly convex hull packed inside the rock FBX for AsteroidGeometryBuildGate and PhysX."""
    bm = hull([v.co.copy() for v in surface_obj.data.vertices])
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(8), verts=bm.verts, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    vol = bm.calc_volume()
    if open_edges != 0 or vol <= 0.0:
        bm.free()
        raise RuntimeError(f"Collider '{name}' is not closed positive volume (open_edges={open_edges}, vol={vol}).")
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def measure(obj, cells):
    xs = [v.co for v in obj.data.vertices]
    lo = Vector((min(p.x for p in xs), min(p.y for p in xs), min(p.z for p in xs)))
    hi = Vector((max(p.x for p in xs), max(p.y for p in xs), max(p.z for p in xs)))
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    vol = bm.calc_volume()
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    bm.free()
    size = hi - lo
    return {"name": obj.name, "cells": cells, "faces": len(obj.data.polygons),
            "size": [round(size.x, 3), round(size.y, 3), round(size.z, 3)], "volume": round(vol, 3),
            "equivalent_radius": round((3 * vol / (4 * math.pi)) ** (1 / 3), 3),
            "open_edges": open_edges}


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    out = argv[0]
    blend_path = f"{out}/Veil Field Rocks.blend"
    only = []
    i = 1
    while i < len(argv):
        if argv[i] == "--blend":
            blend_path = argv[i + 1]
            i += 2
        else:
            only.append(argv[i])
            i += 1
    return out, blend_path, (only or None)


def fit_to_collider(surface, lips, collider, scale):
    # PhysX convexifies the vertices again after shallow edges dissolve.
    bm = hull([v.co / scale for v in collider.data.vertices])
    bm.normal_update()
    planes = [f.normal / f.normal.dot(f.verts[0].co) for f in bm.faces]
    bm.free()

    def fit(point):
        return point / max(1.0, max(n.dot(point) for n in planes) * 1.0001)

    for v in surface.data.vertices:
        v.co = fit(v.co)
    surface.data.update()
    return [(fit(a), fit(b), n) for a, b, n in lips]


def main():
    out, blend_path, only = parse_args()
    os.makedirs(out, exist_ok=True)
    reset()
    ink = ink_material()
    report = []
    for i, spec in enumerate(ROCKS):
        if only and spec["name"] not in only:
            continue
        short = spec["name"].replace("Veil ", "")
        rock_dir = os.path.join(out, short)
        os.makedirs(rock_dir, exist_ok=True)
        original, _, _, _, _ = build_rock(spec)
        bm_vol = bmesh.new()
        bm_vol.from_mesh(original.data)
        cur_vol = abs(bm_vol.calc_volume())
        bm_vol.free()
        scale = (spec["target_volume"] / cur_vol) ** (1.0 / 3.0)
        scale_mesh(original, scale)
        collider_obj = build_collider(original, f"{spec['name']} Collider")
        orphan = original.data
        bpy.data.objects.remove(original, do_unlink=True)
        bpy.data.meshes.remove(orphan)

        surface, lips, cells, to_build, chip_cuts = build_rock(slab_spec(spec))
        lips = fit_to_collider(surface, lips, collider_obj, scale)
        roles = [a.value for a in surface.data.attributes["role"].data]
        atlas = unwrap(surface)
        image, normal_img, mask_img, cover = paint_atlas(
            surface, atlas, spec, to_build, chip_cuts, os.path.join(rock_dir, f"{spec['name']} Paint.png")
        )
        painted = image_material(f"{spec['name']} Paint", image, normal_img, mask_img)
        ink_obj = drawing(f"{spec['name']} Drawing", lips, random.Random(spec["seed"] + 100))
        ink_obj.data.materials.append(ink)
        scale_mesh(surface, scale)
        scale_mesh(ink_obj, scale)

        surface.name = surface.data.name = f"{spec['name']} Source"
        main_obj = variant(surface, spec["name"] + " Slate", "Atlas", painted)
        apply_plate_curvature(main_obj, roles)
        contour_obj = variant(surface, f"{spec['name']} Contour", "Atlas", painted)
        # The contour shell pushes out along vertex normals; continuous smoothed normals prevent edge cracks.
        for poly in contour_obj.data.polygons:
            poly.use_smooth = True

        row = measure(main_obj, cells)
        row.update(collider_tris=len(collider_obj.data.polygons), ribbons=len(lips),
                   atlas_cover=round(cover, 3), scale=round(scale, 4))
        report.append(row)
        print("ROCK " + json.dumps(row))

        export([main_obj], os.path.join(rock_dir, f"{spec['name']} Slate.fbx"), smooth_type="OFF")
        export([ink_obj], os.path.join(rock_dir, f"{spec['name']} Drawing.fbx"), smooth_type="FACE")
        export([contour_obj], os.path.join(rock_dir, f"{spec['name']} Contour.fbx"), smooth_type="FACE")

        offset = Matrix.Translation(((i % 4) * 14.0, -(i // 4) * 14.0, 0))
        main_obj.matrix_world = offset
        ink_obj.matrix_world = offset
        collider_obj.matrix_world = Matrix.Translation((0, 0, -20)) @ offset
        bpy.data.objects.remove(contour_obj)
        bpy.data.objects.remove(surface)
    os.makedirs(os.path.dirname(os.path.abspath(blend_path)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)


main()
