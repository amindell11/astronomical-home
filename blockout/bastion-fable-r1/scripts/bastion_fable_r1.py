"""Bastion line kit, Fable round 1: asteroid turret, shield-link node, cover slab, garrison dock, terrain mine.

Part language from concepts/r1/p6-bastion-line-kit-1.png (bone pylons, oxblood panels, dark steel blocks),
re-cut for the #1832 rulings: nothing ground-built, everything floats or sits on one of the game's asteroids,
turret guns lie in the play plane and swivel about the camera axis, no walls.

Runs on top of ../../shoal-fable-r1/scripts/shoal_fable_r1.py (helpers, views, game-size frames):
  blender -b --factory-startup --python bastion_fable_r1.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [quick]
"""
from pathlib import Path

_here = Path(__file__).resolve()
_shoal = _here.parents[2] / "shoal-fable-r1" / "scripts" / "shoal_fable_r1.py"
_text = _shoal.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
# Keep the library's `drum` (the armory) as the game-frame scale reference instead of the Shoal repair station.
_text = _text.replace("def drum(a):", "def shoal_station(a):")
__file__ = str(_shoal)
exec(compile(_text, str(_shoal), "exec"), globals())
__file__ = str(_here)

# Station keys carry the Bastion red-hull dress (fd7-dress-colour.json, as in bastion-r2); the kit adds its own.
PALETTE = dict(bone="#7A2734", canvas="#561A26", slate="#241F22", ochre="#EBCB9E", brick="#4A1520", blue="#B8A07E")
PALETTE.update(red="#8C2731", oxblood="#5A1923", ivory="#DCC9AA", ivorydk="#B5A186", steel="#45404A",
               steeldk="#28252B")
PALETTE_WIN = "#FFD79A"
GLOW.update(shield="#FF6A4A", beam="#B5362E", hot="#FF7A3C")
ARMORY_SCALE = 1.06
AIMS = (0, 120, 235)


def facet(b, mat, r0, z0, r1, z1, k, n=8, phase=0.5, su=0.85, sv=0.85, proud=0.1, thick=0.15):
    """A plate on face k of an n-sided lathe band (axis local Z), shrunk across (su) and along (sv) the band."""
    def at(r, z, j):
        a = 2 * math.pi * (j + phase) / n
        return Vector((r * math.cos(a), r * math.sin(a), z))

    quad = [at(r0, z0, k), at(r0, z0, k + 1), at(r1, z1, k + 1), at(r1, z1, k)]
    mid = sum(quad, Vector()) / 4
    u = (quad[1] - quad[0]).normalized()
    nrm = (quad[1] - quad[0]).cross(quad[3] - quad[0]).normalized()
    if nrm.dot(Vector((mid.x, mid.y, 0))) < 0:
        nrm = -nrm
    outer = []
    for p in quad:
        d = p - mid
        du = u * d.dot(u)
        outer.append(mid + du * su + (d - du) * sv + nrm * proud)
    thicken(b, mat, outer, [p - nrm * thick for p in outer], [(0, 1, 2, 3)])


def pylon(b, x, y=0.0, size=(1.0, 1.7, 3.0), lamp=True):
    """The concept's bone pylon, chamfered at both ends because it floats."""
    box(b, "ivory", (x, y, 0), size, 0.28, taper=0.8, tlen=0.5)
    box(b, "ivorydk", (x, y, 0), (size[0] + 0.12, size[1] + 0.12, 0.5), 0.3)
    if lamp:
        box(b, "steeldk", (x, y, size[2] / 2 + 0.02), (size[0] * 0.55, size[1] * 0.5, 0.1), 0.08)
        box(b, "win", (x, y, size[2] / 2 + 0.07), (size[0] * 0.3, size[1] * 0.32, 0.08), 0.04)


# ---------------------------------------------------------------- asteroid turret

