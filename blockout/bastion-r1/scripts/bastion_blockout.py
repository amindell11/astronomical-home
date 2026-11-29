"""Bastion line pilot, massing round 1: wall, wall gate, turret tower and terrain mine.

Builds on the outpost-kit gate 2 blockout library (lib_gate2_stations.py, from evidence/outpost-kit)
and anchors pieces on the game's asteroid meshes (art/asteroid-field/AsteroidN.blend).

Run: blender -b --factory-startup --python bastion_blockout.py -- <outdir> <src dir with .blend copies> [tag ...]
"""
import json
import math
import sys
from math import radians
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = Path(__file__).resolve().parent
_args = sys.argv[sys.argv.index("--") + 1:]
SRC = Path(_args[1])
WANT = _args[2:]
_lib = (HERE / "lib_gate2_stations.py").read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
exec(compile(_lib, "lib_gate2_stations.py", "exec"), globals())
OUT = _args[0]

SHIP_LEN = 2.0          # Vanguard, nose to tail
ARMORY_SCALE = 1.06     # gate 2 drum scaled to the 29 u station footprint
ROCK = "#A89A80"        # the drawn asteroid field's lit tan, read off the Copper Turquoise capture
RING = "#FFB04A"
MINE_RADIUS = 7.0       # placeholder damage radius, 3.5 ship lengths
GAME_W, GAME_H = 1280, 720


# ---------------------------------------------------------------- shared pieces

def box(b, mat, centre, size, c, taper=1.0, tlen=None):
    """Axis-aligned chamfered block; the chamfer runs round the Z axis edges."""
    x, y, z = centre
    sx, sy, sz = size
    b.prism(mat, (x, y, z - sz / 2), (x, y, z + sz / 2), sy, sx, c, taper=taper, tlen=tlen)


def xbar(b, mat, x0, x1, y, z, w, h, c, taper=1.0, tlen=None):
    """Bar along X; w across (Y), h up (Z)."""
    b.prism(mat, (x0, y, z), (x1, y, z), w, h, c, taper=taper, tlen=tlen)


def wall_span(b, x0, x1, name="Wall span"):
    """Slate core, a crown of armour plates facing the camera, a parapet on the enemy side, gun ports."""
    b.begin(name)
    length = x1 - x0
    xbar(b, "slate", x0, x1, 0, 0, 1.3, 2.0, 0.15)
    n = max(1, round(length / 2.4))
    gap = 0.22
    seg = (length - gap * (n + 1)) / n
    for i in range(n):
        s = x0 + gap + i * (seg + gap)
        xbar(b, "canvas" if i % 2 else "bone", s, s + seg, 0.12, 1.15, 1.55, 0.45, 0.1, taper=0.93, tlen=0.25)
    xbar(b, "ochre", x0 + 0.3, x1 - 0.3, -0.72, 1.35, 0.32, 0.5, 0.06)
    for i in range(n):
        x = x0 + gap + i * (seg + gap) + seg / 2
        b.prism("slate", (x, -0.6, 0.0), (x, -1.1, 0.0), 0.7, 0.55, 0.1)
        b.prism("slate", (x, -1.1, 0.0), (x, -1.9, 0.0), 0.18, 0.18, 0.04)
        b.prism("win", (x - 0.25, 0.66, 0.35), (x + 0.25, 0.66, 0.35), 0.02, 0.16, 0.01)


def pylon(b, name, x, height=3.3, base=-1.4):
    b.begin(name, frame=T(x, 0, 0))
    box(b, "bone", (x, 0, base + height / 2), (1.6, 2.1, height), 0.22, taper=0.95, tlen=0.2)
    box(b, "slate", (x, 0, base + height + 0.2), (1.2, 1.6, 0.4), 0.15)
    box(b, "win", (x, -1.06, 0.7), (0.9, 0.04, 0.16), 0.01)
    box(b, "win", (x, -1.06, 0.2), (0.9, 0.04, 0.16), 0.01)
    box(b, "svc", (x, 0, base + height + 0.45), (0.3, 0.3, 0.12), 0.04)


