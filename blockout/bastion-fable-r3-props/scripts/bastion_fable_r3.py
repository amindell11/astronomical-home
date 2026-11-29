"""Bastion small props, Fable round 3: approach buoys, clan standard, caltrops, power conduit, generator pod,
fuel tanks, plus slab bits and a relay pylon. Then a layout vignette that arranges them round the round 2 pieces.

No concept art for these; they reuse the part language of rounds 1 and 2 (bone pylons and ribs, red and oxblood
plates, dark steel, warm lights) and all float. Plain props: no rules are implied by the geometry.

Runs on top of ../../bastion-fable-r2/scripts/bastion_fable_r2.py:
  blender -b --factory-startup --python bastion_fable_r3.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [quick]
"""
from pathlib import Path

_r3 = Path(__file__).resolve()
_prev = _r3.parents[2] / "bastion-fable-r2" / "scripts" / "bastion_fable_r2.py"
_prev_text = _prev.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_prev)
exec(compile(_prev_text, str(_prev), "exec"), globals())
__file__ = str(_r3)


# ---------------------------------------------------------------- props

def buoy(b, name, mat, frame=None):
    """One lane marker, 1.9 u across the fins: a spindle with a warm lamp at each end."""
    frame = (frame or Matrix.Identity(4)) @ Matrix.Scale(0.8, 4)
    b.begin(name, frame=frame)
    with b.push(frame):
        b.lathe("steel", [(0.22, -1.15), (0.62, -0.5), (0.62, 0.5), (0.22, 1.15)], sides=8, phase=0.5)
        for k in range(8):
            facet(b, mat, 0.62, -0.5, 0.62, 0.5, k, su=0.8, sv=0.82, proud=0.05, thick=0.1)
            facet(b, mat, 0.62, 0.5, 0.22, 1.15, k, su=0.7, sv=0.75, proud=0.05, thick=0.1)
            facet(b, mat, 0.22, -1.15, 0.62, -0.5, k, su=0.7, sv=0.75, proud=0.05, thick=0.1)
        b.lathe("steeldk", [(0.7, -0.09), (0.7, 0.09)], sides=8, phase=0.5)
        for s in (1, -1):
            can(b, "steeldk", (0, 0, s * 1.15), (0, 0, s * 1.3), [(0.26, 0), (0.26, 0.15)], sides=8, phase=0.5)
            can(b, "win", (0, 0, s * 1.3), (0, 0, s * 1.5), [(0.2, 0), (0.14, 0.2)], sides=8, phase=0.5)
        for a in (0, 90, 180, 270):
            b.prism("oxblood" if mat == "ivory" else "ivory", polar(0.55, a), polar(1.2, a), 0.1, 0.6, 0.03,
                    taper=0.5, tlen=0.4)


def approach_buoys(b, rocks):
    """A pair of lane markers, one red and one bone, each 1.9 u across with a warm lamp top and bottom."""
    buoy(b, "Buoy, red", "red", T(0, 1.6, 0))
    buoy(b, "Buoy, bone", "ivory", T(0, -1.6, 0))


