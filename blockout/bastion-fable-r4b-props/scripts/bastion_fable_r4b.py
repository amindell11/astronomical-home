"""Bastion props round 4b: two rebuilds after the owner's notes on round 4.

- Buoy A's pennant was a stiff candy-striped strip. It is now a ragged red cloth pennant on a small crossbar, as
  in concept p1 top-left, with two painted bone bars.
- The half slab read as a flat wall. It is now a thick broken armour slab with layered plates, as in concept p7
  top-left.

Runs on top of ../../bastion-fable-r4-props/scripts/bastion_fable_r4.py:
  blender -b --factory-startup --python bastion_fable_r4b.py -- <out dir> <dir with Vanguard + Asteroid blends> buoy-a half-slab
"""
from pathlib import Path

_r4b = Path(__file__).resolve()
_r4_path = _r4b.parents[2] / "bastion-fable-r4-props" / "scripts" / "bastion_fable_r4.py"
_r4_text = _r4_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r4_path)
exec(compile(_r4_text, str(_r4_path), "exec"), globals())
__file__ = str(_r4b)

_r4_painters = _painters


def _painters():
    d = _r4_painters()
    d["pennant_red"] = lambda u, v: (RED, BONE, (np.abs(u - 0.34 - 0.1 * v) < 0.035) | (np.abs(u - 0.47 - 0.1 * v) < 0.035))
    return d


def cloth(b, key, length, width, seed=1, amp=0.25, tatter=0.4, ns=16, nt=7, taper=0.12, curl=0.1, waves=6.5):
    """Heavy cloth caught mid-swing: local X is the fly, Y the hoist, Z the ripple. The fly end hangs in tatters."""
    rng = _rnd.Random(seed)
    p1, p2 = rng.random() * 6, rng.random() * 6
    body = 1.0 - tatter

    def pt(s, t, off):
        x = s * length
        y = (t - 0.5) * width * (1 - taper * s) + curl * width * s * s * math.sin(3 * s + p1)
        z = amp * (0.3 + s) * math.sin(waves * s + 1.4 * t + p1) + 0.45 * amp * s * math.sin(2 * waves * s - 2 * t + p2)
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
    for j in range(nt):
        reach = tatter * (0.35 + 0.65 * rng.random())
        t0, t1, steps = j / nt, (j + 1) / nt, 4
        tm = (t0 + t1) / 2 + 0.3 * (rng.random() - 0.5) / nt
        outer, inner = [], []
        for i in range(steps + 1):
            f = i / steps
            w = (1 - f) ** 0.8
            for t in (tm + (t0 - tm) * w, tm + (t1 - tm) * w):
                outer.append(pt(body + reach * f, t, 0.03))
                inner.append(pt(body + reach * f, t, -0.03))
        thicken(b, name, outer, inner, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(steps)])


def buoy_a(b, rocks=None):
    """Concept p1, top-left: a fat red spindle in a dark frame, lamp at each end, three bone fins, a ragged pennant."""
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
    b.prism("steeldk", (0.3, 0.25, 1.1), (0.5, 0.42, 2.2), 0.08, 0.08, 0.02, taper=1.0)
    box(b, "win", (0.51, 0.43, 2.27), (0.12, 0.12, 0.12), 0.03)
    b.prism("steeldk", (0.4, 0.4, 2.02), (1.0, 0.46, 1.96), 0.06, 0.06, 0.015, taper=1.0)
    tube(b, "steeldk", [(0.5, 0.42, 2.18), (0.75, 0.45, 2.05), (0.98, 0.46, 1.97)], 0.02)
    with b.push(T(0.52, 0.44, 1.9) @ R("Z", 10) @ R("X", 90) @ R("Z", -16)):
        cloth(b, "pennant_red", 2.2, 0.5, seed=11, amp=0.2, tatter=0.42, ns=18, nt=3, taper=0.35, curl=0.7, waves=9.0)
    b.begin("Cables A", parent="Buoy A")
    tube(b, "steeldk", [(0.9, -0.45, -0.55), (1.05, -0.2, -1.2), (0.7, 0.35, -1.3), (0.55, 0.65, -0.8)], 0.035)
    tube(b, "steeldk", [(-0.85, -0.5, -0.5), (-0.9, -0.1, -1.05), (-0.5, 0.5, -1.0)], 0.035)


