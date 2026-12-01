"""Builds the Listening Arc's machine props and exports each as an FBX.

Run headless:  blender -b -P build_listening_arc_props.py -- <out-dir>

Props, in Blender units (1 u = 1 Unity unit), +Z toward the game camera:
  Listening Relay  - the hanging chandelier from concepts/r1/p3-veil-relay-2.png
                     (evidence/set-dressing-refs): a crown ring with clamps and spikes, a
                     ring-and-sphere core with an acid-green eye, three tiers below on a
                     spine, sealed pods hung on cables, a glowing finial.
  Receiver Bank    - a row of leaning violet receiver blades on a rail with green
                     signal dashes, set into a cliff face.
  Listening Cliff  - two fractured blue-slate shoulders either side of the gap, one convex
                     block per object so each doubles as its own convex collider, with a low
                     terrace on the far shoulder's relay face that seats the receiver bank. The
                     far blocks are collider-only in the prefab; Far Face draws them, cut along
                     shared long fractures and painted per face from Listening Cliff Paint.png.

Material slots carry the names the Unity prefab remaps: Hull, Deep, Recess, Glow, Cable, Slate,
Slate Top, Slate Crack, Slate Paint.
"""

import math
import sys

import bpy
from mathutils import Euler, Vector

HULL = (0x61 / 255, 0x4A / 255, 0x87 / 255)
DEEP = (0x3F / 255, 0x29 / 255, 0x64 / 255)
RECESS = (0.03, 0.025, 0.05)
GLOW = (0xAC / 255, 0xF5 / 255, 0x49 / 255)
CABLE = (0.12, 0.09, 0.16)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def material(name, colour):
    existing = bpy.data.materials.get(name)
    if existing:
        return existing
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*colour, 1.0)
    return mat


def mats():
    return {
        "Hull": material("Hull", HULL),
        "Deep": material("Deep", DEEP),
        "Recess": material("Recess", RECESS),
        "Glow": material("Glow", GLOW),
        "Cable": material("Cable", CABLE),
    }


def finish(obj, mat, smooth=False):
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = smooth
    return obj


def torus(name, major, minor, z, mat, major_seg=24, minor_seg=4, rot=(0, 0, 0), loc=None):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=major_seg,
                                     minor_segments=minor_seg, location=loc or (0, 0, z), rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    return finish(obj, mat)