def turret(b, rocks):
    """Faceted keep sunk into a 9 u asteroid; the gun head lies in the play plane and turns on `Turret head`."""
    rocks.add(b, "Asteroid5", (0.5, -0.4, -4.3), 9.0, (15, -20, 40))
    b.begin("Keep")
    b.lathe("steel", [(3.55, -2.6), (3.55, -1.9), (2.5, -0.55), (2.5, -0.42)], sides=8, phase=0.5)
    for k in range(8):
        facet(b, "red", 3.55, -1.9, 2.5, -0.55, k, su=0.72, sv=0.86, proud=0.1, thick=0.2)
        if k % 2 == 0:
            facet(b, "win", 3.4, -1.71, 3.22, -1.47, k, su=0.3, sv=1.0, proud=0.22, thick=0.08)
        a = 45 * (k + 0.5)
        b.prism("ivory", polar(3.72, a, -2.0), polar(2.62, a, -0.5), 0.46, 0.4, 0.1, up=polar(1, a), taper=0.85,
                tlen=0.3)
        b.prism("steel", polar(3.1, 45 * k, -2.3), polar(4.05, 45 * k, -2.4), 1.3, 0.7, 0.2, taper=0.78, tlen=0.35)
    b.lathe("oxblood", [(2.85, -0.58), (2.85, -0.34)], sides=8, phase=0.5)

    turret_head(b)


def turret_head(b):
    """The gun head, on the play plane: it turns about the camera axis on its own pivot."""
    b.begin("Turret head")
    b.lathe("steeldk", [(2.25, -0.36), (2.25, -0.14)], sides=12)
    b.stack.append(b.stack[-1] @ Matrix.Scale(1.2, 4))
    box(b, "steel", (0, 0, 0.28), (3.0, 2.5, 1.0), 0.4)
    for s in (1, -1):
        xbar(b, "ivory", -1.5, 1.25, s * 1.55, 0.28, 0.55, 1.3, 0.16, taper=0.88, tlen=0.3)
        b.prism("ivory", (1.2, s * 1.55, 0.28), (2.15, s * 1.05, 0.28), 0.5, 1.15, 0.14, taper=0.85, tlen=0.25)
        box(b, "red", (-0.2, s * 1.86, 0.28), (1.5, 0.1, 0.6), 0.04)
    box(b, "red", (-0.2, 0, 0.98), (2.3, 1.9, 0.45), 0.4)
    box(b, "oxblood", (-0.55, 0, 1.28), (1.1, 1.0, 0.24), 0.2)
    box(b, "win", (0.97, 0, 1.0), (0.06, 1.0, 0.16), 0.02)
    xbar(b, "oxblood", -2.35, -1.4, 0, 0.22, 2.3, 0.95, 0.28, taper=0.85, tlen=0.3)
    box(b, "ivory", (-2.4, 0, 0.22), (0.14, 1.3, 0.5), 0.05)
    box(b, "steeldk", (1.95, 0, 0.15), (0.9, 2.2, 0.95), 0.2)
    for d in (-0.6, 0.6):
        can(b, "steel", (2.2, d, 0.1), (6.0, d, 0.1), [(0.2, 0), (0.2, 3.8)], sides=8)
        can(b, "steeldk", (2.3, d, 0.1), (3.5, d, 0.1), [(0.32, 0), (0.32, 1.2)], sides=8)
        can(b, "oxblood", (5.5, d, 0.1), (6.15, d, 0.1), [(0.3, 0), (0.3, 0.65)], sides=8)
    box(b, "steel", (-1.0, 0.75, 1.3), (0.4, 0.4, 0.3), 0.1)
    box(b, "win", (-1.0, 0.75, 1.5), (0.2, 0.2, 0.1), 0.04)
    b.stack.pop()


# ---------------------------------------------------------------- shield-link node