def half_slab(b, rocks=None):
    """Concept p7, top-left: a thick slab of salvaged armour, bitten along the top, plates layered over a dark
    core, a chunky bone block at each end, cables slung underneath."""
    face = R("X", 90)   # flat() outlines below are (x, z); thickness runs along Y
    b.begin("Slab core")
    with b.push(face):
        flat(b, "steeldk", [(-1.95, -1.0), (1.95, -1.0), (1.95, 0.7), (1.3, 0.75), (1.0, 0.42), (0.55, 0.6), (0.15, 0.3),
                            (-0.35, 0.5), (-0.75, 0.8), (-1.95, 0.85)], 1.05)
    xbar(b, "steel", -2.0, 2.0, 0, -1.1, 0.7, 0.3, 0.08)

    b.begin("Armour plates", parent="Slab core")
    front = [("red", [(-1.9, -0.75), (-0.25, -0.75), (-0.2, 0.55), (-0.55, 0.82), (-0.9, 1.0), (-1.9, 1.02)], 0.2, -0.62),
             ("red", [(-0.12, -0.8), (1.9, -0.8), (1.9, 0.9), (1.4, 0.95), (1.05, 0.6), (0.6, 0.78), (0.2, 0.45),
                      (-0.12, 0.5)], 0.16, -0.6),
             ("oxblood", [(-1.7, -1.18), (1.5, -1.18), (1.65, -0.7), (-1.55, -0.66)], 0.14, -0.72),
             ("ivory", [(-1.92, 0.72), (-1.0, 0.76), (-0.92, 1.12), (-1.92, 1.14)], 0.16, -0.74)]
    back = [("red", [(-1.9, -0.8), (0.6, -0.8), (0.55, 0.4), (0.1, 0.36), (-0.4, 0.62), (-0.8, 0.9), (-1.9, 0.95)], 0.18, 0.61),
            ("oxblood", [(0.72, -0.9), (1.9, -0.9), (1.9, 0.85), (1.35, 0.88), (1.0, 0.5), (0.72, 0.6)], 0.2, 0.62),
            ("ivory", [(0.95, 0.5), (1.92, 0.55), (1.92, 1.0), (1.3, 1.0)], 0.14, 0.74)]
    for mat, outline, thick, y in front + back:
        with b.push(T(0, y, 0) @ face):
            flat(b, mat, outline, thick)
    box(b, "ivory", (-1.35, 0, 0.98), (1.1, 1.3, 0.22), 0.1)
    box(b, "ivorydk", (1.6, 0.05, 0.84), (0.6, 1.25, 0.2), 0.08)
    mark(b, "tally_red", (-1.05, -0.72, 0.15), (0.95, 0, 0), (0, 0, 0.55))
    mark(b, "chev_red", (1.0, -0.68, -0.05), (0.8, 0, 0), (0, 0, 0.8))
    mark(b, "chev_red", (-0.7, 0.7, -0.1), (-0.8, 0, 0), (0, 0, 0.8))
    box(b, "steel", (-0.32, -0.74, -0.25), (0.5, 0.08, 0.62), 0.03)
    box(b, "steel", (1.55, -0.7, 0.55), (0.55, 0.08, 0.4), 0.03)

    b.begin("End blocks", parent="Slab core")
    box(b, "ivory", (-2.5, 0, 0.05), (1.15, 1.75, 2.7), 0.3, taper=0.84, tlen=0.5)
    box(b, "ivorydk", (-2.55, 0.1, -0.85), (1.3, 1.9, 0.6), 0.3)
    box(b, "ivory", (2.45, 0.05, -0.2), (1.05, 1.6, 2.2), 0.28, taper=0.84, tlen=0.45)
    box(b, "ivory", (2.3, -0.3, 0.95), (0.7, 0.8, 0.5), 0.18)
    for x, z in ((-2.5, 1.42), (2.3, 1.22)):
        box(b, "steeldk", (x, -0.05 if x < 0 else -0.3, z), (0.62, 0.7, 0.1), 0.08)
        box(b, "lamp", (x, -0.05 if x < 0 else -0.3, z + 0.06), (0.42, 0.48, 0.08), 0.05)
    box(b, "red", (-3.12, 0, -0.2), (0.22, 1.0, 1.0), 0.06)
    box(b, "red", (3.02, 0.05, -0.5), (0.2, 0.9, 0.8), 0.06)
    box(b, "steel", (-1.95, -0.78, 0.2), (0.5, 0.1, 0.5), 0.03)

    b.begin("Underside", parent="Slab core")
    tube(b, "steel", [(-1.8, 0.15, -1.25), (-0.8, 0.2, -1.55), (0.6, 0.15, -1.55), (1.7, 0.1, -1.25)], 0.1)
    tube(b, "steeldk", [(-2.3, -0.5, -1.3), (-1.4, -0.6, -2.0), (-0.3, -0.4, -1.9), (0.3, -0.3, -1.35)], 0.045)
    tube(b, "steeldk", [(0.2, 0.5, -1.3), (1.0, 0.7, -1.95), (2.0, 0.5, -1.7), (2.4, 0.3, -1.3)], 0.045)
    tube(b, "steeldk", [(-0.9, 0.1, -1.5), (-0.6, -0.2, -2.2), (0.2, 0.0, -2.1)], 0.035)
    for x in (-0.6, 0.8):
        box(b, "steeldk", (x, -0.25, -1.34), (0.5, 0.4, 0.2), 0.06)
        box(b, "lamp", (x, -0.25, -1.47), (0.36, 0.26, 0.08), 0.03)


PIECES = {
    "buoy-a": (buoy_a, 6.0, "BASTION PROP  /  APPROACH BUOY A", buoy_a.__doc__),
    "half-slab": (half_slab, 8.5, "BASTION PROP  /  HALF SLAB", half_slab.__doc__),
}
SPEC = {
    "buoy-a": dict(ink=0.045, yaw=-20, tilt=-62, turn=18, ortho=5.6),
    "half-slab": dict(ink=0.06, yaw=-16, tilt=-48, turn=14, ortho=8.4),
}

main()
