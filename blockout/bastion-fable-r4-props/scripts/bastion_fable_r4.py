"""Bastion props from the round 2 concepts, Fable round 4: two approach buoys, the cloth clan standard, a chained
caltrop group, a conduit run, the generator pod, the half slab and the relay.

Targets are the picked variants in concepts/r2-bastion-props/out/. Livery (chevron, tally marks, stripes, the
banner) is paint: generated images projected onto the plate or cloth that carries them, never raised geometry.
The projection is object-space through an empty per painted part; it is not UV-baked yet.

Runs on top of ../../bastion-fable-r3-props/scripts/bastion_fable_r3.py:
  blender -b --factory-startup --python bastion_fable_r4.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [quick]
"""
import random as _rnd
from pathlib import Path

import numpy as np

_r4 = Path(__file__).resolve()
_base4 = _r4.parents[2] / "bastion-fable-r3-props" / "scripts" / "bastion_fable_r3.py"
_base4_text = _base4.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_base4)
exec(compile(_base4_text, str(_base4), "exec"), globals())
__file__ = str(_r4)

PALETTE_WIN = "#FFB868"
GLOW["lamp"] = "#FFA550"
MATS = {}
RED, BONE, STEELDK = PALETTE["red"], PALETTE["ivory"], PALETTE["steeldk"]
HANG = Matrix(((0, 1, 0, 0), (0, 0, -1, 0), (-1, 0, 0, 0), (0, 0, 0, 1)))   # cloth length down, face toward -Y


# ---------------------------------------------------------------- paint

def _rgb(hexcol):
    h = hexcol.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)] + [1.0], np.float32)


def _chevron(u, v):
    x = np.abs(u - 0.5)
    top = 0.76 - 1.25 * x
    return (x < 0.36) & (v < top) & (v > top - 0.2)


def _tally(u, v, u0=0.18, u1=0.82, v0=0.25, v1=0.75):
    s, t = (u - u0) / (u1 - u0), (v - v0) / (v1 - v0)
    strokes = sum((np.abs(s - c) < 0.045) for c in (0.14, 0.38, 0.62, 0.86)) > 0
    slash = np.abs(t - (0.2 + 0.6 * s)) < 0.07
    return (strokes | slash) & (s > -0.05) & (s < 1.05) & (t > 0) & (t < 1)


def _painters():
    return {
        "chev_red": lambda u, v: (RED, BONE, _chevron(u, v)),
        "tally_red": lambda u, v: (RED, BONE, _tally(u, v)),
        "tally_bone": lambda u, v: (BONE, STEELDK, _tally(u, v)),
        "stripe_red": lambda u, v: (RED, BONE, ((u * 5 + v) % 1.0) < 0.42),
        "banner_red": lambda u, v: (RED, BONE, _chevron(v, 0.2 + u * 0.75) & (u > 0.12)
                                    | _tally(u, v, 0.7, 0.86, 0.1, 0.3) | (u < 0.035)),
        "banner_bone": lambda u, v: (BONE, RED, _chevron(v, 0.15 + u * 1.1) & (u < 0.62)
                                     | ((u > 0.7) & (((u * 6) % 1.0) < 0.45))),
    }


def paint(key, size=256):
    name = f"paint-{key}"
    if name in bpy.data.images:
        return bpy.data.images[name]
    v, u = np.mgrid[0:size, 0:size].astype(np.float32) / (size - 1)
    base, ink, mask = _painters()[key](u, v)
    px = np.where(mask[..., None], _rgb(ink), _rgb(base)).astype(np.float32)
    im = bpy.data.images.new(name, size, size)
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


def paint_material(name, key):
    """The cel ramp with its colour read from a painted image, projected through an empty's local XY square."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    coord = nt.nodes.new("ShaderNodeTexCoord")
    coord.name = "PaintCoord"
    shift = nt.nodes.new("ShaderNodeMapping")
    shift.inputs["Location"].default_value = (0.5, 0.5, 0)
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image, tex.extension = paint(key), "EXTEND"
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    to_rgb = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, (0, 0, 0, 1)
    cr.elements[1].position, cr.elements[1].color = SHADE_MID, (0.55, 0.55, 0.55, 1)
    top = cr.elements.new(SHADE_LIT)
    top.color = (1, 1, 1, 1)
    shade = nt.nodes.new("ShaderNodeMix")
    shade.data_type, shade.blend_type = "RGBA", "MULTIPLY"
    shade.inputs[0].default_value = 1.0
    sa, sb = colour_sockets(shade.inputs)[:2]
    sb.default_value = (0.40, 0.40, 0.62, 1.0)
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a, b_ = colour_sockets(mix.inputs)[:2]
    emit = nt.nodes.new("ShaderNodeEmission")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(coord.outputs["Object"], shift.inputs["Vector"])
    nt.links.new(shift.outputs["Vector"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], sa)
    nt.links.new(colour_sockets(shade.outputs)[0], a)
    nt.links.new(tex.outputs["Color"], b_)
    nt.links.new(diff.outputs[0], to_rgb.inputs[0])
    nt.links.new(to_rgb.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], mix.inputs[0])
    nt.links.new(colour_sockets(mix.outputs)[0], emit.inputs[0])
    nt.links.new(emit.outputs[0], out.inputs[0])
    m.diffuse_color = srgb(_painters()[key](np.zeros(1), np.zeros(1))[0])
    return m


def _register(b, key, origin, u, v, ink=True):
    """Make the material for one painted part and remember where its projector goes (root space)."""
    name = f"paint{len(MATS)}-{key}"
    MATS[name] = paint_material(name, key)
    if not ink:
        GLOW[name] = "#000000"   # the builder skips the ink shell for anything listed here
    n = u.cross(v).normalized()
    c = origin + u / 2 + v / 2
    b.__dict__.setdefault("paints", []).append(
        (name, Matrix(((u.x, v.x, n.x, c.x), (u.y, v.y, n.y, c.y), (u.z, v.z, n.z, c.z), (0, 0, 0, 1)))))
    return name


def painted(b, key, quad, thick=0.1, ink=True):
    """A plate that carries paint. quad runs bottom-left, bottom-right, top-right, top-left seen from outside."""
    q = [Vector(p) for p in quad]
    nl = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
    w = [b.stack[-1] @ p for p in q]
    name = _register(b, key, w[0], w[1] - w[0], w[3] - w[0], ink)
    thicken(b, name, q, [p - nl * thick for p in q], [(0, 1, 2, 3)])


def mark(b, key, centre, u, v):
    """Paint on an existing flat face: a paper-thin, ink-free patch of that face's colour plus the marking."""
    c, u, v = Vector(centre), Vector(u), Vector(v)
    n = u.cross(v).normalized() * 0.012
    painted(b, key, [c - u / 2 - v / 2 + n, c + u / 2 - v / 2 + n, c + u / 2 + v / 2 + n, c - u / 2 + v / 2 + n],
            thick=0.02, ink=False)