def box(name, size, loc, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    return finish(obj, mat)


def cylinder(name, radius, depth, loc, mat, verts=12, rot=(0, 0, 0), smooth=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    return finish(obj, mat, smooth)


def cone(name, r1, r2, depth, loc, mat, verts=6, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    return finish(obj, mat)


def sphere(name, radius, loc, mat, segments=20, rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=radius, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    return finish(obj, mat, smooth=True)


def rod(name, a, b, radius, mat, verts=5):
    a, b = Vector(a), Vector(b)
    mid = (a + b) / 2
    span = b - a
    obj = cylinder(name, radius, span.length, mid, mat, verts=verts)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(span.normalized())
    return obj


def polar(radius, angle, z):
    return (radius * math.cos(angle), radius * math.sin(angle), z)


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    joined = bpy.context.active_object
    joined.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return joined


def relay():
    m = mats()
    parts = []
    crown_z, crown_r = 0.0, 6.0
    parts.append(torus("Crown", crown_r, 0.62, crown_z, m["Hull"], major_seg=16))
    parts.append(torus("Crown Inner Lip", crown_r - 0.75, 0.16, crown_z + 0.25, m["Deep"], major_seg=32))
    for i in range(4):
        a = math.radians(90 * i)
        parts.append(box(f"Clamp {i}", (1.7, 1.3, 1.6), polar(crown_r, a, crown_z + 0.1), m["Deep"],
                         rot=(0, 0, a)))
        parts.append(box(f"Clamp Light {i}", (0.2, 0.5, 1.0), polar(crown_r + 0.86, a, crown_z + 0.1),
                         m["Glow"], rot=(0, 0, a)))
    for i in range(4):
        a = math.radians(45 + 90 * i)
        base = polar(crown_r, a, crown_z + 0.6)
        parts.append(cone(f"Spike {i}", 0.55, 0.05, 2.6, (base[0], base[1], base[2] + 1.3), m["Hull"], verts=4,
                          rot=(0, 0, a)))
        parts.append(box(f"Spike Light {i}", (0.12, 0.12, 1.3), polar(crown_r + 0.34, a, crown_z + 1.3), m["Glow"],
                         rot=(0, 0, a)))
    for i in range(8):
        a = math.radians(22.5 + 45 * i)
        parts.append(box(f"Crown Panel {i}", (0.14, 1.1, 0.34), polar(crown_r + 0.6, a, crown_z), m["Glow"],
                         rot=(0, 0, a)))

    core_z = 0.7
    parts.append(torus("Inner Ring", 3.7, 0.32, core_z - 0.2, m["Hull"], major_seg=28))
    parts.append(torus("Inner Glow", 3.7, 0.1, core_z + 0.14, m["Glow"], major_seg=40, minor_seg=6))
    for i in range(4):
        a = math.radians(90 * i)
        parts.append(rod(f"Spoke {i}", polar(2.1, a, core_z - 0.2), polar(5.4, a, crown_z), 0.18, m["Deep"]))
    parts.append(sphere("Core", 2.2, (0, 0, core_z), m["Hull"]))
    parts.append(torus("Core Band", 2.22, 0.12, core_z, m["Glow"], major_seg=40, minor_seg=6))
    parts.append(torus("Gimbal", 2.75, 0.17, 0, m["Deep"], major_seg=32, rot=(math.radians(90), 0, 0),
                       loc=(0, 0, core_z)))
    parts.append(cylinder("Eye Rim", 0.95, 0.4, (0, 0, core_z + 2.05), m["Recess"], verts=24))
    parts.append(cylinder("Eye", 0.68, 0.46, (0, 0, core_z + 2.08), m["Glow"], verts=24))
    parts.append(cylinder("Spine", 0.75, 9.0, (0, 0, -4.4), m["Deep"], verts=8))

    tiers = [(-2.9, 4.6, 0.46), (-5.3, 3.3, 0.38), (-7.3, 1.9, 0.3)]
    for t, (z, r, thick) in enumerate(tiers):
        parts.append(torus(f"Tier {t}", r, thick, z, m["Hull"], major_seg=16))
        for i in range(4):
            a = math.radians(45 * (t % 2) + 90 * i)
            parts.append(box(f"Tier {t} Panel {i}", (0.14, 0.9, 0.3), polar(r + thick, a, z), m["Glow"],
                             rot=(0, 0, a)))
            parts.append(rod(f"Tier {t} Strut {i}", polar(r, a, z), polar(0.7, a, z + 0.9), 0.12, m["Deep"]))
    parts.append(cone("Finial", 0.9, 0.2, 1.4, (0, 0, -9.3), m["Deep"], verts=8))
    parts.append(sphere("Finial Light", 0.42, (0, 0, -10.1), m["Glow"], segments=12, rings=8))

    cables = []
    for t in range(len(tiers)):
        upper_z, upper_r = (crown_z, crown_r) if t == 0 else tiers[t - 1][:2]
        z, r, _ = tiers[t]
        for i in range(12):
            a = math.radians(30 * i + 7)
            cables.append(rod(f"Cable {t}-{i}", polar(upper_r * 0.94, a, upper_z - 0.4), polar(r * 0.98, a + 0.35, z),
                              0.05, m["Cable"], verts=4))

    pods = []
    pod_rings = [(crown_r, crown_z, 8, -3.6, 0.0), (tiers[0][1], tiers[0][0], 6, -2.6, 0.4)]
    for ring_r, ring_z, count, drop, phase in pod_rings:
        for i in range(count):
            a = 2 * math.pi * i / count + phase
            top = polar(ring_r, a, ring_z - 0.5)
            centre = (top[0], top[1], ring_z + drop)
            cables.append(rod(f"Pod Cable {ring_r:.0f}-{i}", top, (centre[0], centre[1], centre[2] + 1.05), 0.05,
                              m["Cable"], verts=4))
            pods.append(cylinder(f"Pod {ring_r:.0f}-{i}", 0.5, 1.4, centre, m["Hull"], verts=6))
            pods.append(cone(f"Pod Cap {ring_r:.0f}-{i}", 0.5, 0.16, 0.5, (centre[0], centre[1], centre[2] + 0.95),
                             m["Deep"], verts=6))
            pods.append(cone(f"Pod Tip {ring_r:.0f}-{i}", 0.5, 0.08, 0.6, (centre[0], centre[1], centre[2] - 1.0),
                             m["Deep"], verts=6, rot=(math.pi, 0, 0)))
            outward = Vector((math.cos(a), math.sin(a), 0))
            slit = Vector(centre) + outward * 0.45
            pods.append(box(f"Pod Slit {ring_r:.0f}-{i}", (0.1, 0.16, 0.9), tuple(slit), m["Glow"], rot=(0, 0, a)))

    join(parts + pods + cables, "Listening Relay")


def receiver_bank():
    m = mats()
    parts = []
    blades = 9
    pitch = 1.45
    length = pitch * (blades - 1)
    parts.append(box("Rail", (length + 2.4, 1.2, 0.7), (0, 0, 0.35), m["Deep"]))
    parts.append(box("Rail Recess", (length + 2.2, 0.4, 0.2), (0, -0.45, 0.72), m["Recess"]))
    for i in range(blades):
        x = -length / 2 + i * pitch
        parts.append(box(f"Dash {i}", (0.55, 0.14, 0.08), (x + pitch / 2, -0.45, 0.84), m["Glow"]))
        parts.append(box(f"Foot {i}", (0.5, 0.9, 1.0), (x, 0.1, 0.9), m["Recess"]))
        # A blade leans away from the rail and skews along it, so its long face reads from above as a slanted slat.
        rot = Euler((-math.radians(64), 0, math.radians(-24)), "XYZ")
        frame = rot.to_matrix()
        blade_len = 5.4 + 0.3 * math.sin(i * 1.7)
        foot = Vector((x, 0.2, 1.1))
        centre = foot + frame @ Vector((0, 0, blade_len / 2))
        parts.append(box(f"Blade {i}", (0.78, 0.3, blade_len), tuple(centre), m["Hull"], rot=tuple(rot)))
        edge = centre + frame @ Vector((0.36, 0, 0.18))
        parts.append(box(f"Blade Edge {i}", (0.1, 0.34, blade_len * 0.86), tuple(edge), m["Glow"], rot=tuple(rot)))
        tip = foot + frame @ Vector((0, 0, blade_len + 0.3))
        parts.append(cone(f"Blade Tip {i}", 0.42, 0.02, 0.7, tuple(tip), m["Deep"], verts=4, rot=tuple(rot)))
    parts.append(box("Emitter", (1.2, 1.2, 1.2), (length / 2 + 1.6, -0.1, 0.8), m["Deep"]))
    parts.append(sphere("Emitter Light", 0.45, (length / 2 + 1.6, -0.1, 1.55), m["Glow"], segments=12, rings=8))
    join(parts, "Receiver Bank")


SLATE = (0x1D / 255, 0x25 / 255, 0x3F / 255)
SLATE_TOP = (0x37 / 255, 0x47 / 255, 0x72 / 255)
SLATE_CRACK = (0x0B / 255, 0x0E / 255, 0x1C / 255)

# Each block: (name, centre across, centre along, ridge angle deg, half length, half thickness, base, top, seed).
# Across is the game's +X (gap at 0), along is +Y toward the relay, height is toward the camera; the play plane
# is height 0, so a block whose base is above 0 is a stratum no ship meets and the AI never reports.
CLIFF_BLOCKS = [
    ("Near Block 1", -13.2, -0.8, 14, 6.4, 6.2, -6.0, 4.2, 11),
    ("Near Block 2", -22.5, 1.6, 6, 7.2, 7.0, -6.0, 3.4, 12),
    ("Near Block 3", -34.0, 2.4, -4, 7.0, 5.6, -6.0, 2.8, 13),
    ("Near Block 4", -44.0, 3.6, 10, 4.6, 4.4, -6.0, 2.2, 14),
    ("Near Spur", -30.0, 7.6, 22, 4.0, 2.4, -6.0, 2.0, 17),
    ("Near Stratum 1", -12.0, -2.0, 18, 5.0, 4.4, 1.0, 6.8, 15),
    ("Near Stratum 2", -21.0, 0.0, 4, 5.6, 4.6, 1.0, 5.6, 16),
    ("Near Stratum 3", -33.0, 1.0, -8, 4.8, 3.6, 1.0, 4.6, 18),
    ("Near Shard", -14.5, -3.6, 24, 3.0, 2.6, 4.0, 8.4, 19),
    ("Far Block 1", 12.4, 0.6, -10, 6.4, 6.4, -6.0, 4.6, 21),
    ("Far Block 2", 23.6, -1.8, -14, 7.4, 6.6, -6.0, 4.8, 22),
    ("Far Terrace", 20.6, 4.9, -14, 9.4, 2.3, -6.0, 3.6, 23),
    ("Far Lip", 22.6, 8.2, -14, 8.0, 1.3, -6.0, 4.4, 28),
    ("Far Block 3", 35.8, -4.6, -6, 6.4, 6.0, -6.0, 3.4, 24),
    ("Far Block 4", 45.4, -5.4, 8, 4.2, 4.6, -6.0, 2.4, 25),
    ("Far Spur", 38.4, 1.2, -30, 3.6, 2.2, -6.0, 2.6, 29),
    ("Far Stratum 1", 23.0, -3.6, -14, 6.4, 4.0, 1.0, 7.6, 26),
    ("Far Stratum 2", 12.0, -0.6, -4, 5.0, 4.6, 1.0, 7.0, 27),
    ("Far Stratum 3", 34.0, -6.0, -8, 5.0, 3.8, 1.0, 5.4, 30),
    ("Far Shard", 22.0, -5.0, -18, 3.6, 2.6, 5.0, 9.6, 31),
]


def cliff_block(m, name, cx, cy, angle, half_len, half_thick, base, top, seed):
    """A fractured slab: a sheared footprint pulled up into near-sheer walls, then sliced by a few slanted fracture
    planes and hulled, so every face is a flat break. Blender X and Y are the game's negated, so the prefab's
    upright import lands them."""
    import bmesh
    import random

    rng = random.Random(seed)
    a = math.radians(angle)
    along = Vector((math.cos(a), math.sin(a)))
    across = Vector((-math.sin(a), math.cos(a)))
    tilt = Vector((rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1)))

    def footprint(length, thick):
        # A rectangle with most corners sheared off at random depths reads as a broken slab, not a pebble.
        box_corners = [Vector((-length, -thick)), Vector((length, -thick)), Vector((length, thick)), Vector((-length, thick))]
        ring = []
        for i, corner in enumerate(box_corners):
            prev, nxt = box_corners[i - 1], box_corners[(i + 1) % 4]
            if rng.random() < 0.85:
                ring.append(corner + (prev - corner) * rng.uniform(0.08, 0.38))
                ring.append(corner + (nxt - corner) * rng.uniform(0.08, 0.38))
            else:
                ring.append(corner)
        return [p + Vector((rng.uniform(-0.5, 0.5), rng.uniform(-0.3, 0.3))) for p in ring]

    def world(p, height, tilted):
        flat = Vector((cx, cy)) + along * p.x + across * p.y
        h = height + (tilt.dot(along * p.x + across * p.y) if tilted else 0)
        return Vector((-flat.x, -flat.y, h))

    ring = footprint(half_len, half_thick)
    shrink = rng.uniform(0.9, 0.97)
    points = [world(p * 1.03, base, False) for p in ring]
    points += [world(p * shrink, top + rng.uniform(-0.25, 0.25), True) for p in ring]

    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=bm.verts)
    centre = world(Vector((0, 0)), top, True)
    for _ in range(rng.randint(2, 3)):
        # A fracture plane leaning outward-up, through a point under one rim, takes a slanted bite off that edge.
        t = rng.uniform(0, 2 * math.pi)
        out = Vector((math.cos(t) * half_len, math.sin(t) * half_thick)) * rng.uniform(0.55, 0.85)
        anchor = world(out, top - rng.uniform(0.6, 2.2), True)
        normal = (anchor - centre).normalized()
        normal.z = rng.uniform(0.6, 1.4)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=anchor,
                               plane_no=normal.normalized(), clear_outer=True)
    kept = [v.co.copy() for v in bm.verts]
    bm.free()

    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    for p in kept:
        bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(4), verts=bm.verts, edges=bm.edges)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for slot in ("Slate", "Slate Top", "Slate Crack"):
        obj.data.materials.append(m[slot])
    for poly in obj.data.polygons:
        up = poly.normal.z
        poly.material_index = 1 if up > 0.55 else (2 if up < -0.2 else 0)
        poly.use_smooth = False
    return obj


