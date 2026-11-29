"""Bastion line kit, Fable round 2: free-floating variants of the turret, the shield-link node and the garrison dock.

Built as space hardware, not as the asteroid versions with the rock removed: each has a finished underside and
is laid out round its own axis (a gun buoy, an orb cage, a carrier pod).

Runs on top of ../../bastion-fable-r1/scripts/bastion_fable_r1.py:
  blender -b --factory-startup --python bastion_fable_r2.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [quick]
"""
from pathlib import Path

_r2 = Path(__file__).resolve()
_r1 = _r2.parents[2] / "bastion-fable-r1" / "scripts" / "bastion_fable_r1.py"
_r1_text = _r1.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r1)
exec(compile(_r1_text, str(_r1), "exec"), globals())
__file__ = str(_r2)


def rcs(b, centre, axis, r=0.3, half=0.5):
    """A small two-way thruster pod: a dark can with a bone cap at each end."""
    c, d = Vector(centre), Vector(axis).normalized()
    can(b, "steeldk", c - d * half, c + d * half, [(r, 0), (r, 2 * half)], sides=8)
    for s in (1, -1):
        can(b, "ivory", c + d * s * half, c + d * s * (half + 0.14), [(r * 0.7, 0), (r * 0.55, 0.14)], sides=8)


def turret_float(b, rocks):
    """A gun buoy: a double-cone hull with an armoured belt, a reactor bulb and keel boom below, the head on top."""
    b.begin("Buoy hull")
    b.lathe("steel", [(2.1, -3.45), (3.55, -2.2), (3.55, -1.9), (2.5, -0.55), (2.5, -0.42)], sides=8, phase=0.5)
    for k in range(8):
        facet(b, "red", 3.55, -1.9, 2.5, -0.55, k, su=0.72, sv=0.86, proud=0.1, thick=0.2)
        facet(b, "oxblood", 2.1, -3.45, 3.55, -2.2, k, su=0.72, sv=0.84, proud=0.1, thick=0.2)
        if k % 2 == 0:
            facet(b, "win", 3.4, -1.71, 3.22, -1.47, k, su=0.3, sv=1.0, proud=0.22, thick=0.08)
        a = 45 * (k + 0.5)
        b.prism("ivory", polar(3.72, a, -1.95), polar(2.62, a, -0.5), 0.46, 0.4, 0.1, up=polar(1, a), taper=0.85,
                tlen=0.3)
        b.prism("ivory", polar(3.72, a, -2.15), polar(2.22, a, -3.45), 0.46, 0.4, 0.1, up=polar(1, a), taper=0.85,
                tlen=0.3)
    b.lathe("steeldk", [(3.72, -2.24), (3.72, -1.86)], sides=8, phase=0.5)
    for k in range(1, 8, 2):
        facet(b, "win", 3.72, -2.14, 3.72, -1.96, k, su=0.22, sv=1.0, proud=0.05, thick=0.06)
    b.lathe("oxblood", [(2.85, -0.58), (2.85, -0.34)], sides=8, phase=0.5)

    b.begin("Thruster pods", parent="Buoy hull")
    for a in (45, 135, 225, 315):
        b.prism("steel", polar(3.5, a, -2.05), polar(4.55, a, -2.05), 0.42, 0.42, 0.08, taper=1.0)
        rcs(b, polar(4.75, a, -2.05), polar(1, a + 90))

    b.begin("Reactor", parent="Buoy hull")
    b.lathe("steeldk", [(1.95, -3.7), (1.95, -3.42)], sides=8, phase=0.5)
    b.lathe("red", [(1.2, -3.7), (1.65, -4.05), (1.65, -4.7), (1.05, -5.2)], sides=8, phase=0.5)
    b.lathe("win", [(1.69, -4.48), (1.69, -4.28)], sides=8, phase=0.5)
    b.lathe("ivory", [(1.05, -5.2), (0.7, -5.45)], sides=8, phase=0.5)
    b.prism("steeldk", (0, 0, -5.4), (0, 0, -6.7), 0.18, 0.18, 0.03, taper=1.0)
    box(b, "win", (0, 0, -6.8), (0.22, 0.22, 0.2), 0.05)
    b.prism("steel", (0.5, 0.3, -5.2), (1.7, 1.0, -6.0), 0.12, 0.12, 0.02, taper=1.0)
    box(b, "ivory", (1.75, 1.03, -6.03), (0.5, 0.5, 0.12), 0.12)
    turret_head(b)


CLAW_FLOAT = [(2.7, 0.3, 1.15, 0.6), (3.0, 1.2, 1.05, 0.5), (2.75, 2.2, 0.8, 0.42), (2.15, 2.95, 0.5, 0.3),
              (1.5, 3.4, 0.22, 0.16)]


