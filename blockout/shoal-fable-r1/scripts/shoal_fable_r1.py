"""Shoal wreck kit, Fable round 1: broken hull section, engine block and salvage pod, modelled to concept
sheet concepts/r1/p2-shoal-wreck-kit-1.png.

Reuses the station blockout library for the clay look (cel ramp, ink shell, camera, sun), the repair station
and the Vanguard; the geometry here is its own: curved plating on a hull section, torn edges, frames, pipes.

Run from the branch checkout (it reads ../../bastion-r1/scripts):
  blender -b --factory-startup --python shoal_fable_r1.py -- <out dir> <dir with Vanguard.blend> [tag ...] [quick]
"""
import random as _random
from pathlib import Path

from mathutils import geometry as _geometry

_me = Path(__file__).resolve()
_base = _me.parents[2] / "bastion-r1" / "scripts" / "bastion_blockout.py"
_code = _base.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_base)
exec(compile(_code, str(_base), "exec"), globals())
__file__ = str(_me)

QUICK = "quick" in WANT
WANT = [t for t in WANT if t != "quick"]

# The station keeps its Shoal dress colours (fd7-dress-colour.json, as in shoal-r1); the wreck kit adds the
# concept's rust, verdigris and worn plate.
PALETTE = dict(bone="#A8714A", canvas="#6E4B36", slate="#261E1B", ochre="#E8862A", brick="#D8C29A", blue="#5F7468")
PALETTE.update(rust="#8E4C31", rustdk="#5B3226", girder="#643829", pale="#B9AA92", orange="#CF7230",
               verd="#5C8A73", gun="#4C5B52", steel="#56524D", steeldk="#33302F", rope="#A9805A", tan="#A07B5C")
PALETTE_WIN = "#FFB347"
GLOW["ember"] = "#F0902A"
FOOTPRINT = "#7FE0FF"
STATION_INK = INK


def drum(a):
    """Scale reference for the game-size frames: the repair station in Shoal dress."""
    gimbal(a)
    dress_shoal(a)


ARMORY_SCALE = 1.02


# ---------------------------------------------------------------- modelling helpers

def thicken(b, mat, outer, inner, faces):
    """Close a sheet (outer faces plus matching inner points) into a solid and emit it."""
    used = sorted({i for f in faces for i in f})
    if not used:
        return
    remap = {old: new for new, old in enumerate(used)}
    faces = [tuple(remap[i] for i in f) for f in faces]
    n = len(used)
    edges = {(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))}
    out = list(faces) + [tuple(n + i for i in reversed(f)) for f in faces]
    out += [(c, a, a + n, c + n) for a, c in edges if (c, a) not in edges]
    b.emit(mat, [outer[i] for i in used] + [inner[i] for i in used], out)


def flat(b, mat, outline, thick, frame=None):
    """A flat plate from a 2D outline in the local XY plane, thickness along local Z."""
    m = frame or Matrix.Identity(4)
    top = [m @ Vector((x, y, thick / 2)) for x, y in outline]
    bot = [m @ Vector((x, y, -thick / 2)) for x, y in outline]
    thicken(b, mat, top, bot, [tuple(range(len(outline)))])


def tube(b, mat, pts, r, sides=6, smooth=5, closed=False):
    """Round pipe through the points (Catmull-Rom smoothed when smooth > 0)."""
    P = [Vector(p) for p in pts]
    n = len(P)
    if smooth:
        out = []
        for i in range(n if closed else n - 1):
            if closed:
                p0, p1, p2, p3 = P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]
            else:
                p0, p1, p2, p3 = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n - 1)]
            for s in range(smooth):
                t = s / smooth
                out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                                  + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
        out.append(P[0] if closed else P[-1])
        P = out
    tang = (P[1] - P[0]).normalized()
    ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((1, 0, 0))
    u = tang.cross(ref).normalized()
    rings = []
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        u = (u - t * u.dot(t)).normalized()
        v = t.cross(u)
        rings.append([p + (u * math.cos(2 * math.pi * k / sides) + v * math.sin(2 * math.pi * k / sides)) * r
                      for k in range(sides)])
    b.emit(mat, *loft(rings))


def pipe(b, mat, pts, r, bend=0.28, collars=None):
    """Plumbing: straight runs with cut-corner elbows, and an optional flange collar at each elbow."""
    P = [Vector(p) for p in pts]
    path = [P[0]]
    for i in range(1, len(P) - 1):
        path.append(P[i] + (P[i - 1] - P[i]).normalized() * bend)
        path.append(P[i] + (P[i + 1] - P[i]).normalized() * bend)
    path.append(P[-1])
    for a, c in zip(P, P[1:]):
        if collars and (c - a).length > 1.3:
            mid, d = (a + c) / 2, (c - a).normalized()
            can(b, collars, mid - d * 0.12, mid + d * 0.12, [(r * 1.6, 0), (r * 1.6, 0.24)], sides=6)
    tube(b, mat, path, r, smooth=0)