def cliff():
    m = {
        "Slate": material("Slate", SLATE),
        "Slate Top": material("Slate Top", SLATE_TOP),
        "Slate Crack": material("Slate Crack", SLATE_CRACK),
        "Slate Paint": material("Slate Paint", SLATE_TOP),
    }
    far = []
    for block in CLIFF_BLOCKS:
        obj = cliff_block(m, *block)
        if block[0].startswith("Far"):
            far.append((obj, block))
    far_face(m["Slate Paint"], far)


# Far Face is cut from the far blocks, which stay behind as its colliders.
# Game frame below: x across (gap at 0), y along toward the relay, z toward the camera.
FRACTURE_ANGLE = -12.0
PAINT_LIGHT = Vector((-0.55, 0.55, 0.63)).normalized()
BANK_CENTRE = Vector((20.6, 5.6))
BANK_TURN = -14.0
BANK_HALF_LENGTH = 8.6
BANK_TOP = 3.6

# Paint swatches: (top-of-face colour, foot-of-face colour), each a vertical strip of the palette.
PAINT = {
    "top": ("#4a4e82", "#3c3f6c"),
    "top cool": ("#3f4a80", "#333c6a"),
    "top high": ("#585b90", "#474a7a"),
    "top shade": ("#2e3262", "#252852"),
    "top warm": ("#54497e", "#433a68"),
    "chip": ("#7c79ac", "#5e5c8e"),
    "chip warm": ("#8a72a2", "#6a5684"),
    "wall lit": ("#363c70", "#10132c"),
    "wall": ("#282d5a", "#0b0e24"),
    "wall shadow": ("#1c2046", "#080a1c"),
    "cleft": ("#121530", "#050614"),
    "wall warm": ("#352d62", "#0e0b24"),
    "under": ("#0a0c20", "#050614"),
}
PAINT_SLOTS = list(PAINT)
PAINT_STRIP = 4
PAINT_HEIGHT = 32