def facet_paint(b, key, r0, z0, r1, z1, k, n=8, phase=0.5, su=0.85, sv=0.85, proud=0.1, thick=0.15):
    """Like `facet`, but the plate carries paint."""
    def at(r, z, j):
        a = 2 * math.pi * (j + phase) / n
        return Vector((r * math.cos(a), r * math.sin(a), z))

    quad = [at(r0, z0, k), at(r0, z0, k + 1), at(r1, z1, k + 1), at(r1, z1, k)]
    mid = sum(quad, Vector()) / 4
    u = (quad[1] - quad[0]).normalized()
    nrm = (quad[1] - quad[0]).cross(quad[3] - quad[0]).normalized()
    out = []
    for p in quad:
        d = p - mid
        du = u * d.dot(u)
        out.append(mid + du * su + (d - du) * sv + nrm * proud)
    painted(b, key, out, thick)


def cloth(b, key, length, width, seed=1, amp=0.25, tatter=0.4, ns=16, nt=7):
    """Heavy cloth caught mid-swing: local X is the fly, Y the hoist, Z the ripple. The fly end hangs in tatters."""
    rng = _rnd.Random(seed)
    p1, p2 = rng.random() * 6, rng.random() * 6
    body = 1.0 - tatter

    def pt(s, t, off):
        x = s * length
        y = (t - 0.5) * width * (1 - 0.12 * s) + 0.1 * width * s * s * math.sin(3 * s + p1)
        z = amp * (0.25 + s) * math.sin(6.5 * s + 1.4 * t + p1) + 0.45 * amp * s * math.sin(13 * s - 2 * t + p2)
        return Vector((x, y, z + off))

    m = b.stack[-1]
    o = m @ Vector((0, -width / 2, 0))
    name = _register(b, key, o, m.to_3x3() @ Vector((length, 0, 0)), m.to_3x3() @ Vector((0, width, 0)))
    outer, inner, faces = [], [], []
    for i in range(ns + 1):
        for j in range(nt + 1):
            outer.append(pt(body * i / ns, j / nt, 0.03))
            inner.append(pt(body * i / ns, j / nt, -0.03))
    for j in range(nt):
        for i in range(ns):
            a = i * (nt + 1) + j
            faces.append((a, a + nt + 1, a + nt + 2, a + 1))
    thicken(b, name, outer, inner, faces)
    for j in range(nt):   # the fly end: one torn tongue per strip, each its own length, narrowing to a point
        reach = tatter * (0.35 + 0.65 * rng.random())
        t0, t1, steps = j / nt, (j + 1) / nt, 4
        tm = (t0 + t1) / 2 + 0.3 * (rng.random() - 0.5) / nt
        outer, inner, faces = [], [], []
        for i in range(steps + 1):
            f = i / steps
            w = (1 - f) ** 0.8
            for t in (tm + (t0 - tm) * w, tm + (t1 - tm) * w):
                outer.append(pt(body + reach * f, t, 0.03))
                inner.append(pt(body + reach * f, t, -0.03))
        faces = [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(steps)]
        thicken(b, name, outer, inner, faces)


def lamp(b, p0, p1, r, sides=8):
    """A warm lamp: a dark collar and a faceted glowing dome from p0 toward p1."""
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    length = (p1 - p0).length
    can(b, "steeldk", p0 - d * 0.16, p0, [(r * 1.25, 0), (r * 1.25, 0.16)], sides=sides, phase=0.5)
    can(b, "lamp", p0, p1, [(r, 0), (r * 0.85, length * 0.6), (r * 0.4, length)], sides=sides, phase=0.5)


# ---------------------------------------------------------------- props