def clan_standard(b, rocks):
    """A 4.6 u floating mast: a lit hub, a boom, and a rigid swallowtail banner plate lying in the play plane."""
    with b.push(Matrix.Scale(0.8, 4)):
        b.begin("Standard hub")
        b.lathe("steel", [(0.2, -0.9), (0.5, -0.35), (0.5, 0.35), (0.2, 0.9)], sides=8, phase=0.5)
        for k in range(8):
            facet(b, "ivory", 0.5, -0.35, 0.5, 0.35, k, su=0.8, sv=0.8, proud=0.05, thick=0.1)
        for s in (1, -1):
            can(b, "win", (0, 0, s * 0.9), (0, 0, s * 1.08), [(0.18, 0), (0.12, 0.18)], sides=8, phase=0.5)
        b.begin("Mast", parent="Standard hub")
        b.prism("steeldk", (0.4, 0, 0), (4.4, 0, 0), 0.18, 0.18, 0.03, taper=1.0)
        b.prism("steeldk", (-0.4, 0, 0), (-1.3, 0, 0), 0.14, 0.14, 0.03, taper=1.0)
        can(b, "oxblood", (-1.3, 0, 0), (-1.7, 0, 0), [(0.2, 0), (0.28, 0.1), (0.28, 0.3), (0.2, 0.4)], sides=8)
        for x in (1.05, 3.55):
            b.prism("steeldk", (x, -1.3, 0), (x, 1.3, 0), 0.14, 0.14, 0.03, taper=1.0)
        b.begin("Banner plate", frame=T(2.4, 0, 0), parent="Standard hub")
        flat(b, "red", [(1.15, -1.15), (4.35, -1.15), (3.7, 0), (4.35, 1.15), (1.15, 1.15)], 0.1)
        for z in (0.07, -0.07):
            flat(b, "ivory", [(1.15, -1.15), (1.5, -1.15), (1.5, 1.15), (1.15, 1.15)], 0.05, T(0, 0, z))
            for s in (1, -1):
                b.prism("ivory", (1.95, s * 0.8, z), (3.05, s * 0.05, z), 0.34, 0.05, 0.01, taper=1.0)


def caltrop(b, name, where, scale, turn):
    frame = T(*where) @ R("Z", turn[0]) @ R("X", turn[1]) @ Matrix.Scale(scale, 4)
    b.begin(name, frame=frame)
    with b.push(frame):
        b.lathe("steeldk", [(0.3, -0.38), (0.5, 0), (0.3, 0.38)], sides=8)
        for d in ((1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1)):
            d = Vector(d).normalized()
            can(b, "steeldk", d * 0.3, d * 0.55, [(0.36, 0), (0.36, 0.25)], sides=6)
            can(b, "red", d * 0.55, d * 1.0, [(0.3, 0), (0.22, 0.45)], sides=6)
            can(b, "ivory", d * 1.0, d * 1.85, [(0.22, 0), (0.02, 0.85)], sides=6)


def caltrop_trio(b, at=(0, 0, 0), tag=""):
    x, y, z = at
    caltrop(b, f"Caltrop B{tag}", (x - 1.0, y + 0.6, z), 0.7, (15, 20))
    caltrop(b, f"Caltrop C{tag}", (x + 1.3, y + 1.0, z + 0.2), 0.58, (70, -35))
    caltrop(b, f"Caltrop D{tag}", (x + 0.6, y - 1.2, z - 0.2), 0.48, (130, 50))


def caltrops(b, rocks):
    """Floating four-spike obstacles, the concept's dragon's teeth with no ground: one alone (2.2 u) and a group of three."""
    caltrop(b, "Caltrop A", (-3.2, 0, 0), 0.7, (40, 25))
    caltrop_trio(b, (1.6, 0, 0))


def conduit(b, name, pts, frame=None):
    """A pipe run with a clamp collar on each straight stretch and a coupler at each end."""
    b.begin(name, frame=frame)
    P = [Vector(p) for p in pts]
    pipe(b, "steel", P, 0.22, bend=0.45)
    for a, c in zip(P, P[1:]):
        d, n = (c - a).normalized(), max(1, round((c - a).length / 1.6))
        for i in range(n):
            mid = a.lerp(c, (i + 0.5) / n)
            can(b, "ivory", mid - d * 0.16, mid + d * 0.16, [(0.34, 0), (0.34, 0.32)], sides=8)
            can(b, "red", mid + d * 0.2, mid + d * 0.3, [(0.27, 0), (0.27, 0.1)], sides=8)
    for a, c in ((P[0], P[1]), (P[-1], P[-2])):
        d = (c - a).normalized()
        can(b, "steeldk", a - d * 0.05, a + d * 0.28, [(0.32, 0), (0.32, 0.33)], sides=8)


def power_conduit(b, rocks):
    """Two modular pipe pieces with clamp collars: a 4 u straight and a 2.5 u quarter bend."""
    conduit(b, "Conduit, straight", [(-2.0, 1.2, 0), (2.0, 1.2, 0)], T(0, 1.2, 0))
    conduit(b, "Conduit, bend", [(-1.6, -0.4, 0), (0.9, -0.4, 0), (0.9, -2.9, 0)], T(0.9, -0.4, 0))