def hex_rgb(code):
    return tuple(int(code[i:i + 2], 16) / 255 for i in (1, 3, 5))


def paint_palette(path):
    width = PAINT_STRIP * 16
    image = bpy.data.images.new("Listening Cliff Paint", width, PAINT_HEIGHT, alpha=False)
    pixels = [0.0] * (width * PAINT_HEIGHT * 4)
    for slot, name in enumerate(PAINT_SLOTS):
        top, foot = (hex_rgb(c) for c in PAINT[name])
        for row in range(PAINT_HEIGHT):
            t = row / (PAINT_HEIGHT - 1)
            colour = [f + (h - f) * t for h, f in zip(top, foot)]
            for col in range(slot * PAINT_STRIP, (slot + 1) * PAINT_STRIP):
                i = (row * width + col) * 4
                pixels[i:i + 4] = [*colour, 1.0]
    image.pixels = pixels
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()


def convex_points(points):
    import bmesh

    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    return bm


def cut(points, co, no):
    """Both halves of a convex point set split by a plane; a sliver half comes back None."""
    import bmesh

    halves = []
    for outer in (False, True):
        bm = convex_points(points)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no,
                               clear_outer=not outer, clear_inner=outer)
        kept = [v.co.copy() for v in bm.verts]
        bm.free()
        if len(kept) < 4:
            halves.append(None)
            continue
        bm = convex_points(kept)
        volume = bm.calc_volume()
        bm.free()
        halves.append(kept if volume > 1.5 else None)
    return halves