def claw(b, ang, path=None):
    path = path or [(2.3, -1.35, 1.2, 0.6), (2.8, -0.1, 1.15, 0.55), (2.75, 1.1, 0.95, 0.45), (2.3, 2.1, 0.65, 0.32),
            (1.7, 2.8, 0.25, 0.18)]
    with b.push(R("Z", ang)):
        red, face = [], []
        for i, (r, z, w, t) in enumerate(path):
            r0, z0 = path[max(i - 1, 0)][:2]
            r1, z1 = path[min(i + 1, len(path) - 1)][:2]
            tan = Vector((r1 - r0, 0, z1 - z0)).normalized()
            n = Vector((tan.z, 0, -tan.x))
            c, y = Vector((r, 0, z)), Vector((0, 1, 0))
            red.append([c + y * w / 2 + n * t / 2, c - y * w / 2 + n * t / 2, c - y * w / 2 - n * t / 2,
                        c + y * w / 2 - n * t / 2])
            if i < 4:
                o = c + n * (t / 2 + 0.07)
                face.append([o + y * w * 0.32 + n * 0.07, o - y * w * 0.32 + n * 0.07, o - y * w * 0.32 - n * 0.07,
                             o + y * w * 0.32 - n * 0.07])
        b.emit("red", *loft(red))
        b.emit("ivory", *loft(face))


def shield_node(b, rocks):
    """Three claws round a shield orb at ship height, on a 7 u asteroid; the beam to the next node is a placeholder."""
    rocks.add(b, "Asteroid3", (0.3, 0.2, -4.4), 7.5, (5, 10, 110))
    b.begin("Emitter base")
    b.lathe("steeldk", [(3.1, -2.5), (3.1, -1.7), (2.75, -1.35)], sides=12)
    for k in range(6):
        a = 60 * k
        b.prism("ivory", polar(1.5, a, -1.3), polar(3.3, a, -1.55), 1.35, 0.75, 0.2, taper=0.82, tlen=0.4)
        b.prism("red", polar(2.0, a, -0.93), polar(2.9, a, -1.06), 0.75, 0.1, 0.03, taper=1.0)
        if k % 2 == 0:
            b.prism("win", polar(3.3, a, -1.55), polar(3.36, a, -1.56), 0.7, 0.16, 0.02, taper=1.0)
    b.lathe("ivory", [(1.75, -1.25), (1.75, -0.85), (1.35, -0.85), (1.2, -1.05)], sides=12)
    b.lathe("steeldk", [(0.55, -1.05), (0.55, -0.75), (0.3, -0.6)], sides=8)
    b.begin("Claws", parent="Emitter base")
    for a in (60, 180, 300):
        claw(b, a)
    b.begin("Shield orb", parent="Emitter base")
    b.lathe("shield", [(0.95 * math.cos(radians(t)), 0.95 * math.sin(radians(t))) for t in range(-75, 76, 30)],
            sides=12)
    b.arc("steel", 1.3, 0, 359, 0.14, 0.14, 0.03, z=0.0, taper=1.0, step=20)
    b.begin("Shield beam (placeholder)")
    flat(b, "beam", [(1.5, -0.3), (8.5, -0.3), (8.5, 0.3), (1.5, 0.3)], 0.04)


# ---------------------------------------------------------------- cover slab

def cover_slab(b, rocks):
    """A floating 5.5 u armoured slab, a shallow chevron in plan: three pylons, two panels, no feet."""
    b.begin("Centre pylon")
    pylon(b, 0, size=(1.1, 1.9, 3.1))
    for name, s in (("Wing A", 1), ("Wing B", -1)):
        b.begin(name, frame=R("Z", s * 8))
        with b.push(R("Z", s * 8) if s > 0 else R("Z", 180 - 8)):
            xbar(b, "steel", 0.4, 2.5, 0, 0, 0.6, 2.7, 0.15)
            xbar(b, "red", 0.62, 2.18, 0, 0, 1.1, 2.3, 0.3, taper=0.94, tlen=0.15)
            for f in (1, -1):
                box(b, "oxblood", (1.4, f * 0.57, 0), (1.15, 0.08, 1.3), 0.03)
                box(b, "win", (1.4, f * 0.62, 0.35), (0.6, 0.05, 0.14), 0.02)
                xbar(b, "ivory", 0.66, 2.14, 0, f * 1.2, 1.24, 0.18, 0.06)
            box(b, "win", (1.4, 0, 1.31), (0.7, 0.2, 0.06), 0.03)
            pylon(b, 2.75, size=(0.95, 1.6, 2.8))