def generator_pod(b, rocks):
    """A 4.5 u reactor: a dark drum with glowing shoulder panels, a red cap and bone ribs at each end, four sockets."""
    b.begin("Reactor drum")
    b.lathe("steeldk", [(1.2, -0.95), (1.75, -0.45), (1.75, 0.45), (1.2, 0.95)], sides=8, phase=0.5)
    for k in range(8):
        facet(b, "red", 1.75, -0.45, 1.75, 0.45, k, su=0.78, sv=0.7, proud=0.05, thick=0.12)
        for z0, z1, r0, r1 in ((0.45, 0.95, 1.75, 1.2), (-0.95, -0.45, 1.2, 1.75)):
            facet(b, "hot" if k % 2 else "ivory", r0, z0, r1, z1, k, su=0.7, sv=0.7, proud=0.05, thick=0.1)
    for s in (1, -1):
        b.lathe("red", [(1.15, 0.95), (1.15, 1.35), (0.65, 1.95)] if s > 0 else
                [(0.65, -1.95), (1.15, -1.35), (1.15, -0.95)], sides=8, phase=0.5)
        can(b, "ivory", (0, 0, s * 1.95), (0, 0, s * 2.15), [(0.5, 0), (0.36, 0.2)], sides=8, phase=0.5)
        can(b, "win", (0, 0, s * 2.15), (0, 0, s * 2.24), [(0.2, 0), (0.2, 0.09)], sides=8, phase=0.5)
        for j in range(8):
            a = 45 * (j + 0.5)
            b.prism("ivory", polar(1.22, a, s * 1.0), polar(0.72, a, s * 1.95), 0.26, 0.2, 0.05, up=polar(1, a),
                    taper=0.85, tlen=0.2)
    b.begin("Sockets", parent="Reactor drum")
    for a in (0, 90, 180, 270):
        can(b, "steel", polar(1.6, a), polar(2.2, a), [(0.34, 0), (0.34, 0.6)], sides=8)
        can(b, "ivory", polar(2.0, a), polar(2.14, a), [(0.42, 0), (0.42, 0.14)], sides=8)
        can(b, "steeldk", polar(2.2, a), polar(2.26, a), [(0.22, 0), (0.22, 0.06)], sides=8)


def fuel_tanks(b, rocks):
    """Three capsule tanks strapped round a spine, 3.8 u long, banded, with a valve block and a hot lamp at one end."""
    b.begin("Spine")
    can(b, "steel", (-1.6, 0, 0), (1.6, 0, 0), [(0.22, 0), (0.22, 3.2)], sides=8)
    for x in (-1.0, 1.0):
        with b.push(T(x, 0, 0) @ R("Y", 90)):
            b.lathe("steeldk", [(1.22, -0.1), (1.22, 0.1)], sides=9, phase=0.25)
    box(b, "steeldk", (1.85, 0, 0), (0.5, 0.7, 0.7), 0.15)
    can(b, "hot", (2.1, 0, 0), (2.2, 0, 0), [(0.2, 0), (0.2, 0.1)], sides=8)
    for i, (mat, band) in enumerate((("ivory", "red"), ("red", "ivory"), ("ivory", "red"))):
        a = radians(90 + 120 * i)
        y, z = 0.66 * math.cos(a), 0.66 * math.sin(a)
        b.begin(f"Tank {i + 1}", frame=T(0, y, z), parent="Spine")
        can(b, mat, (-1.5, y, z), (1.4, y, z), [(0.3, 0), (0.56, 0.3), (0.56, 2.6), (0.3, 2.9)], sides=8)
        for x0, m in ((-0.62, "steeldk"), (-0.42, band), (-0.22, "steeldk"), (-0.02, band), (0.18, "steeldk")):
            can(b, m, (x0, y, z), (x0 + 0.2, y, z), [(0.6, 0), (0.6, 0.2)], sides=8)
        can(b, "steel", (1.4, y, z), (1.65, y * 0.6, z * 0.6), [(0.14, 0), (0.14, 0.3)], sides=6)