def split_all(pieces, planes):
    """Splits each piece by each plane in turn; a plane that would leave a sliver leaves its piece whole."""
    for co, no in planes:
        nxt = []
        for piece in pieces:
            inner, outer = cut(piece, co, no)
            nxt += [inner, outer] if inner and outer else [piece]
        pieces = nxt
    return pieces


def fracture_planes(rng):
    """Long fractures run the shoulder's length, leaning so one wall of each crack faces the camera; each band
    between them breaks across at its own staggered spacing."""
    a = math.radians(FRACTURE_ANGLE)
    along = Vector((math.cos(a), math.sin(a), 0))
    bands = []
    u = -12.5
    while u < 12.0:
        u += rng.uniform(2.2, 3.8)
        twist = math.radians(rng.uniform(-5, 5))
        normal = Vector((-math.sin(a + twist), math.cos(a + twist), rng.uniform(0.18, 0.42) * rng.choice((-1, 1))))
        bands.append((Vector((0, u, 0)), normal.normalized()))
    crosses = []
    for _ in range(len(bands) + 1):
        row = []
        s = rng.uniform(3.0, 7.0)
        while s < 56.0:
            turn = math.radians(rng.uniform(-28, 28))
            normal = Vector((math.cos(a + turn), math.sin(a + turn), rng.uniform(-0.35, 0.35)))
            row.append((along * s, normal.normalized()))
            s += rng.uniform(3.6, 7.5)
        crosses.append(row)
    return bands, crosses