def can(b, mat, p0, p1, prof, sides=10, phase=0.0):
    """Lathe along the line p0 to p1; prof is (radius, distance from p0)."""
    p0, p1 = Vector(p0), Vector(p1)
    q = (p1 - p0).to_track_quat("Z", "Y").to_matrix().to_4x4()
    with b.push(Matrix.Translation(p0) @ q):
        b.lathe(mat, prof, sides=sides, phase=phase)


def shell(b, mat, stations):
    """Loft of chamfered sections along X: (x, width, height, chamfer, z centre)."""
    b.emit(mat, *loft([[Vector((x, u, zc + v)) for u, v in chamfered(w, h, c)] for x, w, h, c, zc in stations]))


def slab(b, mat, x0, x1, y, z, w, ang, t=0.2):
    """Armour slab along X: centre (y, z), width w, its face turned `ang` degrees from +Z toward -Y."""
    up = Vector((0, -math.sin(radians(ang)), math.cos(radians(ang))))
    b.prism(mat, (x0, y, z), (x1, y, z), w, t, 0.06, up=up, taper=0.93, tlen=0.12)


def jagged(seed, amp, pitch=10.0, alt=True):
    """A torn edge: offset along X as a function of phi, straight runs between random nodes every `pitch` degrees."""
    def node(j):
        u = _random.Random(seed * 7919 + j).random()
        return amp * (0.3 + 0.7 * u) * (1 if j % 2 else -1) if alt else amp * (2 * u - 1)

    def run(phi, pitch, shift):
        t = phi / pitch + seed * 0.37
        k = math.floor(t)
        return node(k + shift) + (node(k + 1 + shift) - node(k + shift)) * (t - k)

    return lambda phi: run(phi, pitch, 0) + 0.4 * run(phi, pitch / 2.3, 1000)


# ---------------------------------------------------------------- hull section

HULL_A, HULL_B, HULL_N = 3.6, 3.3, 2.3


def sec(phi):
    """Hull cross-section at phi degrees from the roof (+Z) toward side A (-Y): point and outward normal."""
    t = radians(phi)
    s, c = math.sin(t), math.cos(t)
    e = 2 / HULL_N
    y = -HULL_A * math.copysign(abs(s) ** e, s)
    z = HULL_B * math.copysign(abs(c) ** e, c)
    n = Vector((math.copysign(abs(y / HULL_A) ** (HULL_N - 1), y) / HULL_A,
                math.copysign(abs(z / HULL_B) ** (HULL_N - 1), z) / HULL_B)).normalized()
    return y, z, n.x, n.y


def hp(x, phi, off=0.0):
    y, z, ny, nz = sec(phi)
    return Vector((x, y + ny * off, z + nz * off))


def radial(phi):
    _, _, ny, nz = sec(phi)
    return Vector((0, ny, nz))


def plate(b, mat, x0, x1, p0, p1, lift=0.05, thick=0.16, step=3.0, jag0=None, jag1=None):
    """A curved hull plate between two angles; either end can be a callable of phi and can be torn."""
    n = max(1, round(abs(p1 - p0) / step))
    outer, inner, faces = [], [], []
    for i in range(n + 1):
        phi = p0 + (p1 - p0) * i / n
        a = x0(phi) if callable(x0) else x0
        c = x1(phi) if callable(x1) else x1
        if jag0:
            a += jag0(phi)
        if jag1:
            c += jag1(phi)
        c = max(a, c)
        for x in (a, c):
            outer.append(hp(x, phi, lift))
            inner.append(hp(x, phi, lift - thick))
    for i in range(n):
        a0, c0, a1, c1 = 2 * i, 2 * i + 1, 2 * i + 2, 2 * i + 3
        d0, d1 = outer[c0].x - outer[a0].x > 1e-3, outer[c1].x - outer[a1].x > 1e-3
        if d0 and d1:
            faces.append((a0, c0, c1, a1))
        elif d0:
            faces.append((a0, c0, a1))
        elif d1:
            faces.append((a0, c1, a1))
    thicken(b, mat, outer, inner, faces)


def blob(b, mat, xc, pc, rx, rp, seed, n=8, lift=0.13, thick=0.09):
    """An irregular flat patch on the hull skin: centre (xc, phi pc), radii rx in units and rp in degrees."""
    rng = _random.Random(seed)
    rad = [0.55 + 0.45 * rng.random() for _ in range(n)]
    pts = [(xc, pc)]
    for k in (0.5, 1.0):
        pts += [(xc + rx * k * rad[i] * math.cos(2 * math.pi * i / n), pc + rp * k * rad[i] * math.sin(2 * math.pi * i / n))
                for i in range(n)]
    faces = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    faces += [(1 + i, 1 + n + i, 1 + n + (i + 1) % n, 1 + (i + 1) % n) for i in range(n)]
    thicken(b, mat, [hp(x, p, lift) for x, p in pts], [hp(x, p, lift - thick) for x, p in pts], faces)