# ---------------------------------------------------------------- garrison dock

def garrison_dock(b, rocks, floating=False):
    """A hangar pod clamped to an 11 u asteroid: open launch bay at ship height, chevron roof, launch tongue."""
    if not floating:
        rocks.add(b, "Asteroid9", (-0.6, 0.2, -5.6), 11.0, (-10, 25, 300))
    b.begin("Hangar")
    box(b, "steel", (0.2, 0, -1.2), (8.2, 5.4, 0.5), 0.9)
    box(b, "steeldk", (1.5, 0, -0.92), (3.9, 3.5, 0.1), 0.2)
    for s in (1, -1):
        xbar(b, "red", -3.3, 2.9, s * 2.25, 0, 0.95, 2.3, 0.28, taper=0.95, tlen=0.15)
        xbar(b, "ivory", -2.4, 2.7, s * 2.25, 1.2, 1.1, 0.18, 0.06)
        box(b, "oxblood", (0.1, s * 2.76, 0), (2.6, 0.08, 1.2), 0.03)
        for x in (-0.6, 0.8):
            box(b, "win", (x, s * 2.81, 0.3), (0.7, 0.05, 0.16), 0.02)
        xbar(b, "win", 0.1, 3.0, s * 1.45, -0.86, 0.12, 0.06, 0.02)
        if not floating:
            box(b, "steeldk", (-2.4, s * 2.9, -1.9), (1.5, 1.1, 1.4), 0.3)
            box(b, "steeldk", (2.0, s * 2.9, -1.9), (1.5, 1.1, 1.4), 0.3)
    box(b, "red", (-3.1, 0, 0.1), (1.9, 5.4, 2.5), 0.55)
    box(b, "red", (-1.15, 0, 1.18), (2.6, 3.7, 0.36), 0.5)
    for s in (1, -1):
        b.prism("ivory", (-2.1, s * 1.35, 1.4), (-0.2, s * 0.2, 1.4), 0.62, 0.1, 0.03, taper=1.0)
    b.prism("oxblood", (3.35, -2.0, 1.2), (3.35, 2.0, 1.2), 0.75, 0.5, 0.12, taper=1.0)
    box(b, "win", (3.35, 0, 1.47), (0.3, 1.6, 0.06), 0.03)
    box(b, "win", (3.74, 0, 1.2), (0.05, 1.8, 0.16), 0.02)
    flat(b, "oxblood", [(-0.7, -0.7), (0.9, 0), (-0.7, 0.7), (-0.4, 0)], 0.3, T(1.3, 0.1, -0.6))
    box(b, "win", (0.75, 0.1, -0.43), (0.25, 0.14, 0.06), 0.03)

    b.begin("Bay pylons", parent="Hangar")
    for s in (1, -1):
        pylon(b, 3.35, s * 2.3, size=(1.25, 1.35, 3.0))

    b.begin("Control blister", parent="Hangar")
    box(b, "ivory", (-3.1, 0, 1.5), (1.3, 2.6, 0.5), 0.3)
    box(b, "win", (-2.43, 0, 1.52), (0.05, 1.8, 0.2), 0.02)
    b.prism("steeldk", (-3.4, 1.0, 1.7), (-3.4, 1.0, 3.0), 0.1, 0.1, 0.02, taper=1.0)
    box(b, "win", (-3.4, 1.0, 3.08), (0.18, 0.18, 0.2), 0.05)

    b.begin("Launch tongue", parent="Hangar")
    box(b, "steel", (5.0, 0, -1.1), (2.4, 2.7, 0.3), 0.7)
    for x in (4.3, 5.0, 5.7):
        for s in (1, -1):
            box(b, "win", (x, s * 0.95, -0.93), (0.22, 0.14, 0.06), 0.03)


# ---------------------------------------------------------------- terrain mine