def near_bank(p):
    a = math.radians(BANK_TURN)
    axis = Vector((math.cos(a), math.sin(a)))
    rel = Vector((p.x, p.y)) - BANK_CENTRE
    along = max(-BANK_HALF_LENGTH, min(BANK_HALF_LENGTH, rel.dot(axis)))
    return (rel - axis * along).length


def shape_cell(points, rng, seating, step):
    """Steps a cell's top, leans it, pinches its upper walls in so neighbours part in a cleft, and chips a corner."""
    import bmesh

    bm = convex_points(points)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, 1))
    points = [v.co.copy() for v in bm.verts]
    bm.free()
    top = max(p.z for p in points)
    centre = sum((Vector((p.x, p.y, 0)) for p in points), Vector()) / len(points)
    if seating:
        dz, inset, lean = rng.uniform(-0.15, 0.0), rng.uniform(0.08, 0.16), Vector((0, 0))
    else:
        dz = step + rng.uniform(-0.22, 0.22) + (rng.choice((-0.8, -0.5)) if rng.random() < 0.15 else 0.0)
        inset = rng.uniform(0.45, 0.65) if rng.random() < 0.25 else rng.uniform(0.1, 0.3)
        lean = Vector((rng.uniform(-0.09, 0.09), rng.uniform(-0.09, 0.09)))
    if near_bank(centre) < 2.2 and top + dz > BANK_TOP + 0.15:
        dz = BANK_TOP - top
    # The pinch starts above the play plane, so the slice ships meet stays the collider's.
    pinch_from = max(0.0, top - rng.uniform(1.4, 2.6))
    shaped = []
    for p in points:
        q = p.copy()
        t = max(0.0, min(1.0, (p.z - pinch_from) / max(top - pinch_from, 1e-3)))
        flat = Vector((q.x - centre.x, q.y - centre.y))
        # Walls tuck under below the play plane, so the broken rim is the silhouette.
        tuck = inset * t + max(0.0, -p.z) * 0.14
        if flat.length > 1e-4:
            flat = flat * max(0.3, 1 - tuck / flat.length)
        q.x, q.y = centre.x + flat.x, centre.y + flat.y
        rise = max(0.0, min(1.0, p.z / max(top, 1e-3)))
        q.z += (dz + lean.dot(flat)) * rise
        shaped.append(q)
    if not seating:
        bite = 0.0 if centre.x < 12.0 else 0.6
        for _ in range(rng.choice((1, 1, 2, 2))):
            t = rng.uniform(0, 2 * math.pi)
            d = Vector((math.cos(t), math.sin(t), 0))
            reach = max((p - centre).dot(d) for p in shaped)
            ztop = max(p.z for p in shaped)
            depth = rng.uniform(0.35, 1.0)
            co = centre + d * (reach - depth)
            co.z = ztop - rng.uniform(0.5, 1.3)
            normal = (d + Vector((0, 0, rng.uniform(0.7, 1.4)))).normalized()
            if normal.z * co.z < (depth - bite) * Vector((normal.x, normal.y)).length:
                continue  # this chip would bite too far into the slice ships meet
            half = cut(shaped, co, normal)[0]
            if half:
                shaped = half
    return shaped