def rib(b, mat, x, p0, p1, inset=0.2, wx=0.36, hr=0.55, step=6.0):
    """A ring frame arc following the hull section."""
    n = max(1, round(abs(p1 - p0) / step))
    rings = []
    for i in range(n + 1):
        phi = p0 + (p1 - p0) * i / n
        o, nrm, dx = hp(x, phi, -inset), radial(phi), Vector((wx / 2, 0, 0))
        rings.append([o - dx, o + dx, o + dx - nrm * hr, o - dx - nrm * hr])
    b.emit(mat, *loft(rings))


def hull_section(b, rocks):
    """A slice of an old hauler: barrel roof of plates, orange band, window, hatch box; one end torn to the frames."""
    x0, xp = -5.2, -4.6

    def ring(x, off):
        return [hp(x, 360 * k / 48, off) for k in range(48)]

    b.begin("Hull core")
    b.emit("slate", *loft([ring(xp, -0.16), ring(-1.0, -0.16)]))
    plate(b, "rustdk", -1.0, 0.7, -180, 180, lift=-0.16, thick=0.4, step=7.5)

    b.begin("Cut end")
    b.emit("rust", *loft([ring(x0 + 0.15, -0.3), ring(xp + 0.02, 0.1)]))
    b.emit("rustdk", *loft([ring(x0, -0.9), ring(x0 + 0.2, -0.9)]))
    box(b, "steel", (x0 - 0.02, 1.2, -0.1), (0.1, 1.5, 2.3), 0.04)
    box(b, "slate", (x0 - 0.05, 1.2, -0.1), (0.1, 1.1, 1.9), 0.04)
    can(b, "verd", (x0 + 0.02, -1.1, -0.5), (x0 - 0.13, -1.1, -0.5), [(0.9, 0), (0.9, 0.15)], sides=8, phase=0.5)
    can(b, "steel", (x0 - 0.13, -1.1, -0.5), (x0 - 0.25, -1.1, -0.5), [(0.4, 0), (0.4, 0.12)], sides=8, phase=0.5)
    for y, z in ((-1.3, 1.5), (-0.5, 1.75)):
        can(b, "steel", (x0, y, z), (x0 - 0.45, y, z), [(0.22, 0), (0.22, 0.45)], sides=8)

    b.begin("Hull plating")
    rows = [  # phi range, seams, three plate colours (the third runs on into the tear), tear reach, tear depth
        (-17, 17, (-2.6, -0.4), ("pale", "pale", "pale"), lambda p: 3.5 + p * 0.06, 1.0),
        (18.5, 31, (-3.2, -1.1), ("pale", "pale", "pale"), lambda p: 4.7 - (p - 18) * 0.05, 0.8),
        (32.5, 63, (-3.9, -1.7), ("pale", "orange", "orange"), lambda p: 2.6 - (p - 32) * 0.06, 0.7),
        (64.5, 100, (-2.9, -0.9), ("rust", "rust", "rust"), 0.3, 0.45),
        (101.5, 128, (-3.3, -1.2), ("rustdk", "rustdk", "rust"), lambda p: 0.6 + (p - 101) * 0.08, 0.8),
        (129.5, 141, (-3.0, -1.6), ("steel", "rustdk", "steel"), 3.0, 0.6),
        (142.5, 217.5, (-3.1, -1.0), ("rustdk", "steel", "rustdk"), 1.9, 0.7),
        (-141, -129.5, (-2.7, -1.3), ("steel", "rustdk", "steel"), 2.4, 0.6),
        (-128, -101.5, (-3.4, -1.4), ("rust", "rustdk", "rustdk"), 1.5, 0.8),
        (-100, -64.5, (-2.8, -0.8), ("verd", "rust", "verd"), 2.5, 0.8),
        (-63, -41.5, (-3.6, -1.6), ("verd", "verd", "pale"), 2.3, 0.9),
        (-40, -18.5, (-3.1, -1.2), ("pale", "verd", "pale"), 1.2, 0.7),
    ]
    for r, (p0, p1, (s1, s2), mats3, reach, amp) in enumerate(rows):
        plate(b, mats3[0], xp + 0.08, s1 - 0.05, p0, p1, lift=0.04 + 0.05 * (r % 2))
        plate(b, mats3[1], s1 + 0.05, s2 - 0.05, p0, p1, lift=0.04 + 0.05 * ((r + 1) % 2))
        plate(b, mats3[2], s2 + 0.05, reach, p0, p1, lift=0.04 + 0.05 * (r % 2), jag1=jagged(20 + r, amp, 11))

    b.begin("Patches")
    for mat, xc, pc, rx, rp, seed in (("verd", -1.0, 98, 1.25, 17, 3), ("verd", -3.9, 106, 0.7, 12, 4),
                                      ("rust", -1.7, -4, 0.7, 9, 5), ("rust", -3.4, 24, 0.5, 5, 6),
                                      ("pale", -0.4, 44, 0.7, 8, 7), ("rust", -3.4, -84, 0.7, 11, 8),
                                      ("pale", -1.9, 160, 0.8, 12, 9), ("orange", -2.2, -52, 0.6, 7, 10)):
        blob(b, mat, xc, pc, rx, rp, seed)

    b.begin("Window")
    plate(b, "steel", -4.2, -2.5, 53, 81, lift=0.2, thick=0.26)
    for xa, xb in ((-3.98, -3.43), (-3.27, -2.72)):
        plate(b, "slate", xa, xb, 59, 75, lift=0.24, thick=0.1)
    plate(b, "win", -4.2, -3.2, 116, 124, lift=0.14, thick=0.08)
    plate(b, "win", -1.3, -0.5, -86, -79, lift=0.14, thick=0.08)

    b.begin("Torn plating")
    for mat, xa, xb, pa, pb, seed in (("verd", 2.3, 4.3, 103, 136, 31), ("pale", 3.2, 4.6, 36, 56, 33),
                                      ("rust", 3.2, 4.8, -78, -46, 35), ("rustdk", 2.6, 4.2, 152, 200, 37)):
        plate(b, mat, xa, xb, pa, pb, lift=0.0, jag0=jagged(seed, 0.45, 12), jag1=jagged(seed + 1, 0.55, 9))

    b.begin("Frames")
    rib(b, "girder", 0.55, -180, 180)
    rib(b, "girder", 2.4, -162, 128)
    rib(b, "girder", 4.3, -62, 62)
    rib(b, "girder", 4.3, 150, 216)
    for phi, x1 in ((0, 5.3), (42, 4.9), (88, 3.1), (132, 5.6), (180, 5.1), (-135, 4.4), (-90, 5.0), (-45, 4.6)):
        b.prism("girder", hp(-0.2, phi, -0.34), hp(x1, phi, -0.34), 0.4, 0.3, 0.05, up=radial(phi), taper=0.45,
                tlen=0.5)
    for (xa, pa), (xb, pb) in (((0.55, 50), (2.4, 125)), ((0.55, 125), (2.4, 50)), ((2.4, -28), (4.3, 30)),
                               ((0.55, -112), (2.4, -44))):
        b.prism("girder", hp(xa, pa, -0.5), hp(xb, pb, -0.5), 0.44, 0.44, 0.06, taper=1.0)

    b.begin("Deck stub")
    flat(b, "rust", [(-1.0, -3.1), (1.6, -3.1), (2.5, -2.3), (1.9, -1.6), (3.0, -0.9), (2.2, -0.2), (3.3, 0.5),
                     (2.0, 1.1), (2.6, 1.9), (1.4, 3.1), (-1.0, 3.1)], 0.24, T(0, 0, -1.1))
    for p0, p1 in (((-1.0, -1.9, 0.5), (4.2, -2.2, 0.75)), ((-1.0, 1.2, 0.9), (3.9, 1.5, 1.2))):
        b.prism("girder", p0, p1, 0.5, 0.42, 0.07, taper=1.0)
        b.prism("girder", Vector(p1) - Vector((0.1, 0, 0)), Vector(p1) + Vector((0.28, 0, 0.02)), 0.3, 0.7, 0.06,
                taper=1.0)

    b.begin("Roof hatch")
    zt = HULL_B
    box(b, "rust", (-3.5, 0.4, zt + 0.2), (2.3, 1.7, 0.6), 0.3)
    box(b, "pale", (-3.5, 0.4, zt + 0.6), (1.7, 1.15, 0.2), 0.22)
    box(b, "win", (-2.33, 0.4, zt + 0.28), (0.06, 0.8, 0.18), 0.01)
    for y in (-0.25, 1.05):
        box(b, "steel", (-3.5, y, zt + 0.74), (0.5, 0.18, 0.2), 0.05)
    pipe(b, "steel", [(-4.6, 0.4, zt + 0.25), (-5.75, 0.4, zt + 0.25), (-5.75, 0.4, 1.3), (-5.15, 0.4, 1.3)], 0.17,
         bend=0.4, collars="rustdk")