def deck(b, name, x0, x1, width=3.4, z=-1.3, legs=None):
    """A floating deck under a piece, with short stubby struts ending in thruster feet."""
    b.begin(name)
    xbar(b, "canvas", x0, x1, 0, z, width, 0.55, 0.14, taper=0.96, tlen=0.2)
    for s in (1, -1):
        xbar(b, "bone", x0 + 0.2, x1 - 0.2, s * (width / 2 - 0.12), z + 0.22, 0.24, 0.2, 0.04)
    for x in legs or ():
        for s in (1, -1):
            y = s * (width / 2 - 0.6)
            b.prism("slate", (x, y, z - 0.25), (x, y, z - 1.35), 0.55, 0.55, 0.1)
            b.prism("canvas", (x, y, z - 1.35), (x, y, z - 1.95), 0.95, 0.95, 0.18, taper=0.8, tlen=0.2)
            b.prism("svc", (x, y, z - 1.95), (x, y, z - 2.05), 0.45, 0.45, 0.05)


def clamp(b, p_rock, p_struct, mat="slate", w=0.45):
    b.prism(mat, p_struct, p_rock, w, w, 0.08)
    b.prism("ochre", p_rock, Vector(p_rock) + (Vector(p_rock) - Vector(p_struct)).normalized() * 0.25, w * 2.2, w * 2.2, 0.1)


class Rocks:
    """Asteroid meshes placed through the builder's current transform, made after Builder.finish."""

    def __init__(self):
        self.items = []

    def add(self, b, shape, centre, size, rot=(0, 0, 0)):
        m = b.stack[-1] @ T(*centre) @ R("X", rot[0]) @ R("Y", rot[1]) @ R("Z", rot[2])
        self.items.append((shape, m, size))
        loc = m.to_translation()
        reach = loc.length + size / 2
        b.reach = max(b.reach, reach)
        b.low = Vector(map(min, b.low, loc - Vector((size / 2,) * 3)))
        b.high = Vector(map(max, b.high, loc + Vector((size / 2,) * 3)))

    def make(self, root, mats, scene):
        col = bpy.data.collections.new("Asteroid anchors")
        ink_col = next(c for c in bpy.data.collections if c.name.startswith("Ink preview"))
        scene.collection.children.link(col)
        tris = 0
        for i, (shape, m, size) in enumerate(self.items):
            me = load_rock(shape)
            dims = Vector(me["dims"])
            k = size / max(dims)
            ob = bpy.data.objects.new(f"Asteroid {i + 1} ({shape})", me)
            col.objects.link(ob)
            ob.parent = root
            ob.matrix_basis = m @ Matrix.Scale(k, 4)
            ob.data.materials.clear()
            ob.data.materials.append(mats["rock"])
            twin = bpy.data.objects.new(ob.name + " / ink", me)
            ink_col.objects.link(twin)
            twin.parent = root
            twin.matrix_basis = ob.matrix_basis
            d = twin.modifiers.new("ink", "DISPLACE")
            d.direction, d.strength, d.mid_level = "NORMAL", INK / k, 0.0
            twin.material_slots[0].link = "OBJECT"
            twin.material_slots[0].material = mats["ink"]
            twin.visible_shadow = False
            tris += sum(len(p.vertices) - 2 for p in me.polygons)
        return tris


_rock_cache = {}


def load_rock(shape):
    if shape in _rock_cache and _rock_cache[shape].name in bpy.data.meshes:
        return _rock_cache[shape]
    with bpy.data.libraries.load(str(SRC / f"{shape}.blend")) as (src, dst):
        dst.meshes = [n for n in src.meshes if n == shape]
    me = dst.meshes[0]
    lo = Vector((min(v.co[i] for v in me.vertices) for i in range(3)))
    hi = Vector((max(v.co[i] for v in me.vertices) for i in range(3)))
    centre = (lo + hi) / 2
    me.transform(Matrix.Translation(-centre))
    me["dims"] = list(hi - lo)
    _rock_cache[shape] = me
    return me


def ship(scene, where, heading=0.0):
    """The real Vanguard, flat teal, for scale."""
    names = ["SymmetryOrigin"]
    with bpy.data.libraries.load(str(SRC / "Vanguard.blend")) as (src, dst):
        names += [n for n in src.objects if n.startswith("MVP ") and "camera" not in n.lower()]
        dst.objects = [n for n in names if n in src.objects]
    col = bpy.data.collections.new("Player ship (Vanguard)")
    scene.collection.children.link(col)
    holder = bpy.data.objects.new("Player ship", None)
    col.objects.link(holder)
    teal = glow("ship-teal", GLOW["ship"])
    for ob in dst.objects:
        col.objects.link(ob)
        if ob.type == "MESH":
            ob.data.materials.clear()
            ob.data.materials.append(teal)
            ob.visible_shadow = False
        if ob.parent is None:
            ob.parent = holder
    holder.location = where
    holder.rotation_euler = (0, 0, radians(heading))
    return holder