def slab_bits(b, rocks):
    """A half slab (two pylons, one panel) and a lone pylon, cut from the cover slab."""
    b.begin("Half slab", frame=T(-1.4, 0, 0))
    with b.push(T(-2.8, 0, 0)):
        pylon(b, 0, size=(1.1, 1.9, 3.1))
        xbar(b, "steel", 0.4, 2.5, 0, 0, 0.6, 2.7, 0.15)
        xbar(b, "red", 0.62, 2.18, 0, 0, 1.1, 2.3, 0.3, taper=0.94, tlen=0.15)
        for f in (1, -1):
            box(b, "oxblood", (1.4, f * 0.57, 0), (1.15, 0.08, 1.3), 0.03)
            box(b, "win", (1.4, f * 0.62, 0.35), (0.6, 0.05, 0.14), 0.02)
            xbar(b, "ivory", 0.66, 2.14, 0, f * 1.2, 1.24, 0.18, 0.06)
        box(b, "win", (1.4, 0, 1.31), (0.7, 0.2, 0.06), 0.03)
        pylon(b, 2.75, size=(0.95, 1.6, 2.8))
    b.begin("Lone pylon", frame=T(2.6, 0.3, 0))
    with b.push(T(2.6, 0.3, 0) @ R("Z", 25)):
        pylon(b, 0, size=(1.1, 1.9, 3.1))
        for f in (1, -1):
            box(b, "red", (0, f * 0.98, 0.75), (0.6, 0.08, 0.7), 0.03)
            rcs(b, (f * 0.62, 0, -0.75), (0, 1, 0), r=0.16, half=0.2)


def relay_pylon(b, rocks):
    """A small shield repeater: the orb cage at about half size with two arcs, so a beam can pass straight through."""
    with b.push(Matrix.Scale(0.55, 4)):
        b.begin("Relay ring")
        b.arc("steel", 2.7, 0, 359, 0.22, 0.22, 0.05, z=0, taper=1.0, step=15)
        for a in (90, 270):
            b.arc("steeldk", 2.7, a - 40, a + 40, 0.85, 1.0, 0.2, z=0, step=12)
            b.arc("ivory", 2.84, a - 30, a + 30, 0.9, 0.6, 0.14, z=0, step=12)
            b.arc("red", 3.3, a - 12, a + 12, 0.08, 0.3, 0.02, z=0, taper=1.0)
            for e in (a - 40, a + 40):
                b.arc("win", 2.7, e - 1.5, e + 1.5, 0.45, 0.4, 0.05, z=0, taper=1.0)
        b.begin("Relay claws", parent="Relay ring")
        for a in (90, 270):
            claw(b, a, CLAW_FLOAT)
            with b.push(Matrix.Scale(-1, 4, (0, 0, 1))):
                claw(b, a, CLAW_FLOAT)
        b.begin("Relay orb", parent="Relay ring")
        b.lathe("shield", [(0.8 * math.cos(radians(t)), 0.8 * math.sin(radians(t))) for t in range(-75, 76, 30)],
                sides=10)
    b.begin("Shield beam (placeholder)")
    for s in (1, -1):
        flat(b, "beam", [(s * 0.7, -0.2), (s * 4.0, -0.2), (s * 4.0, 0.2), (s * 0.7, 0.2)], 0.04)