# ---------------------------------------------------------------- engine block

def nozzle(b, y):
    with b.push(T(-0.6, y, 0) @ R("Y", -90)):
        b.lathe("gun", [(0.9, 0.0), (0.9, 0.8), (1.2, 1.1), (1.2, 2.95)], sides=12)
        b.lathe("steel", [(1.3, 1.25), (1.3, 1.6)], sides=12)
        b.lathe("steeldk", [(1.3, 2.05), (1.3, 2.6)], sides=12)
        b.lathe("rustdk", [(1.34, 3.05), (1.34, 3.45), (1.14, 3.45), (1.06, 3.0)], sides=12)
        b.lathe("rustdk", [(1.05, 3.0), (1.05, 3.12)], sides=12)
        b.lathe("slate", [(0.9, 3.1), (0.9, 3.18)], sides=12)
        b.lathe("ember", [(0.74, 3.16), (0.74, 3.24)], sides=12)
        b.lathe("win", [(0.4, 3.22), (0.4, 3.28)], sides=12)


def engine_block(b, rocks):
    """Twin-nozzle engine torn off its mount: ringed cans, angled armour slabs, a grilled vent box, plumbing."""
    for name, y in (("Nozzle A", -1.5), ("Nozzle B", 1.5)):
        b.begin(name, frame=T(-0.6, y, 0))
        nozzle(b, y)
        box(b, "rust", (-1.25, y, 1.12), (0.9, 0.9, 0.3), 0.15)

    b.begin("Engine body")
    for y in (-1.5, 1.5):
        can(b, "rustdk", (-0.6, y, 0), (1.7, y, 0), [(0.95, 0), (0.95, 2.3)], sides=10)
    box(b, "steel", (-1.2, 0, 0), (1.1, 1.3, 1.3), 0.25)
    box(b, "steeldk", (1.0, 0, 0.05), (3.7, 3.0, 2.1), 0.45)
    xbar(b, "rustdk", -0.4, 2.9, 0, -1.0, 2.2, 0.7, 0.25)
    slab(b, "rust", 0.0, 1.3, 0, -1.42, 1.6, 180)
    slab(b, "pale", 1.45, 2.6, 0.2, -1.42, 1.3, 180)
    for x in (0.4, 2.2):
        b.prism("steel", (x, -2.2, -0.95), (x, 2.2, -0.95), 0.3, 0.3, 0.05, taper=1.0)
    can(b, "gun", (-0.3, 0, -1.2), (-0.3, 0, -1.6), [(0.45, 0), (0.45, 0.4)], sides=8)

    b.begin("Armour")
    slab(b, "orange", -0.95, 0.95, -0.15, 1.22, 2.7, 0)
    slab(b, "orange", -0.95, 0.95, -2.02, 0.74, 1.5, 50)
    slab(b, "orange", -0.75, 0.95, 1.78, 0.82, 1.3, -48)
    slab(b, "pale", -0.3, 0.95, -2.62, -0.35, 1.3, 90)
    slab(b, "pale", 1.07, 2.8, 0.0, 1.2, 2.9, 0)
    slab(b, "pale", 1.07, 2.8, -2.02, 0.72, 1.5, 50)
    slab(b, "verd", 1.07, 2.6, -2.62, -0.3, 1.2, 90)
    slab(b, "verd", 1.07, 2.8, 1.85, 0.76, 1.3, -50)
    slab(b, "rust", 0.1, 2.5, 2.62, -0.3, 1.2, -90)
    box(b, "orange", (0.72, -2.74, -0.75), (0.34, 0.08, 0.34), 0.03)
    flat(b, "verd", [(-0.5, -0.45), (0.45, -0.55), (0.6, 0.2), (0.1, 0.55), (-0.5, 0.4)], 0.08,
         T(2.1, -2.12, 0.86) @ R("X", -50))

    b.begin("Vent box")
    box(b, "steel", (1.95, 0, 1.72), (1.9, 1.8, 0.9), 0.3, taper=0.82, tlen=0.3)
    box(b, "slate", (1.95, 0, 2.17), (1.25, 1.15, 0.06), 0.1)
    for k in range(4):
        x = 1.95 - 0.42 + 0.28 * k
        b.prism("girder", (x, -0.55, 2.22), (x, 0.55, 2.22), 0.13, 0.1, 0.02, taper=1.0)

    b.begin("Plumbing")
    pipe(b, "rust", [(2.6, -0.9, 1.65), (3.35, -0.9, 1.65), (3.35, -2.45, 1.65), (3.35, -2.45, 0.45),
                     (2.5, -3.0, 0.45), (1.2, -3.0, 0.45)], 0.13, collars="rustdk")
    pipe(b, "rust", [(3.0, -0.5, 0.95), (3.65, -0.5, 0.95), (3.65, -2.85, 0.95), (3.65, -2.85, -0.55),
                     (2.6, -3.15, -0.55), (0.5, -3.15, -0.55), (0.5, -2.8, -1.0)], 0.13)
    pipe(b, "rust", [(2.8, 1.0, 1.35), (3.4, 1.0, 1.35), (3.4, 2.6, 1.35), (3.4, 2.6, -0.2), (2.0, 3.05, -0.2),
                     (0.2, 3.05, -0.2)], 0.13)
    pipe(b, "orange", [(-0.25, -2.5, -0.5), (-0.25, -3.0, -0.5), (-0.25, -3.0, -1.1), (1.1, -3.0, -1.1),
                       (1.1, -2.5, -1.1)], 0.13)
    pipe(b, "girder", [(-0.75, -1.7, 1.3), (-0.75, -1.7, 2.0), (-0.75, 0.9, 2.0), (-0.75, 0.9, 1.3)], 0.12, bend=0.2)
    can(b, "gun", (0.9, 0.9, 1.3), (0.9, 0.9, 1.75), [(0.32, 0), (0.32, 0.45)], sides=8)
    can(b, "gun", (0.35, 0.55, 1.3), (0.35, 0.55, 1.6), [(0.24, 0), (0.24, 0.3)], sides=8)

    b.begin("Torn mount")
    box(b, "rustdk", (3.0, 0, -0.1), (0.4, 3.4, 1.9), 0.3)
    for p0, p1 in (((3.0, 1.0, 0.3), (4.2, 1.3, 0.6)), ((3.0, -0.3, -0.6), (3.9, -0.5, -0.9))):
        b.prism("girder", p0, p1, 0.42, 0.42, 0.07, taper=0.3, tlen=0.5)
    flat(b, "rustdk", [(0, -1.0), (0.6, -0.8), (0.25, -0.3), (0.75, 0.2), (0.3, 0.5), (0.45, 1.0), (0, 1.0)], 0.12,
         T(3.2, 1.72, -0.1) @ R("X", 90))