def ring_object(radius, width, mat, dashes=36):
    bm = bmesh.new()
    for k in range(dashes):
        a0 = 2 * math.pi * k / dashes
        a1 = a0 + 2 * math.pi / dashes * 0.6
        vs = []
        for a in (a0, a1):
            for r in (radius - width / 2, radius + width / 2):
                vs.append(bm.verts.new((r * math.cos(a), r * math.sin(a), 0)))
        bm.faces.new((vs[0], vs[2], vs[3], vs[1]))
    me = bpy.data.meshes.new("Damage radius")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(f"Damage radius {radius:g} u (reference)", me)
    ob.visible_shadow = False
    return ob


# ---------------------------------------------------------------- pieces

WALL_HALF = 4.0   # 8 u span = 4 ship lengths


def wall_core(b):
    wall_span(b, -WALL_HALF, WALL_HALF)
    pylon(b, "Pylon A", -WALL_HALF - 0.6)
    pylon(b, "Pylon B", WALL_HALF + 0.6)


def wall_asteroid(b, rocks):
    """(a) The span bridged between two asteroids; the pylons are clamped into the rock."""
    wall_core(b)
    b.begin("Anchor clamps")
    for s, shape, size, rot in ((-1, "Asteroid3", 6.2, (20, 10, 35)), (1, "Asteroid5", 6.8, (-15, 30, 200))):
        cx = s * (WALL_HALF + 3.6)
        rocks.add(b, shape, (cx, 0.3 * s, -0.6), size, rot)
        px = s * (WALL_HALF + 0.6)
        for y, z in ((0.8, 1.2), (-0.8, 1.2), (0.0, -1.2)):
            clamp(b, (cx - s * 2.0, y * 1.6, z * 0.9), (px + s * 0.6, y, z))


def wall_deck(b, rocks):
    """(b) The span on a floating deck with short stubby struts."""
    wall_core(b)
    deck(b, "Deck", -WALL_HALF - 1.6, WALL_HALF + 1.6, legs=(-WALL_HALF - 0.6, 0.0, WALL_HALF + 0.6))


GATE_OPEN = 6.0


def wall_gate(b, rocks, opened=False):
    """Two gate towers, a sliding two-leaf door between them, wall stubs either side, on the deck."""
    half = GATE_OPEN / 2
    tx = half + 1.3
    for name, s in (("Gate tower A", -1), ("Gate tower B", 1)):
        x = s * tx
        b.begin(name, frame=T(x, 0, 0))
        box(b, "bone", (x, 0, 0.45), (2.6, 2.8, 3.9), 0.3, taper=0.95, tlen=0.25)
        box(b, "ochre", (x, 0, 2.55), (2.9, 3.1, 0.5), 0.3)
        box(b, "slate", (x, 0, 3.0), (1.6, 1.8, 0.5), 0.2)
        box(b, "svc", (x - s * 1.32, -0.9, 0.2), (0.06, 0.25, 1.6), 0.02)
        box(b, "svc", (x - s * 1.32, 0.9, 0.2), (0.06, 0.25, 1.6), 0.02)
        box(b, "win", (x, -1.42, 1.2), (1.4, 0.04, 0.18), 0.01)
        box(b, "win", (x, -1.42, 0.7), (1.4, 0.04, 0.18), 0.01)
        wall_span(b, s * (tx + 1.3), s * (tx + 3.3), name=f"Wall stub {name[-1]}") if s > 0 else \
            wall_span(b, s * (tx + 3.3), s * (tx + 1.3), name=f"Wall stub {name[-1]}")
    leaf = half + 0.3
    for name, s in (("Door leaf A", -1), ("Door leaf B", 1)):
        shift = s * (leaf - 0.1) if opened else 0.0
        x0, x1 = sorted((shift, shift + s * leaf))
        b.begin(name, frame=T((x0 + x1) / 2, 0, 0))
        xbar(b, "slate", x0, x1, 0, 0.1, 0.8, 2.5, 0.12)
        xbar(b, "canvas", x0 + 0.15, x1 - 0.15, 0, 1.4, 0.9, 0.2, 0.06)
        for k in range(3):
            xc = x0 + (x1 - x0) * (k + 0.5) / 3
            b.prism("ochre", (xc - 0.35 * s, -0.25, 1.52), (xc + 0.35 * s, 0.25, 1.52), 0.22, 0.1, 0.03)
    # Split so the doorway stays open to the play plane; a deck under it would read as closed from above.
    deck(b, "Deck A", -tx - 3.6, -half - 0.1, width=3.8, legs=(-tx - 2.4, -tx))
    deck(b, "Deck B", half + 0.1, tx + 3.6, width=3.8, legs=(tx, tx + 2.4))