def terrain_mine(b, rocks):
    """A panelled ball of spikes about 5.5 u across with a lit eye; the dashed ring is a placeholder radius."""
    R0 = 1.5
    lat = lambda t: (R0 * math.cos(radians(t)), R0 * math.sin(radians(t)))
    b.begin("Mine body")
    b.lathe("ivory", [lat(-67.5), lat(-22.5), lat(22.5), lat(67.5)], sides=8, phase=0.5)
    for k in range(8):
        if k % 2 == 0:
            facet(b, "red", *lat(-22.5), *lat(22.5), k, su=0.8, sv=0.8, proud=0.06, thick=0.14)
            facet(b, "hot", *lat(-22.5), *lat(22.5), k, su=0.4, sv=0.12, proud=0.12, thick=0.06)
        else:
            facet(b, "red", *lat(22.5), *lat(67.5), k, su=0.75, sv=0.75, proud=0.06, thick=0.14)
            facet(b, "red", *lat(-67.5), *lat(-22.5), k, su=0.75, sv=0.75, proud=0.06, thick=0.14)
    can(b, "steeldk", (0, 0, R0 * 0.9), (0, 0, R0 * 0.9 + 0.2), [(0.6, 0), (0.6, 0.2)], sides=8, phase=0.5)
    can(b, "hot", (0, 0, R0 * 0.9 + 0.2), (0, 0, R0 * 0.9 + 0.27), [(0.36, 0), (0.36, 0.07)], sides=8, phase=0.5)

    b.begin("Spikes", parent="Mine body")
    dirs = [(90 * i, 0) for i in range(4)] + [(45 + 90 * i, 48) for i in range(4)]
    dirs += [(45 + 90 * i, -48) for i in range(4)]
    dirs.append((0, -90))
    for az, el in dirs:
        d = Vector((math.cos(radians(az)) * math.cos(radians(el)), math.sin(radians(az)) * math.cos(radians(el)),
                    math.sin(radians(el))))
        s = R0 * 0.9
        can(b, "steeldk", d * s, d * (s + 0.24), [(0.36, 0), (0.36, 0.24)], sides=8)
        can(b, "red", d * (s + 0.28), d * (s + 1.0), [(0.3, 0), (0.15, 0.72)], sides=8)
        can(b, "ivory", d * (s + 1.0), d * (s + 1.5), [(0.15, 0), (0.02, 0.5)], sides=8)


PIECES = {
    "turret": (turret, 16.0, "BASTION LINE  /  ASTEROID TURRET",
               "9 u asteroid, 12.5 u with the guns (about 4.5 ship lengths of gun head): faceted keep sunk in the "
               "rock, flat twin-gun head turning about the camera axis."),
    "shield-node": (shield_node, 16.0, "BASTION LINE  /  SHIELD-LINK EMITTER NODE",
                    "Three claws round a shield orb at ship height on a 7.5 u asteroid. The beam to the next node "
                    "is a placeholder plane."),
    "cover-slab": (cover_slab, 9.0, "BASTION LINE  /  COVER SLAB",
                   "A floating 5.8 u slab (about 3 ship lengths), a shallow chevron in plan: three bone pylons, two "
                   "armoured panels, no feet."),
    "garrison-dock": (garrison_dock, 18.0, "BASTION LINE  /  GARRISON DOCK",
                      "A 10 u hangar pod clamped to an 11 u asteroid: open launch bay at ship height, chevron roof, "
                      "launch tongue, a parked ship."),
    "terrain-mine": (terrain_mine, 17.0, "BASTION LINE  /  TERRAIN MINE",
                     f"A 5.5 u panelled spike ball with a lit eye. The dashed ring is a placeholder {MINE_RADIUS:g} u "
                     f"damage radius."),
}
SPEC = {
    "turret": dict(ink=0.1, yaw=28, tilt=-48, ortho=15.0, cover=True),
    "shield-node": dict(ink=0.09, yaw=20, tilt=-50, ortho=13.0, cover=True),
    "cover-slab": dict(ink=0.07, yaw=-18, tilt=-55, ortho=8.5, cover=True),
    "garrison-dock": dict(ink=0.1, yaw=-30, tilt=-48, ortho=17.0, cover=True),
    "terrain-mine": dict(ink=0.055, yaw=20, tilt=-40, ortho=7.5, cover=False),
}
NO_COVER = ("Shield beam", "Damage radius")
HIDE_IN_CONCEPT = ("Shield beam",)