def buoy_a(b, rocks=None):
    """Concept p1, top-left: a fat red spindle in a dark frame, lamp at each end, three bone fins, a pennant."""
    b.begin("Buoy A")
    b.lathe("steeldk", [(0.4, -1.35), (0.98, -0.4), (0.98, 0.3), (0.52, 1.15), (0.52, 1.2)], sides=8, phase=0.5)
    for k in range(8):
        if k == 5:
            facet_paint(b, "chev_red", 0.98, 0.3, 0.52, 1.15, k, su=0.82, sv=0.84)
        else:
            facet(b, "red", 0.98, 0.3, 0.52, 1.15, k, su=0.82, sv=0.84)
        facet(b, "red", 0.98, -0.4, 0.98, 0.3, k, su=0.84, sv=0.8)
        facet(b, "red", 0.4, -1.35, 0.98, -0.4, k, su=0.8, sv=0.84)
    b.lathe("steeldk", [(1.06, -0.48), (1.06, -0.34)], sides=8, phase=0.5)
    facet(b, "win", 0.98, -0.3, 0.98, 0.2, 5, su=0.5, sv=0.3, proud=0.16, thick=0.06)
    facet(b, "steel", 0.6, -1.0, 0.9, -0.52, 6, su=0.6, sv=0.8, proud=0.2, thick=0.08)
    lamp(b, (0, 0, 1.36), (0, 0, 1.78), 0.4)
    lamp(b, (0, 0, -1.5), (0, 0, -1.78), 0.3)
    b.begin("Fins A", parent="Buoy A")
    for a in (250, 15, 135):
        b.prism("ivory", polar(0.9, a, -0.1), polar(1.9, a, -0.1), 0.22, 1.05, 0.09, taper=0.82, tlen=0.3)
    t, r = polar(1, 340), polar(1, 250)
    mark(b, "tally_bone", polar(1.42, 250, -0.1) + t * 0.11, r * 0.55, Vector((0, 0, 0.5)))
    b.begin("Pennant A", parent="Buoy A")
    b.prism("steeldk", (0.3, 0.25, 1.1), (0.55, 0.45, 2.35), 0.08, 0.08, 0.02, taper=1.0)
    box(b, "win", (0.56, 0.46, 2.42), (0.12, 0.12, 0.12), 0.03)
    with b.push(T(0.55, 0.42, 2.1) @ R("Z", 12) @ R("X", 90)):
        cloth(b, "stripe_red", 1.9, 0.42, seed=5, amp=0.12, tatter=0.35, ns=12, nt=3)
    b.begin("Cables A", parent="Buoy A")
    tube(b, "steeldk", [(0.9, -0.45, -0.55), (1.05, -0.2, -1.2), (0.7, 0.35, -1.3), (0.55, 0.65, -0.8)], 0.035)
    tube(b, "steeldk", [(-0.85, -0.5, -0.5), (-0.9, -0.1, -1.05), (-0.5, 0.5, -1.0)], 0.035)


def buoy_b(b, rocks=None):
    """Concept p1, bottom-right: a taller red buoy with a lit waist, two paddle fins, a boom and a hanging banner."""
    b.begin("Buoy B")
    b.lathe("steeldk", [(0.34, -1.65), (0.8, -0.8), (0.96, -0.22), (0.96, 0.22), (0.5, 1.3), (0.5, 1.36)], sides=8,
            phase=0.5)
    for k in range(8):
        if k == 5:
            facet_paint(b, "tally_red", 0.96, 0.22, 0.5, 1.3, k, su=0.82, sv=0.84)
        else:
            facet(b, "red", 0.96, 0.22, 0.5, 1.3, k, su=0.82, sv=0.84)
        facet(b, "red", 0.8, -0.8, 0.96, -0.22, k, su=0.84, sv=0.8)
        facet(b, "oxblood" if k % 3 else "red", 0.34, -1.65, 0.8, -0.8, k, su=0.8, sv=0.86)
        if k % 2:
            facet(b, "win", 0.96, -0.14, 0.96, 0.14, k, su=0.5, sv=0.5, proud=0.04, thick=0.06)
    facet(b, "steel", 0.9, 0.36, 0.72, 0.78, 6, su=0.7, sv=0.9, proud=0.22, thick=0.08)
    lamp(b, (0, 0, 1.52), (0, 0, 1.92), 0.38)
    lamp(b, (0, 0, -1.8), (0, 0, -2.06), 0.28)
    b.begin("Fins B", parent="Buoy B")
    for a, mat in ((205, "red"), (335, "ivory")):
        b.prism("steel", polar(0.85, a, -0.3), polar(1.25, a, -0.3), 0.2, 0.5, 0.06, taper=1.0)
        b.prism(mat, polar(1.2, a, -0.3), polar(2.0, a, -0.3), 0.26, 1.15, 0.1, up=(0, 0, 1), taper=0.7, tlen=0.3)
    b.begin("Banner B", parent="Buoy B")
    b.prism("steeldk", (0.3, 0, 1.0), (2.15, 0.1, 1.3), 0.1, 0.1, 0.02, taper=1.0)
    box(b, "lamp", (2.22, 0.1, 1.31), (0.14, 0.14, 0.14), 0.04)
    with b.push(T(1.55, 0.0, 1.15) @ HANG):
        cloth(b, "banner_bone", 2.0, 0.78, seed=9, amp=0.1, tatter=0.3, ns=12, nt=4)
    b.begin("Cables B", parent="Buoy B")
    tube(b, "steeldk", [(0.6, 0.02, 1.08), (1.0, -0.15, 0.6), (1.5, 0.03, 1.18)], 0.03)
    tube(b, "steeldk", [(-0.8, -0.5, -0.4), (-0.95, -0.2, -1.3), (-0.5, 0.3, -1.5)], 0.035)