# ---------------------------------------------------------------- salvage pod

def salvage_pod(b, rocks):
    """A lit work pod: faceted nose with amber ports, verdigris deck, open winch drum, bumper pipes, harpoon."""
    b.begin("Pod body")
    shell(b, "tan", [(-2.05, 1.25, 1.1, 0.3, -0.05), (-1.25, 2.1, 1.9, 0.5, 0.0), (-0.55, 2.2, 2.0, 0.5, 0.0)])
    shell(b, "rust", [(-0.5, 2.2, 1.3, 0.4, -0.35), (2.3, 2.2, 1.3, 0.4, -0.35)])
    shell(b, "verd", [(-0.5, 2.0, 0.75, 0.3, 0.62), (1.0, 2.0, 0.75, 0.3, 0.62)])
    box(b, "steeldk", (-2.07, 0, -0.05), (0.06, 0.95, 0.82), 0.02)
    box(b, "win", (-2.1, 0, -0.05), (0.06, 0.68, 0.56), 0.02)
    slope = T(-1.64, 0, 0.8) @ R("Y", -29.4)
    flat(b, "steeldk", [(-0.2, -0.5), (0.2, -0.5), (0.2, 0.5), (-0.2, 0.5)], 0.05, slope)
    flat(b, "win", [(-0.09, -0.38), (0.09, -0.38), (0.09, 0.38), (-0.09, 0.38)], 0.1, slope)
    for s in (1, -1):
        box(b, "steeldk", (-0.9, s * 1.11, 0.05), (0.36, 0.05, 0.84), 0.02)
        box(b, "win", (-0.9, s * 1.14, 0.05), (0.2, 0.05, 0.66), 0.02)
    box(b, "orange", (-0.95, -0.5, 1.0), (0.55, 0.8, 0.08), 0.1)
    box(b, "verd", (-1.0, 0.6, 1.0), (0.45, 0.6, 0.08), 0.08)
    box(b, "verd", (-1.55, -0.95, -0.1), (0.5, 0.08, 0.7), 0.03)
    box(b, "steel", (0.25, 0, 1.17), (1.05, 0.95, 0.4), 0.2, taper=0.8, tlen=0.2)
    box(b, "pale", (0.25, 0, 1.42), (0.6, 0.55, 0.12), 0.1)
    box(b, "orange", (1.2, -1.13, -0.35), (0.9, 0.06, 0.6), 0.03)
    can(b, "steeldk", (2.3, 0, -0.35), (2.62, 0, -0.35), [(0.45, 0), (0.58, 0.32)], sides=8)
    can(b, "orange", (0.2, -1.2, -0.9), (1.6, -1.2, -0.9), [(0.22, 0), (0.36, 0.12), (0.36, 1.28), (0.22, 1.4)],
        sides=8)
    can(b, "rust", (-0.02, -1.2, -0.9), (0.2, -1.2, -0.9), [(0.14, 0), (0.24, 0.08), (0.24, 0.22)], sides=8)
    box(b, "steel", (1.15, 0.75, 1.08), (0.32, 0.32, 0.18), 0.06)
    b.prism("steeldk", (1.15, 0.75, 1.1), (1.15, 0.75, 2.45), 0.09, 0.09, 0.02, taper=1.0)
    box(b, "win", (1.15, 0.75, 2.6), (0.18, 0.18, 0.36), 0.05)

    box(b, "steel", (1.2, 0, -1.03), (1.6, 1.1, 0.1), 0.15)
    for s in (1, -1):
        b.prism("steeldk", (-0.3, s * 0.75, -1.08), (2.1, s * 0.75, -1.08), 0.16, 0.16, 0.03, taper=0.6, tlen=0.2)

    b.begin("Winch")
    coil = []
    for k in range(6):
        d = 0.18 * k
        coil += [(0.5, d + 0.02), (0.6, d + 0.06), (0.6, d + 0.12), (0.5, d + 0.16)]
    can(b, "steeldk", (1.12, 0, 0.92), (2.2, 0, 0.92), coil, sides=10)
    can(b, "rust", (1.02, 0, 0.92), (1.14, 0, 0.92), [(0.8, 0), (0.8, 0.12)], sides=10)
    can(b, "rust", (2.18, 0, 0.92), (2.32, 0, 0.92), [(0.8, 0), (0.8, 0.14)], sides=10)
    for s in (1, -1):
        b.prism("steel", (1.0, s * 0.98, 1.0), (2.36, s * 0.98, 1.0), 0.2, 0.2, 0.04, taper=1.0)
        b.prism("steel", (2.27, s * 0.98, 0.3), (2.27, s * 0.98, 1.0), 0.2, 0.2, 0.04, taper=1.0)

    b.begin("Bumper pipes")
    for s in (1, -1):
        pipe(b, "orange", [(-1.5, s * 0.95, 0.1), (-1.5, s * 1.75, 0.1), (0.35, s * 1.75, 0.1), (0.35, s * 1.1, 0.1)],
             0.12, bend=0.3)
        pipe(b, "orange", [(-1.0, s * 0.8, 0.9), (-1.0, s * 0.8, 1.55), (0.85, s * 0.8, 1.55), (0.85, s * 0.8, 1.0)],
             0.11, bend=0.28)
    pipe(b, "orange", [(1.5, -1.1, 0.12), (1.5, -1.62, 0.12), (2.95, -1.62, 0.12), (2.95, 1.62, 0.12),
                       (1.5, 1.62, 0.12), (1.5, 1.1, 0.12)], 0.12, bend=0.4)

    b.begin("Harpoon cable")
    cable = [(1.65, -0.5, 0.6), (1.75, -1.45, 0.25), (2.0, -2.5, 0.0), (1.6, -3.9, 0.0), (0.2, -4.7, 0.0),
             (-1.3, -4.6, 0.0), (-2.4, -5.2, 0.0), (-3.0, -6.0, 0.0)]
    tube(b, "rope", cable, 0.075, smooth=6)

    tip = Vector(cable[-1])
    d = (tip - Vector(cable[-2])).normalized()
    frame = Matrix.Translation(tip) @ d.to_track_quat("X", "Z").to_matrix().to_4x4() @ Matrix.Scale(1.25, 4)
    b.begin("Harpoon", frame=frame)
    with b.push(frame):
        can(b, "steel", (-0.05, 0, 0), (0.3, 0, 0), [(0.2, 0), (0.2, 0.35)], sides=8)
        can(b, "orange", (0.3, 0, 0), (1.15, 0, 0), [(0.13, 0), (0.13, 0.85)], sides=8)
        can(b, "steel", (0.55, 0, 0), (0.75, 0, 0), [(0.19, 0), (0.19, 0.2)], sides=8)
        can(b, "rust", (1.0, 0, 0), (1.3, 0, 0), [(0.22, 0), (0.22, 0.3)], sides=8)
        can(b, "pale", (1.3, 0, 0), (1.95, 0, 0), [(0.17, 0), (0.02, 0.65)], sides=6)
        for s in (1, -1):
            flat(b, "pale", [(1.6, s * 0.08), (1.5, s * 0.5), (0.95, s * 0.95), (0.5, s * 0.92), (1.0, s * 0.58),
                             (1.1, s * 0.1)], 0.12)