def keep_and_gun(b, z0):
    """Armoured keep with a twin-barrel turret head; the head turns on its own pivot."""
    b.begin("Keep", frame=T(0, 0, z0))
    box(b, "bone", (0, 0, z0 + 3.5), (8.4, 8.4, 7.0), 1.7, taper=0.96, tlen=0.3)
    box(b, "ochre", (0, 0, z0 + 6.4), (9.2, 9.2, 0.9), 1.9)
    box(b, "slate", (0, 0, z0 + 7.05), (7.0, 7.0, 0.4), 1.4)
    for a in (0, 90, 180, 270):
        with b.push(R("Z", a)):
            box(b, "win", (4.23, 0, z0 + 4.6), (0.05, 2.6, 0.22), 0.01)
            box(b, "win", (4.23, 0, z0 + 3.9), (0.05, 2.6, 0.22), 0.01)
    for name, (x, y) in (("Flak A", (3.1, -3.1)), ("Flak B", (-3.1, 3.1))):
        b.begin(name, frame=T(x, y, z0 + 7.3), parent="Keep")
        box(b, "canvas", (x, y, z0 + 7.55), (1.5, 1.5, 0.7), 0.25)
        for d in (-0.25, 0.25):
            b.prism("slate", (x + 0.5, y + d, z0 + 7.65), (x + 2.6, y + d, z0 + 7.65), 0.16, 0.16, 0.03)
    zh = z0 + 7.25
    b.begin("Turret head", frame=T(0, 0, zh), parent="Keep")
    box(b, "slate", (0, 0, zh + 0.25), (5.6, 5.6, 0.5), 1.1)
    b.prism("bone", (-2.9, 0, zh + 1.35), (2.4, 0, zh + 1.35), 4.4, 1.7, 0.35, taper=0.9, tlen=0.5)
    b.prism("ochre", (2.4, 0, zh + 1.35), (3.4, 0, zh + 1.2), 3.6, 1.3, 0.3, taper=0.75, tlen=0.6)
    b.prism("canvas", (-2.6, 0, zh + 2.25), (0.8, 0, zh + 2.25), 2.4, 0.3, 0.08)
    for d in (-0.85, 0.85):
        b.prism("slate", (2.8, d, zh + 1.3), (11.0, d, zh + 1.3), 0.6, 0.6, 0.12)
        b.prism("ochre", (10.0, d, zh + 1.3), (11.3, d, zh + 1.3), 0.95, 0.95, 0.15)
    b.prism("slate", (-2.2, 1.4, zh + 2.1), (-2.2, 1.4, zh + 4.2), 0.25, 0.25, 0.05, taper=0.4, tlen=2.0)
    box(b, "win", (-2.2, 1.4, zh + 4.3), (0.3, 0.3, 0.2), 0.05)
    box(b, "win", (-0.4, -2.22, zh + 1.6), (1.6, 0.04, 0.2), 0.01)


def turret_asteroid(b, rocks):
    """(a) The keep bolted onto a large asteroid: base sunk into the rock, girders braced into it."""
    keep_and_gun(b, -1.0)
    rocks.add(b, "Asteroid5", (-1.0, 0.8, -6.2), 19.0, (15, -20, 40))
    b.begin("Anchor girders", parent="Keep")
    for a in (45, 135, 225, 315):
        top = Vector((4.6 * math.cos(radians(a)), 4.6 * math.sin(radians(a)), 1.5))
        foot = Vector((7.6 * math.cos(radians(a)), 7.6 * math.sin(radians(a)), -1.6))
        clamp(b, foot, top, w=0.7)
    box(b, "slate", (0, 0, -0.9), (10.0, 10.0, 0.5), 2.0)