def clan_standard(b, rocks=None):
    """Concept p2, top-left: a lantern hub with a counterweight, a heavy spar, and a cloth banner mid-swing."""
    b.begin("Lantern")
    b.lathe("steeldk", [(0.32, -0.8), (0.66, -0.42), (0.66, 0.42), (0.32, 0.82)], sides=8, phase=0.5)
    for k in range(8):
        facet(b, "win", 0.66, -0.42, 0.66, 0.42, k, su=0.7, sv=0.8, proud=0.02, thick=0.06)
        facet(b, "steel", 0.66, 0.42, 0.32, 0.82, k, su=0.75, sv=0.8, proud=0.04, thick=0.06)
    can(b, "ivory", (0, 0, 0.82), (0, 0, 1.3), [(0.24, 0), (0.03, 0.48)], sides=8, phase=0.5)
    lamp(b, (0, 0, -0.9), (0, 0, -1.25), 0.2)
    b.prism("steeldk", (-0.6, 0, 0.1), (-1.55, 0, 0.36), 0.12, 0.12, 0.03, taper=1.0)
    with b.push(T(-1.78, 0, 0.42)):
        b.lathe("red", [(0.12, -0.27), (0.3, -0.1), (0.3, 0.1), (0.12, 0.27)], sides=8)
    b.begin("Spar", parent="Lantern")
    box(b, "steeldk", (1.05, 0, 0), (0.38, 0.44, 2.9), 0.08)
    for z in (1.5, -1.5):
        box(b, "steel", (1.05, 0, z), (0.54, 0.6, 0.3), 0.1)
    lamp(b, (1.05, 0, -1.65), (1.05, 0, -1.95), 0.16)
    for z in (0.3, -0.3):
        b.prism("steel", (0.55, 0, z), (0.9, 0, z), 0.16, 0.16, 0.03, taper=1.0)
    b.begin("Banner", parent="Lantern")
    with b.push(T(1.25, 0, 0.05) @ R("Z", -8) @ R("X", 90)):
        cloth(b, "banner_red", 4.4, 2.4, seed=3, amp=0.3, tatter=0.5)
    box(b, "steel", (1.75, -0.12, -0.95), (0.7, 0.06, 0.36), 0.03)
    b.begin("Ropes", parent="Lantern")
    tube(b, "steeldk", [(0.2, 0.1, -0.8), (0.7, 0.2, -1.5), (1.4, 0.15, -1.75), (2.3, 0.1, -1.35)], 0.035)
    tube(b, "steeldk", [(1.05, 0.1, 1.6), (2.0, 0.15, 1.55), (3.0, 0.3, 1.2)], 0.03)


def spike4(b, d, length, r):
    d = Vector(d).normalized()
    can(b, "steeldk", d * 0.3, d * 0.58, [(r * 1.15, 0), (r * 1.15, 0.28)], sides=4, phase=0.5)
    can(b, "red", d * 0.58, d * (0.58 + length * 0.42), [(r, 0), (r * 0.7, length * 0.42)], sides=4, phase=0.5)
    can(b, "ivory", d * (0.58 + length * 0.42), d * (0.58 + length * 0.56), [(r * 0.72, 0), (r * 0.62, length * 0.14)],
        sides=4, phase=0.5)
    can(b, "red", d * (0.58 + length * 0.56), d * (0.58 + length * 0.68), [(r * 0.6, 0), (r * 0.5, length * 0.12)],
        sides=4, phase=0.5)
    can(b, "ivory", d * (0.58 + length * 0.68), d * (0.58 + length), [(r * 0.5, 0), (0.03, length * 0.32)], sides=4,
        phase=0.5)


def heavy_caltrop(b, name, where, scale, turn, crate=True):
    frame = T(*where) @ R("Z", turn[0]) @ R("X", turn[1]) @ Matrix.Scale(scale, 4)
    b.begin(name, frame=frame)
    with b.push(frame):
        box(b, "steeldk", (0, 0, 0), (0.95, 0.95, 0.95), 0.22)
        for d in ((1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1)):
            spike4(b, d, 1.75, 0.4)
        painted(b, "chev_red", [(-0.32, -0.5, -0.32), (0.32, -0.5, -0.32), (0.32, -0.5, 0.32), (-0.32, -0.5, 0.32)],
                thick=0.08)
        box(b, "lamp", (0.5, 0, -0.1), (0.06, 0.4, 0.22), 0.02)
        box(b, "lamp", (-0.1, 0.5, 0.05), (0.4, 0.06, 0.2), 0.02)
        if crate:
            box(b, "steel", (-0.35, -0.2, 0.62), (0.55, 0.5, 0.35), 0.08)
            b.prism("ivorydk", (-0.35, -0.5, 0.62), (-0.35, 0.1, 0.62), 0.1, 0.4, 0.02, taper=1.0)