PIECES = {
    "hull-section": (hull_section, 14.5, "SHOAL WRECK  /  BROKEN HULL SECTION",
                     "A 10 u slice of a hauler: barrel roof of plates, orange band, window, hatch box, one end torn "
                     "back to the frames."),
    "engine-block": (engine_block, 12.0, "SHOAL WRECK  /  ENGINE BLOCK, TWIN NOZZLES",
                     "8 u: two ringed nozzles with a dull ember, angled armour slabs, a grilled vent box, plumbing, "
                     "torn mount."),
    "salvage-pod": (salvage_pod, 11.5, "SHOAL WRECK  /  SALVAGE POD WITH HARPOON CABLE",
                    "A 5 u lit work pod: faceted nose with amber ports, open winch drum, bumper pipes, cable and a "
                    "two-barb harpoon."),
}

# Per piece: ink shell width, the three-quarter view that matches the concept crop, and whether it is cover.
SPEC = {
    "hull-section": dict(ink=0.09, yaw=-4, tilt=-40, turn=-24, ortho=13.5, cover=True),
    "engine-block": dict(ink=0.08, yaw=42, tilt=-42, ortho=11.5, cover=True),
    "salvage-pod": dict(ink=0.06, yaw=35, tilt=-42, ortho=11.5, cover=False),
}
NO_COVER = ("Harpoon cable", "Harpoon")
CONCEPT_RES = 1100
SUN_SHEET = (0.58, -0.6, -0.55)
SUN_CONCEPT = (0.38, 0.22, -0.9)