PIECES = {
    "approach-buoys": (approach_buoys, 7.0, "BASTION PROP  /  APPROACH BUOYS", approach_buoys.__doc__),
    "clan-standard": (clan_standard, 7.0, "BASTION PROP  /  CLAN STANDARD", clan_standard.__doc__),
    "caltrops": (caltrops, 10.0, "BASTION PROP  /  CALTROPS", caltrops.__doc__),
    "power-conduit": (power_conduit, 7.0, "BASTION PROP  /  POWER CONDUIT", power_conduit.__doc__),
    "generator-pod": (generator_pod, 7.5, "BASTION PROP  /  GENERATOR POD", generator_pod.__doc__),
    "fuel-tanks": (fuel_tanks, 6.5, "BASTION PROP  /  FUEL TANKS", fuel_tanks.__doc__),
    "slab-bits": (slab_bits, 10.0, "BASTION PROP  /  HALF SLAB AND LONE PYLON", slab_bits.__doc__),
    "relay-pylon": (relay_pylon, 10.0, "BASTION PROP  /  RELAY PYLON", relay_pylon.__doc__),
}
SPEC = {
    "approach-buoys": dict(ink=0.04, yaw=25, tilt=-55, ortho=6.0, cover=True),
    "clan-standard": dict(ink=0.045, yaw=-20, tilt=-40, ortho=6.5, cover=True),
    "caltrops": dict(ink=0.045, yaw=10, tilt=-40, ortho=9.0, cover=True),
    "power-conduit": dict(ink=0.05, yaw=20, tilt=-45, ortho=6.5, cover=True),
    "generator-pod": dict(ink=0.055, yaw=20, tilt=-55, ortho=6.5, cover=True),
    "fuel-tanks": dict(ink=0.05, yaw=30, tilt=-45, ortho=6.0, cover=True),
    "slab-bits": dict(ink=0.07, yaw=-18, tilt=-55, ortho=9.5, cover=True),
    "relay-pylon": dict(ink=0.05, yaw=25, tilt=-50, ortho=6.0, cover=True),
}


def game_frame(scene, mats, tag, size, tilt, path):
    """True game size: the prop left, the player ship in the middle, the round 2 gun buoy right."""
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    scene.camera.data.ortho_scale = 2 * size * GAME_W / GAME_H
    b, root, _ = build(tag, scene, mats)
    root.rotation_quaternion = TILT if tilt else Quaternion()
    root.location = (-9.0, 0, 0)
    a = Builder(1.0)
    with a.push(T(9.0, 0, 0) @ ((R("Z", 30) @ R("X", -25)) if tilt else Matrix.Identity(4))):
        turret_float(a, None)
    a.finish("Gun buoy (scale reference)", mats, scene)
    ship(scene, (0, -3.0, 6.0), heading=-35)
    render(scene, path)


def vignette(scene, mats, path):
    """Top-down at camera size 25: the props arranged round the gun buoy, a shield node, a cover slab and the dock."""
    global INK
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = GAME_W, GAME_H
    scene.camera.data.ortho_scale = 2 * 25 * GAME_W / GAME_H
    v = Builder(1.0)

    def place(fn, x, y, turn=0.0):
        with v.push(T(x, y, 0) @ R("Z", turn)):
            fn(v, None)

    place(turret_float, 8, 3)
    place(shield_node_float, -6, 13, -32)
    place(cover_slab, -3, -7, 20)
    place(cover_slab, 6, -13, -15)
    place(garrison_dock_float, 26, -9, 180)
    for i, x in enumerate((-41, -33, -25, -17)):
        buoy(v, f"Lane buoy red {i}", "red", T(x, 2.6 - i * 0.3, 0))
        buoy(v, f"Lane buoy bone {i}", "ivory", T(x, -4.6 + i * 0.3, 0))
    place(clan_standard, -38, 16, -20)
    place(clan_standard, -36, -18, 15)
    caltrop_trio(v, (-21, 9, 0), " n")
    caltrop_trio(v, (-19, -12, 0), " s")
    caltrop(v, "Caltrop n2", (-13, 16, 0), 0.7, (40, 25))
    caltrop(v, "Caltrop s2", (-11, -17, 0), 0.7, (100, -30))
    place(generator_pod, 19, 14)
    conduit(v, "Conduit run", [(17.3, 12.3, -0.6), (14.0, 9.0, -1.5), (10.9, 5.9, -2.05)])
    place(fuel_tanks, 31, -1.5, 70)
    place(fuel_tanks, 29, -16.5, 20)
    place(slab_bits, 16, -3, 80)
    INK = 0.08
    v.finish("Vignette", mats, scene)
    INK = STATION_INK
    ship(scene, (-29, -1.0, 6.0), heading=-90)
    aim_sun(SUN_SHEET)
    render(scene, path)


_props_main = main


def main():
    _props_main()
    if not QUICK and not WANT:
        scene = bpy.context.scene
        vignette(scene, {m.name: m for m in bpy.data.materials}, f"{OUT}/vignette-z25.png")


main()