def caltrops(b, rocks=None):
    """Concept p3, bottom-left: one heavy caltrop and two smaller ones strung together on a sagging chain."""
    spots = (("Caltrop A", (-1.7, -0.2, 0), 1.0, (20, 15), True), ("Caltrop B", (2.3, 1.6, 0.35), 0.58, (75, -30), False),
             ("Caltrop C", (2.9, -1.5, -0.25), 0.62, (140, 40), True))
    for spot in spots:
        heavy_caltrop(b, *spot)
    b.begin("Chain")
    a, c, e = (Vector(s[1]) for s in spots)
    tube(b, "steeldk", [a + Vector((0.5, 0.2, -0.3)), a.lerp(c, 0.5) + Vector((0, 0, -1.1)), c + Vector((-0.2, -0.2, -0.2))],
         0.045)
    tube(b, "steeldk", [c + Vector((0.1, -0.3, -0.1)), c.lerp(e, 0.5) + Vector((0.5, 0, -0.9)), e + Vector((0, 0.3, 0))],
         0.045)
    tube(b, "steeldk", [a + Vector((0.4, -0.4, -0.2)), a.lerp(e, 0.5) + Vector((0, -0.4, -0.9)), e + Vector((-0.3, 0, -0.1))],
         0.045)


def conduit_run(b, rocks=None):
    """Concept p4, top-left: an armoured red pipe run with heavy clamp collars, a dark bore, lamps and a rail."""
    b.begin("Conduit run")
    with b.push(R("Y", 90)):
        b.lathe("steeldk", [(0.4, -2.75), (0.4, 2.75)], sides=8, phase=0.5)
        b.lathe("slate", [(0.28, 2.75), (0.28, 2.77)], sides=8, phase=0.5)
        b.lathe("slate", [(0.28, -2.77), (0.28, -2.75)], sides=8, phase=0.5)
        for i, (z0, z1) in enumerate(((-2.15, -0.95), (-0.65, 0.55), (0.85, 2.05))):
            b.lathe("oxblood", [(0.5, z0), (0.5, z1)], sides=8, phase=0.5)
            for k in range(8):
                key = {(0, 4): "chev_red", (1, 4): "tally_red", (2, 5): "tally_red"}.get((i, k))
                if key:
                    facet_paint(b, key, 0.5, z0, 0.5, z1, k, su=0.86, sv=0.94, proud=0.06, thick=0.1)
                else:
                    facet(b, "red", 0.5, z0, 0.5, z1, k, su=0.86, sv=0.94, proud=0.06, thick=0.1)
        for zc in (-2.35, -0.8, 0.7, 2.25):
            b.lathe("steel", [(0.62, zc - 0.26), (0.62, zc + 0.26)], sides=8, phase=0.5)
            b.lathe("ivory", [(0.76, zc - 0.16), (0.76, zc + 0.16)], sides=8, phase=0.5)
        b.lathe("ivorydk", [(0.57, 1.25), (0.6, 1.4), (0.57, 1.55)], sides=8, phase=0.5)
    for x in (-2.35, -0.8, 0.7, 2.25):
        box(b, "steeldk", (x, 0, 0.88), (0.3, 0.3, 0.2), 0.06)
        box(b, "steeldk", (x, -0.15, -0.9), (0.42, 0.34, 0.2), 0.06)
        box(b, "lamp", (x, -0.15, -1.03), (0.3, 0.22, 0.08), 0.03)
    tube(b, "steel", [(-2.35, 0, 0.98), (2.25, 0, 0.98)], 0.07, smooth=0)
    box(b, "steel", (1.6, -0.62, -0.5), (0.5, 0.3, 0.36), 0.06)
    b.begin("Lantern drop", parent="Conduit run")
    tube(b, "steeldk", [(-1.6, -0.3, -0.75), (-1.1, -0.35, -1.3), (-0.2, -0.3, -1.25), (0.5, -0.3, -0.85)], 0.035)
    tube(b, "steeldk", [(1.2, -0.3, -0.7), (1.25, -0.3, -1.3)], 0.03, smooth=0)
    box(b, "steeldk", (1.25, -0.3, -1.38), (0.22, 0.22, 0.1), 0.04)
    box(b, "lamp", (1.25, -0.3, -1.55), (0.18, 0.18, 0.24), 0.05)