def turret_platform(b, rocks):
    """(b) The keep on a floating octagonal platform with corner pods and stubby thruster struts."""
    keep_and_gun(b, -2.2)
    b.begin("Platform")
    box(b, "canvas", (0, 0, -2.6), (19.0, 19.0, 0.9), 4.2, taper=0.97, tlen=0.25)
    box(b, "bone", (0, 0, -2.05), (17.6, 17.6, 0.2), 3.9)
    for a in (45, 135, 225, 315):
        x, y = 7.3 * math.cos(radians(a)), 7.3 * math.sin(radians(a))
        b.begin(f"Corner pod {a // 90 + 1}", frame=T(x, y, -1.6), parent="Platform")
        box(b, "bone", (x, y, -1.4), (2.2, 2.2, 1.6), 0.4)
        box(b, "svc", (x, y, -0.55), (0.4, 0.4, 0.1), 0.05)
        b.prism("slate", (x, y, -3.05), (x, y, -4.6), 0.9, 0.9, 0.15)
        b.prism("canvas", (x, y, -4.6), (x, y, -5.5), 1.6, 1.6, 0.3, taper=0.8, tlen=0.3)
        b.prism("svc", (x, y, -5.5), (x, y, -5.62), 0.8, 0.8, 0.08)
    for k, a in enumerate((0, 180)):
        with b.push(R("Z", a)):
            box(b, "win", (9.53, 0, -2.6), (0.05, 3.0, 0.2), 0.01)


def terrain_mine(b, rocks):
    """A rock chunk driven through with Bastion spikes and banded with clamp collars."""
    rocks.add(b, "Asteroid8", (0, 0, 0), 3.8, (10, 25, 0))
    dirs = [(0, 18), (62, -8), (128, 22), (190, -15), (250, 12), (310, -20), (30, 70), (215, 62)]
    b.begin("Spikes")
    for az, el in dirs:
        d = Vector((math.cos(radians(az)) * math.cos(radians(el)), math.sin(radians(az)) * math.cos(radians(el)),
                    math.sin(radians(el))))
        root, tip = d * 1.2, d * (3.6 if el < 45 else 2.9)
        b.prism("slate", d * 1.05, d * 1.65, 0.85, 0.85, 0.15)
        b.prism("bone", root + d * 0.4, tip, 0.6, 0.6, 0.1, taper=0.12, tlen=(tip - root).length * 0.7)
    b.begin("Collar")
    b.arc("ochre", 1.75, 0, 360, 0.35, 0.55, 0.08, z=0.25, taper=1.0, step=20)
    box(b, "core", (0, 0, 1.95), (0.42, 0.42, 0.2), 0.08)


PIECES = {
    "wall-asteroid": (wall_asteroid, 22.0, "WALL SEGMENT  /  (a) BRIDGED BETWEEN ASTEROIDS",
                      "An 8 u armoured span (4 ship lengths), its end pylons clamped into two of the game's asteroids."),
    "wall-deck": (wall_deck, 16.0, "WALL SEGMENT  /  (b) ON A FLOATING DECK",
                  "The same 8 u span on a deck with short thruster struts underneath. Snaps end to end."),
    "wall-gate": (lambda b, r: wall_gate(b, r, False), 22.0, "WALL GATE SEGMENT  /  CLOSED",
                  "Two gate towers and a 6 u opening (3 ship widths) behind a two-leaf door, with wall stubs that meet the span."),
    "wall-gate-open": (lambda b, r: wall_gate(b, r, True), 22.0, "WALL GATE SEGMENT  /  OPEN",
                       "The leaves slide into the towers so a garrison wave can fly out."),
    "turret-asteroid": (turret_asteroid, 34.0, "TURRET TOWER  /  (a) BOLTED ONTO AN ASTEROID",
                        "An armoured keep with a twin-gun head, base sunk into a 19 u asteroid and braced with girders."),
    "turret-platform": (turret_platform, 34.0, "TURRET TOWER  /  (b) ON A FLOATING PLATFORM",
                        "The same keep on a 19 u octagonal deck with corner pods and thruster struts."),
    "terrain-mine": (terrain_mine, 17.0, "TERRAIN MINE  /  SPIKED ROCK",
                     f"A 3.8 u asteroid chunk driven through with Bastion spikes. The dashed ring is a placeholder "
                     f"{MINE_RADIUS:g} u damage radius."),
}