def aim_sun(direction):
    bpy.data.objects["sun"].rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()


def footprint(root, mats):
    """Convex outline of the solid parts as the top camera sees them."""
    pts = []
    for ob in root.children_recursive:
        if ob.type != "MESH" or ob.name.endswith("/ ink") or any(ob.name.startswith(n) for n in NO_COVER):
            continue
        pts += [(ob.matrix_world @ v.co).to_2d() for v in ob.data.vertices]
    ring = [pts[i] for i in _geometry.convex_hull_2d(pts)]
    bm = bmesh.new()
    for p0, p1 in zip(ring, ring[1:] + ring[:1]):
        d = (p1 - p0).normalized()
        nrm = Vector((-d.y, d.x)) * 0.07
        bm.faces.new([bm.verts.new((*(p + o), 30.0)) for p, o in ((p0, -nrm), (p1, -nrm), (p1, nrm), (p0, nrm))])
    me = bpy.data.meshes.new("Collider footprint")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mats["foot"])
    ob = bpy.data.objects.new("Collider footprint (top view only)", me)
    ob.visible_shadow = False
    return ob


def centre(root):
    """Slide the piece so its view-plane bounds sit on the camera axis."""
    root.location = (0, 0, 0)
    bpy.context.view_layer.update()
    pts = [ob.matrix_world @ v.co for ob in root.children_recursive
           if ob.type == "MESH" and not ob.name.endswith("/ ink") and not ob.name.startswith("Collider")
           for v in ob.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts)))
    root.location = (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, 0)