def generator(b, rocks=None):
    """Concept p5, top-left: a ribbed red dome over a band of glowing panels and a painted belt, with big sockets."""
    prof = [(0.6, -1.75), (1.3, -1.35), (1.85, -0.75), (1.85, -0.05), (1.45, 0.6), (0.72, 1.45), (0.45, 1.6)]
    b.begin("Generator")
    b.lathe("steeldk", prof, sides=8, phase=0.5)
    for k in range(8):
        if k not in (1, 3, 7):
            key = "chev_red" if k in (4, 6) else None
            args = (1.85, -0.75, 1.85, -0.05, k)
            facet_paint(b, key, *args, su=0.8, sv=0.8, proud=0.05, thick=0.12) if key else \
                facet(b, "red", *args, su=0.8, sv=0.8, proud=0.05, thick=0.12)
        facet(b, "hot", 1.85, -0.05, 1.45, 0.6, k, su=0.74, sv=0.72, proud=0.03, thick=0.08)
        if k == 5:
            facet_paint(b, "tally_red", 1.45, 0.6, 0.72, 1.45, k, su=0.62, sv=0.84, proud=0.05, thick=0.12)
        else:
            facet(b, "red", 1.45, 0.6, 0.72, 1.45, k, su=0.62, sv=0.84, proud=0.05, thick=0.12)
        facet(b, "red" if k % 2 else "oxblood", 1.3, -1.35, 1.85, -0.75, k, su=0.74, sv=0.76, proud=0.05, thick=0.12)
        a = 45 * (k + 0.5)
        b.prism("ivory", polar(1.5, a, 0.62), polar(0.74, a, 1.5), 0.3, 0.2, 0.05, up=polar(1, a), taper=0.85, tlen=0.2)
    b.lathe("ivory", [(0.78, 1.45), (0.78, 1.62), (0.5, 1.75)], sides=8, phase=0.5)
    can(b, "lamp", (0, 0, 1.75), (0, 0, 1.84), [(0.34, 0), (0.34, 0.09)], sides=8, phase=0.5)
    b.lathe("ivorydk", [(0.6, -1.9), (0.75, -1.75)], sides=8, phase=0.5)
    lamp(b, (0, 0, -1.9), (0, 0, -2.15), 0.3)
    facet(b, "steel", 1.4, -1.28, 1.75, -0.86, 5, su=0.5, sv=0.9, proud=0.2, thick=0.08)
    b.begin("Sockets", parent="Generator")
    for a in (0, 180, 90):
        can(b, "steel", polar(1.7, a, -0.4), polar(2.4, a, -0.4), [(0.46, 0), (0.46, 0.7)], sides=8)
        can(b, "ivory", polar(2.05, a, -0.4), polar(2.3, a, -0.4), [(0.6, 0), (0.6, 0.25)], sides=8)
        can(b, "lamp", polar(2.3, a, -0.4), polar(2.36, a, -0.4), [(0.53, 0), (0.53, 0.06)], sides=8)
        can(b, "slate", polar(2.4, a, -0.4), polar(2.43, a, -0.4), [(0.3, 0), (0.3, 0.03)], sides=8)
    b.begin("Cable coil", parent="Generator")
    tube(b, "red", [(2.3, 0.45, -0.75), (2.1, 0.9, -1.2), (1.5, 1.1, -1.5), (1.2, 0.6, -1.7), (1.6, 0.2, -1.55),
                    (2.0, 0.6, -1.35)], 0.07)
    tube(b, "steeldk", [(-1.3, -0.6, -1.4), (-1.5, -0.2, -2.0), (-0.9, 0.4, -2.1), (-0.5, 0.6, -1.7)], 0.04)


def half_slab(b, rocks=None):
    """Concept p7, top-left: a red slab with a bitten top edge between two chunky bone end blocks, lamps on top."""
    b.begin("Half slab")
    with b.push(R("X", 90)):
        flat(b, "red", [(-1.95, -1.0), (1.95, -1.0), (1.95, 1.0), (1.25, 1.0), (0.95, 0.7), (0.5, 0.86), (0.1, 0.58),
                        (-0.4, 0.76), (-0.8, 0.96), (-1.95, 1.0)], 0.9)
    xbar(b, "steel", -2.0, 2.0, 0, -1.08, 0.6, 0.3, 0.08)
    mark(b, "tally_red", (-0.95, -0.45, 0.2), (1.0, 0, 0), (0, 0, 0.6))
    mark(b, "chev_red", (1.0, -0.45, -0.05), (0.85, 0, 0), (0, 0, 0.85))
    mark(b, "chev_red", (-0.6, 0.45, -0.1), (-0.85, 0, 0), (0, 0, 0.85))
    box(b, "steel", (-1.65, -0.5, 0.62), (0.62, 0.08, 0.46), 0.03)
    box(b, "steel", (1.6, -0.5, -0.62), (0.62, 0.08, 0.4), 0.03)
    b.begin("End blocks", parent="Half slab")
    for s in (1, -1):
        box(b, "ivory", (s * 2.45, 0, 0), (1.05, 1.5, 2.5), 0.26, taper=0.85, tlen=0.45)
        box(b, "steeldk", (s * 2.45, 0, 1.27), (0.62, 0.8, 0.1), 0.08)
        box(b, "lamp", (s * 2.45, 0, 1.33), (0.42, 0.56, 0.08), 0.05)
        box(b, "red", (s * 3.02, 0, -0.3), (0.2, 0.9, 0.9), 0.06)
        box(b, "lamp", (s * 2.45, 0, -1.3), (0.3, 0.4, 0.08), 0.04)
    b.begin("Underside", parent="Half slab")
    tube(b, "steel", [(-1.7, 0.1, -1.25), (-0.8, 0.15, -1.5), (0.6, 0.1, -1.5), (1.7, 0.1, -1.25)], 0.09)
    for x in (-0.6, 0.7):
        box(b, "steeldk", (x, -0.2, -1.32), (0.5, 0.36, 0.2), 0.06)
        box(b, "lamp", (x, -0.2, -1.45), (0.36, 0.24, 0.08), 0.03)