VIEWS = [("top", Quaternion()), ("reverse", Quaternion((1, 0, 0), math.pi)),
         ("edge", Quaternion((1, 0, 0), math.pi / 2)), ("side", Quaternion((0, 1, 0), math.pi / 2))]
TILT = Quaternion((0, 0, 1), radians(-20)) @ Quaternion((1, 0, 0), radians(-28))


def materials():
    mats = {"svc": glow("svc", "#FFFFFF"), "core": glow("core", GLOW["core"]), "ship": glow("ship", GLOW["ship"]),
            "ink": ink_material(), "win": glow("win", PALETTE_WIN), "rock": cel("rock", ROCK),
            "ring": glow("ring", RING)}
    mats.update({k: cel(k, v) for k, v in PALETTE.items()})
    return mats


PALETTE_WIN = "#FFC45A"


def clear_scene():
    for ob in list(bpy.data.objects):
        if ob.type not in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(ob, do_unlink=True)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col)


def build_piece(tag, scene, mats, extra=None):
    build = PIECES[tag][0]
    b = Builder(1.0)
    rocks = Rocks()
    build(b, rocks)
    if extra:
        extra(b, rocks)
    root, tris = b.finish(tag, mats, scene)
    tris += rocks.make(root, mats, scene)
    root.rotation_mode = "QUATERNION"
    return b, root, tris


def render(scene, path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def game_frame(scene, mats, tag, size, tilt, path):
    """True game size: 1280x720, ortho half-height `size`, top-down onto the play plane.
    The piece sits left of centre, the armory right of it, the player ship between."""
    clear_scene()
    cam = scene.camera
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    cam.data.ortho_scale = 2 * size * GAME_W / GAME_H
    b, root, _ = build_piece(tag, scene, mats)
    piece_w = (b.high - b.low).x
    root.rotation_quaternion = TILT if tilt else Quaternion()
    gap = 6.0
    ax = piece_w / 2 + gap + 15.0
    root.location = (-ax / 2, 0, 0)
    a = Builder(1.0)
    turn = (R("Z", 30) @ R("X", -25)) if tilt else Matrix.Identity(4)
    with a.push(T(ax / 2, 0, 0) @ turn @ Matrix.Scale(ARMORY_SCALE, 4)):
        drum(a)
    a.finish("Armory (scale reference)", mats, scene)
    ship(scene, (ax / 2 - 15.0 - gap / 2, -3.0, 6.0), heading=-35)
    if tag == "terrain-mine":
        ring = ring_object(MINE_RADIUS, 0.35, mats["ring"])
        scene.collection.objects.link(ring)
        ring.location = root.location
    render(scene, path)


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    mats = materials()
    facts = {}
    for tag in WANT or list(PIECES):
        build, ortho, title, sub = PIECES[tag]
        clear_scene()
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        b, root, tris = build_piece(tag, scene, mats)
        ref = bpy.data.collections.new("Reference")
        scene.collection.children.link(ref)
        if tag == "terrain-mine":
            ring = ring_object(MINE_RADIUS, 0.25, mats["ring"])
            ref.objects.link(ring)
            ring.parent = root
        views = VIEWS + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(3, seed=1832))] + [("tilt", TILT)]
        for label, q in views:
            root.rotation_quaternion = q
            render(scene, f"{OUT}/{tag}-{label}.png")
        root.rotation_quaternion = Quaternion()
        size = b.high - b.low
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        facts[tag] = {"title": title, "sub": sub, "size_u": [round(v, 1) for v in size],
                      "size_ship_lengths": round(max(size.x, size.y) / SHIP_LEN, 1), "tris": tris,
                      "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        for sz, tilt in ((25, False), (15, True)):
            game_frame(scene, mats, tag, sz, tilt, f"{OUT}/{tag}-game-z{sz}{'-tilt' if tilt else ''}.png")
        scene.render.resolution_x = scene.render.resolution_y = RES
    old = Path(f"{OUT}/facts.json")
    merged = json.loads(old.read_text()) if old.exists() else {}
    merged.update(facts)
    old.write_text(json.dumps(merged, indent=1), encoding="utf-8")


main()