def shield_node_float(b, rocks):
    """An orb cage: three armoured ring arcs on a hoop, claws above and below, gaps for the beams in the play plane."""
    b.begin("Ring")
    b.arc("steel", 2.7, 0, 359, 0.18, 0.18, 0.04, z=0, taper=1.0, step=15)
    for a in (60, 180, 300):
        b.arc("steeldk", 2.7, a - 34, a + 34, 0.8, 0.95, 0.2, z=0, step=12)
        b.arc("ivory", 2.82, a - 25, a + 25, 0.85, 0.55, 0.14, z=0, step=12)
        b.arc("red", 3.26, a - 11, a + 11, 0.08, 0.28, 0.02, z=0, taper=1.0)
        for e in (a - 34, a + 34):
            b.arc("win", 2.7, e - 1.2, e + 1.2, 0.4, 0.34, 0.05, z=0, taper=1.0)
            for s in (1, -1):
                rcs(b, polar(2.7, e - 8 * (1 if e > a else -1), s * 0.62), (0, 0, 1), r=0.2, half=0.16)
    b.begin("Upper claws", parent="Ring")
    for a in (60, 180, 300):
        claw(b, a, CLAW_FLOAT)
    b.begin("Lower claws", parent="Ring")
    with b.push(Matrix.Scale(-1, 4, (0, 0, 1))):
        for a in (60, 180, 300):
            claw(b, a, CLAW_FLOAT)
    b.begin("Shield orb", parent="Ring")
    b.lathe("shield", [(0.95 * math.cos(radians(t)), 0.95 * math.sin(radians(t))) for t in range(-75, 76, 30)],
            sides=12)
    b.arc("steel", 1.3, 0, 359, 0.14, 0.14, 0.03, z=0.0, taper=1.0, step=20)
    b.begin("Shield beam (placeholder)")
    flat(b, "beam", [(1.5, -0.3), (8.5, -0.3), (8.5, 0.3), (1.5, 0.3)], 0.04)


def garrison_dock_float(b, rocks):
    """A carrier pod: the hangar over a tapered keel hull with two engines aft, strakes, belly lights and a boom."""
    garrison_dock(b, rocks, floating=True)
    b.begin("Keel hull", parent="Hangar")
    shell(b, "red", [(-4.1, 3.2, 0.9, 0.35, -1.85), (-2.6, 5.0, 1.5, 0.6, -2.1), (1.8, 4.6, 1.4, 0.6, -2.05),
                     (3.5, 2.6, 0.7, 0.3, -1.75)])
    xbar(b, "oxblood", -3.2, 2.4, 0, -3.0, 1.2, 0.7, 0.25, taper=0.8, tlen=0.5)
    for s in (1, -1):
        xbar(b, "ivory", -2.4, 1.6, s * 2.4, -2.3, 0.5, 0.32, 0.08, taper=0.8, tlen=0.3)
        for x in (-1.5, 0.5):
            box(b, "win", (x, s * 1.25, -2.84), (0.4, 0.18, 0.06), 0.03)
        rcs(b, (2.6, s * 2.9, -1.3), (0, 0, 1), r=0.24, half=0.3)
        rcs(b, (-2.9, s * 2.95, -0.2), (0, 0, 1), r=0.24, half=0.3)
    b.begin("Engines", parent="Hangar")
    for s in (1, -1):
        can(b, "steeldk", (-3.9, s * 1.7, -1.95), (-5.3, s * 1.7, -1.95), [(0.7, 0), (0.82, 0.9), (0.95, 1.4)], sides=10)
        can(b, "ivory", (-4.3, s * 1.7, -1.95), (-4.6, s * 1.7, -1.95), [(0.86, 0), (0.86, 0.3)], sides=10)
        can(b, "hot", (-5.3, s * 1.7, -1.95), (-5.37, s * 1.7, -1.95), [(0.62, 0), (0.62, 0.07)], sides=10)
    b.begin("Ventral boom", parent="Hangar")
    b.prism("steeldk", (0.6, 0, -3.3), (0.6, 0, -4.7), 0.16, 0.16, 0.03, taper=1.0)
    box(b, "win", (0.6, 0, -4.8), (0.2, 0.2, 0.2), 0.05)
    b.lathe  # the dish sits on the boom
    can(b, "ivory", (0.6, 0, -4.0), (1.4, 0, -4.3), [(0.1, 0), (0.1, 0.5), (0.55, 0.85)], sides=8)


PIECES = {
    "turret-float": (turret_float, 16.0, "BASTION LINE  /  TURRET, FREE-FLOATING GUN BUOY",
                     "A double-cone hull with an armoured belt, four thruster pods, a reactor bulb and keel boom "
                     "below. Same flat gun head at ship height."),
    "shield-node-float": (shield_node_float, 16.0, "BASTION LINE  /  SHIELD-LINK NODE, FREE-FLOATING ORB CAGE",
                          "Three armoured ring arcs on a hoop with claws above and below the orb. The gaps let "
                          "beams leave in the play plane."),
    "garrison-dock-float": (garrison_dock_float, 16.0, "BASTION LINE  /  GARRISON DOCK, FREE-FLOATING CARRIER POD",
                            "The hangar over a tapered keel hull with two engines aft, strakes, belly lights and a "
                            "sensor boom. The bay still opens in the play plane."),
}
SPEC = {
    "turret-float": dict(ink=0.1, yaw=28, tilt=-48, ortho=15.0, cover=True),
    "shield-node-float": dict(ink=0.09, yaw=20, tilt=-50, ortho=12.0, cover=True),
    "garrison-dock-float": dict(ink=0.1, yaw=-30, tilt=-48, ortho=15.0, cover=True),
}

main()