def relay(b, rocks=None):
    """Concept p7, bottom-right: a red eye in a tilted dark ring with an armoured arc, one claw above and one below."""
    b.begin("Relay ring")
    with b.push(R("X", 14)):
        b.arc("steeldk", 1.8, 0, 359, 0.24, 0.3, 0.06, z=0, taper=1.0, step=12)
        b.arc("red", 1.88, 95, 235, 0.55, 0.78, 0.15, z=0.05, step=10)
        b.arc("ivory", 2.0, 100, 150, 0.36, 0.42, 0.1, z=-0.32, step=10)
        b.arc("ivory", 1.84, -28, 22, 0.5, 0.52, 0.12, z=0, step=10)
        for a in (178, 198, 218, -12, 6):
            b.arc("lamp", 2.18 if a > 90 else 2.1, a, a + 8, 0.06, 0.24, 0.02, z=-0.05, taper=1.0)
        r, t = polar(1, 132), polar(1, 222)
        mark(b, "tally_red", polar(1.88, 132, 0.445), r * 0.42, t * 0.75)
        for a, top in ((62, 1.9), (205, 1.5)):
            b.prism("steeldk", polar(1.8, a, 0.1), polar(1.8, a, top), 0.07, 0.07, 0.02, taper=1.0)
            box(b, "win", tuple(polar(1.8, a, top + 0.06)), (0.1, 0.1, 0.1), 0.03)
    b.begin("Claws", parent="Relay ring")
    with b.push(Matrix.Scale(0.62, 4)):
        claw(b, 118, CLAW_FLOAT)
        with b.push(Matrix.Scale(-1, 4, (0, 0, 1))):
            claw(b, 300, CLAW_FLOAT)
    b.begin("Eye", parent="Relay ring")
    b.lathe("shield", [(1.0 * math.cos(radians(t)), 1.0 * math.sin(radians(t))) for t in range(-75, 76, 30)], sides=12)
    b.begin("Cables", parent="Relay ring")
    tube(b, "steeldk", [(-1.5, -0.9, -0.3), (-1.3, -0.6, -1.3), (-0.2, -0.3, -1.6), (0.8, -0.9, -1.0), (1.2, -1.2, -0.4)],
         0.05)
    tube(b, "steeldk", [(-0.6, 1.6, 0.3), (-0.3, 1.2, -1.0), (0.6, 1.1, -1.2), (1.3, 1.2, 0.2)], 0.04)


PIECES = {
    "buoy-a": (buoy_a, 6.0, "BASTION PROP  /  APPROACH BUOY A", buoy_a.__doc__),
    "buoy-b": (buoy_b, 6.5, "BASTION PROP  /  APPROACH BUOY B", buoy_b.__doc__),
    "clan-standard": (clan_standard, 9.0, "BASTION PROP  /  CLAN STANDARD", clan_standard.__doc__),
    "caltrops": (caltrops, 10.0, "BASTION PROP  /  CHAINED CALTROPS", caltrops.__doc__),
    "conduit-run": (conduit_run, 7.5, "BASTION PROP  /  CONDUIT RUN", conduit_run.__doc__),
    "generator": (generator, 7.0, "BASTION PROP  /  GENERATOR POD", generator.__doc__),
    "half-slab": (half_slab, 8.5, "BASTION PROP  /  HALF SLAB", half_slab.__doc__),
    "relay": (relay, 7.0, "BASTION PROP  /  RELAY", relay.__doc__),
}
SPEC = {
    "buoy-a": dict(ink=0.045, yaw=-20, tilt=-62, turn=18, ortho=5.6),
    "buoy-b": dict(ink=0.045, yaw=-25, tilt=-64, turn=-12, ortho=6.2),
    "clan-standard": dict(ink=0.05, yaw=-18, tilt=-68, turn=10, ortho=8.5),
    "caltrops": dict(ink=0.05, yaw=8, tilt=-42, turn=0, ortho=9.5),
    "conduit-run": dict(ink=0.05, yaw=-14, tilt=-50, turn=12, ortho=7.0),
    "generator": dict(ink=0.055, yaw=-25, tilt=-58, turn=8, ortho=6.5),
    "half-slab": dict(ink=0.06, yaw=-14, tilt=-62, turn=10, ortho=8.0),
    "relay": dict(ink=0.05, yaw=-30, tilt=-66, turn=0, ortho=6.5),
}
GAME_TILT = Quaternion((0, 0, 1), radians(-25)) @ Quaternion((1, 0, 0), radians(-55))


def bind_paints(b, root):
    """Create the projector empty for each painted part and point its material at it."""
    for name, m in getattr(b, "paints", []):
        e = bpy.data.objects.new(f"{name} projector", None)
        e.empty_display_size = 0.2
        root.users_collection[0].objects.link(e)
        e.parent = root
        e.matrix_basis = m
        MATS[name].node_tree.nodes["PaintCoord"].object = e


def build(tag, scene, mats):
    global INK
    INK = SPEC[tag]["ink"]
    b = Builder(1.0)
    PIECES[tag][0](b, None)
    root, tris = b.finish(tag, MATS, scene)
    root.rotation_mode = "QUATERNION"
    bind_paints(b, root)
    INK = STATION_INK
    return b, root, tris