def build(tag, scene, mats):
    global INK
    INK = SPEC[tag]["ink"]
    out = build_piece(tag, scene, mats)
    INK = STATION_INK
    return out


def game_frame(scene, mats, tag, size, tilt, path):
    """True game size: 1280x720, ortho half-height `size`, the piece left, the repair station right, ship between."""
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    scene.camera.data.ortho_scale = 2 * size * GAME_W / GAME_H
    b, root, _ = build(tag, scene, mats)
    piece_w = (b.high - b.low).x
    root.rotation_quaternion = TILT if tilt else Quaternion()
    gap = 6.0
    ax = piece_w / 2 + gap + 15.0
    root.location = (-ax / 2, 0, 0)
    a = Builder(1.0)
    turn = (R("Z", 30) @ R("X", -25)) if tilt else Matrix.Identity(4)
    with a.push(T(ax / 2, 0, 0) @ turn @ Matrix.Scale(ARMORY_SCALE, 4)):
        drum(a)
    a.finish("Repair station (scale reference)", mats, scene)
    ship(scene, (ax / 2 - 15.0 - gap / 2, -3.0, 6.0), heading=-35)
    render(scene, path)


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    mats = materials()
    mats["foot"] = glow("foot", FOOTPRINT)
    mats["ember"] = glow("ember", GLOW["ember"])
    facts = {}
    for tag in WANT or list(PIECES):
        _, ortho, title, sub = PIECES[tag]
        spec = SPEC[tag]
        clear_scene()
        b, root, tris = build(tag, scene, mats)
        bpy.context.view_layer.update()
        foot = footprint(root, mats) if spec["cover"] else None
        if foot:
            ref = bpy.data.collections.new("Reference")
            scene.collection.children.link(ref)
            ref.objects.link(foot)
            foot.parent = root
            foot.hide_render = True

        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = (Quaternion((0, 1, 0), radians(spec.get("turn", 0)))
                                    @ Quaternion((1, 0, 0), radians(spec["tilt"]))
                                    @ Quaternion((0, 0, 1), radians(spec["yaw"])))
        centre(root)
        render(scene, f"{OUT}/{tag}-concept-view.png")

        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        views = VIEWS + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(3, seed=1830))] + [("tilt", TILT)]
        if QUICK:
            views = [VIEWS[0], ("tilt", TILT)]
        for label, q in views:
            root.rotation_quaternion = q
            centre(root)
            if foot:
                foot.hide_render = label != "top"
            render(scene, f"{OUT}/{tag}-{label}.png")
        root.rotation_quaternion = Quaternion()
        root.location = (0, 0, 0)
        if foot:
            foot.hide_render = False
        size = b.high - b.low
        facts[tag] = {"title": title, "sub": sub, "size_u": [round(v, 1) for v in size],
                      "size_ship_lengths": round(max(size.x, size.y) / SHIP_LEN, 1), "tris": tris,
                      "cover": spec["cover"], "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        if QUICK:
            continue
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        for sz, tilt in ((25, False), (15, True)):
            game_frame(scene, mats, tag, sz, tilt, f"{OUT}/{tag}-game-z{sz}{'-tilt' if tilt else ''}.png")
    if not QUICK:
        Path(f"{OUT}/facts.json").write_text(json.dumps(facts, indent=1), encoding="utf-8")


main()