def paint_face(face, top, rng):
    n = face.normal
    c = face.calc_center_median()
    warm = near_bank(c) < 3.5 and rng.random() < 0.35
    lit = Vector((n.x, n.y)).normalized().dot(Vector((PAINT_LIGHT.x, PAINT_LIGHT.y)).normalized()) \
        if Vector((n.x, n.y)).length > 1e-3 else 0.0
    if n.z > 0.86:
        if warm:
            return "top warm"
        light = n.dot(PAINT_LIGHT) + rng.uniform(-0.06, 0.06) + (c.z - top) * 0.05
        return "top high" if light > 0.7 else ("top" if light > 0.6 else ("top cool" if light > 0.5 else "top shade"))
    if n.z > 0.3:
        if lit > 0.25:
            return "chip warm" if warm else "chip"
        return "top shade" if lit > -0.35 else "wall shadow"
    if n.z > -0.15:
        if warm and lit > -0.2:
            return "wall warm"
        return "wall lit" if lit > 0.45 else ("wall" if lit > -0.2 else ("wall shadow" if lit > -0.7 else "cleft"))
    return "under"


def far_face(mat, hulls):
    """One painted mesh fractured out of the far shoulder's blocks along shared long fractures."""
    import bmesh
    import random

    rng = random.Random(41)
    bands, crosses = fracture_planes(rng)
    # Each long band steps as a whole, so its fractures read as one line down the shoulder.
    steps = [rng.choice((-0.9, -0.5, -0.2, 0.1, 0.35)) for _ in range(len(bands) + 1)]
    cells = []
    for obj, block in hulls:
        seating = block[0] in ("Far Terrace", "Far Lip")
        points = [Vector((-v.co.x, -v.co.y, v.co.z)) for v in obj.data.vertices]
        strips = split_all([points], bands)
        for strip in strips:
            mid = sum(strip, Vector()) / len(strip)
            band = sum(1 for co, no in bands if (mid - co).dot(no) > 0)
            pieces = split_all([strip], crosses[band])
            cells += [shape_cell(piece, rng, seating, steps[band]) for piece in pieces]

    mesh = bpy.data.meshes.new("Far Face")
    out = bmesh.new()
    uv = out.loops.layers.uv.new("Paint")
    width = PAINT_STRIP * 16
    for points in cells:
        bm = convex_points(points)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(3), verts=bm.verts, edges=bm.edges)
        top = max(v.co.z for v in bm.verts)
        verts = {v: out.verts.new(v.co) for v in bm.verts}
        for face in bm.faces:
            slot = PAINT_SLOTS.index(paint_face(face, top, rng))
            u = (slot * PAINT_STRIP + PAINT_STRIP / 2) / width
            made = out.faces.new([verts[v] for v in face.verts])
            for loop, src in zip(made.loops, face.loops):
                z = src.vert.co.z
                if face.normal.z > 0.86:
                    shade = 0.75 + 0.25 * max(-1.0, min(1.0, (src.vert.co - face.calc_center_median()).dot(PAINT_LIGHT) / 2.5))
                else:
                    shade = max(0.0, min(1.0, (z - (top - 2.6)) / 2.6))
                loop[uv].uv = (u, 0.03 + 0.94 * shade)
        bm.free()
    for v in out.verts:
        v.co = Vector((-v.co.x, -v.co.y, v.co.z))
    out.normal_update()
    out.to_mesh(mesh)
    out.free()
    obj = bpy.data.objects.new("Far Face", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = False
    print(f"Far Face: {len(cells)} cells, {len(mesh.polygons)} faces")
    return obj


def export(path):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", bake_space_transform=True,
                             add_leaf_bones=False, use_mesh_modifiers=True)


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    for build, name in ((relay, "Listening Relay"), (receiver_bank, "Receiver Bank"), (cliff, "Listening Cliff")):
        reset()
        build()
        export(f"{out}/{name}.fbx")
        print(f"exported {out}/{name}.fbx")
    paint_palette(f"{out}/Listening Cliff Paint.png")


main()