def game_frame(scene, mats, tag, size, path):
    """True game size, the prop tilted as it would be placed: prop left, player ship middle, round 2 gun buoy right."""
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    scene.camera.data.ortho_scale = 2 * size * GAME_W / GAME_H
    b, root, _ = build(tag, scene, mats)
    root.rotation_quaternion = GAME_TILT
    root.location = (-9.0, 0, 0)
    a = Builder(1.0)
    with a.push(T(9.0, 0, 0) @ R("Z", 30) @ R("X", -25)):
        turret_float(a, None)
    a.finish("Gun buoy (scale reference)", MATS, scene)
    ship(scene, (0, -3.0, 6.0), heading=-35)
    render(scene, path)


def vignette(scene, path):
    """The concept scene p8 with the new models: a high three-quarter camera over a gun emplacement."""
    global INK
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = 1536, 1024
    scene.camera.data.ortho_scale = 50
    v = Builder(1.0)
    rocks = Rocks()

    def place(fn, x, y, z=0.0, turn=0.0, tip=(0, 0)):
        with v.push(T(x, y, z) @ R("Z", turn) @ R("X", tip[0]) @ R("Y", tip[1])):
            fn(v, None)

    place(turret_float, 5, 5, 0, -20, (-8, 6))
    place(generator, 18, 14, 2.0, 30, (12, -10))
    conduit(v, "Feed", [(16.2, 13.0, 1.6), (13.0, 10.5, -1.0), (10.5, 8.5, -1.6), (8.3, 6.8, -1.9)])
    place(garrison_dock_float, 14, -9, -1.0, 160, (6, 8))
    place(fuel_tanks, 20.5, -3.5, -0.5, 60, (20, 10))
    place(fuel_tanks, 21, -14, -1.5, 15, (-15, 25))
    place(half_slab, 2, -14, 0.5, 18, (-30, 8))
    place(half_slab, -6, 8, -0.5, -25, (-20, -12))
    place(relay, 7, 19, 1.0, 10, (-35, 10))
    place(clan_standard, -21, 12, 1.0, -10, (-40, -8))
    for i, (x, y) in enumerate(((-19, -13), (-12.5, -9), (-6, -5))):
        place(buoy_a, x - 1.4, y + 2.4, 0.4 * i, 40 * i, (-20, 12))
        place(buoy_b, x + 1.4, y - 2.4, -0.3 * i, 70 * i, (-25, -10))
    with v.push(T(-12, 18, 0.5) @ R("Z", 30) @ R("X", -20)):
        caltrops(v, None)
    with v.push(T(-6, -21, -0.5) @ R("Z", 200) @ R("X", 25) @ Matrix.Scale(0.9, 4)):
        caltrops(v, None)
    for shape, x, y, z, size in (("Asteroid5", -22, -3, -7, 8), ("Asteroid3", 22, 22, -7, 7), ("Asteroid9", 9, -24, -8, 9),
                                 ("Asteroid8", -3, 24, -6, 4), ("Asteroid2", -23, 24, -8, 5), ("Asteroid7", 23, -24, -6, 5)):
        rocks.add(v, shape, (x, y, z), size, (x * 7 % 60, y * 5 % 60, x * y % 180))
    INK = 0.08
    root, _ = v.finish("Vignette", MATS, scene)
    rocks.make(root, MATS, scene)
    INK = STATION_INK
    bind_paints(v, root)
    sh = ship(scene, (0.8, -12.2, 1.2), heading=-70)
    sh.parent = root
    root.rotation_mode = "QUATERNION"
    root.rotation_quaternion = Quaternion((1, 0, 0), radians(-50))
    aim_sun(SUN_CONCEPT)
    render(scene, path)


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    MATS.update(materials())
    for key in ("shield", "beam", "hot", "lamp"):
        MATS[key] = glow(key, GLOW[key])
    facts = {}
    for tag in [t for t in (WANT or list(PIECES)) if t != "vignette"]:
        _, ortho, title, sub = PIECES[tag]
        spec = SPEC[tag]
        clear_scene()
        b, root, tris = build(tag, scene, MATS)
        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = (Quaternion((0, 1, 0), radians(spec["turn"]))
                                    @ Quaternion((1, 0, 0), radians(spec["tilt"]))
                                    @ Quaternion((0, 0, 1), radians(spec["yaw"])))
        centre(root)
        render(scene, f"{OUT}/{tag}-hero.png")
        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        for label, q in (("top", Quaternion()), ("underside", Quaternion((1, 0, 0), math.pi)), ("placed", GAME_TILT)):
            root.rotation_quaternion = q
            centre(root)
            render(scene, f"{OUT}/{tag}-{label}.png")
        root.rotation_quaternion = Quaternion()
        root.location = (0, 0, 0)
        size = b.high - b.low
        facts[tag] = {"title": title, "sub": " ".join(sub.split()), "size_u": [round(x, 1) for x in size], "tris": tris,
                      "paints": len(getattr(b, "paints", [])), "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        if QUICK:
            continue
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        for sz in (25, 15):
            game_frame(scene, MATS, tag, sz, f"{OUT}/{tag}-game-z{sz}.png")
    if not QUICK:
        old = Path(f"{OUT}/facts.json")
        merged = json.loads(old.read_text()) if old.exists() else {}
        merged.update(facts)
        old.write_text(json.dumps(merged, indent=1), encoding="utf-8")
    if not WANT or "vignette" in WANT:
        vignette(scene, f"{OUT}/vignette.png")


main()