def main():
    scene = setup_scene()
    scene.render.film_transparent = True
    mats = materials()
    mats["foot"] = glow("foot", FOOTPRINT)
    for key in ("shield", "beam", "hot"):
        mats[key] = glow(key, GLOW[key])
    facts = {}
    for tag in WANT or list(PIECES):
        _, ortho, title, sub = PIECES[tag]
        spec = SPEC[tag]
        clear_scene()
        b, root, tris = build(tag, scene, mats)
        ref = bpy.data.collections.new("Reference")
        scene.collection.children.link(ref)
        bpy.context.view_layer.update()
        foot = footprint(root, mats) if spec["cover"] else None
        if foot:
            ref.objects.link(foot)
            foot.parent = root
        ring = None
        if tag == "terrain-mine":
            ring = ring_object(MINE_RADIUS, 0.25, mats["ring"])
            ref.objects.link(ring)
            ring.parent = root
        extras = [ob for ob in root.children_recursive if ob.name.startswith(HIDE_IN_CONCEPT)]
        head = bpy.data.objects.get("Turret head")

        def show(top):
            for ob in [foot, ring]:
                if ob:
                    ob.hide_render = not top

        show(False)
        for ob in extras:
            ob.hide_render = True
        aim_sun(SUN_CONCEPT)
        scene.render.resolution_x = scene.render.resolution_y = CONCEPT_RES
        scene.camera.data.ortho_scale = spec["ortho"]
        root.rotation_quaternion = (Quaternion((1, 0, 0), radians(spec["tilt"]))
                                    @ Quaternion((0, 0, 1), radians(spec["yaw"])))
        centre(root)
        render(scene, f"{OUT}/{tag}-concept-view.png")
        for ob in extras:
            ob.hide_render = False

        aim_sun(SUN_SHEET)
        scene.render.resolution_x = scene.render.resolution_y = RES
        scene.camera.data.ortho_scale = ortho
        names = []
        if head:
            for aim in AIMS:
                head.rotation_euler = (0, 0, radians(aim))
                root.rotation_quaternion = Quaternion()
                root.location = (0, 0, 0)
                show(aim == 0)
                render(scene, f"{OUT}/{tag}-aim{aim}.png")
                names.append(f"aim{aim}")
            head.rotation_euler = (0, 0, radians(AIMS[1]))
            views = VIEWS[1:3] + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(2, seed=1832))] + [("tilt", TILT)]
        else:
            views = VIEWS + [(f"tumble{i + 1}", q) for i, q in enumerate(tumbles(3, seed=1832))] + [("tilt", TILT)]
        if QUICK:
            views = [v for v in views if v[0] in ("top", "tilt")]
        for label, q in views:
            root.rotation_quaternion = q
            centre(root)
            show(label == "top")
            render(scene, f"{OUT}/{tag}-{label}.png")
            names.append(label)
        root.rotation_quaternion = Quaternion()
        root.location = (0, 0, 0)
        if head:
            head.rotation_euler = (0, 0, 0)
        show(True)
        size = b.high - b.low
        facts[tag] = {"title": title, "sub": sub, "size_u": [round(v, 1) for v in size],
                      "size_ship_lengths": round(max(size.x, size.y) / SHIP_LEN, 1), "tris": tris,
                      "cover": spec["cover"], "views": names,
                      "parts": [p for p, s in b.parts.items() if s["meshes"]]}
        print(f"PIECE {tag} size={facts[tag]['size_u']} tris={tris}")
        if QUICK:
            continue
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}.blend", copy=True)
        for sz, tilt in ((25, False), (15, True)):
            game_frame(scene, mats, tag, sz, tilt, f"{OUT}/{tag}-game-z{sz}{'-tilt' if tilt else ''}.png")
    if not QUICK:
        old = Path(f"{OUT}/facts.json")
        merged = json.loads(old.read_text()) if old.exists() else {}
        merged.update(facts)
        old.write_text(json.dumps(merged, indent=1), encoding="utf-8")


main()
