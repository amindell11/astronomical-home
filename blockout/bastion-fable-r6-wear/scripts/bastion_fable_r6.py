"""Bastion props round 6: bold wear, sized to read at game size. Replaces the timid round 5 pass; no shape changes
beyond broken spike tips, a real burn hole in the banner and big patch plates.

- About seven hull plates in ten are worn, dented, burnt black, bare dark steel or a bone spare.
- Big crooked patch plates and large scorches on the slab, generator, conduit and relay.
- Caltrops: one spike in three bare steel, one in three snapped short with a scorched stub.
- Standard: the banner has a hole burnt through it, a stain and a stitched patch.
- In the vignette the eight props are instances of their baked meshes.

Runs on top of ../../bastion-fable-r5b-wear/scripts/bastion_fable_r5b.py (unpublished step between 5 and 6):
  blender -b --factory-startup --python bastion_fable_r6.py -- <out dir> <dir with Vanguard + Asteroid blends> [tag ...] [vignette] [quick]
"""
from pathlib import Path

_r6 = Path(__file__).resolve()
_r5b_path = _r6.parent / "bastion_fable_r5b.py"
_r5b_text = _r5b_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r5b_path)
exec(compile(_r5b_text, str(_r5b_path), "exec"), globals())
__file__ = str(_r6)

WORN["burnt"] = lambda u, v, c: (SOOT, [("#4F1820", _edge(u, v, 6, "tl", 0.05)), (c, _edge(u, v, 6, "tl", -0.02))])
_PICK = {0: "worna", 1: "bare", 2: "burnt", 3: "wornb", 5: "dent", 6: "bone", 8: "wornc"}
BURN = lambda u, v: _blot(u, v, 5, 0.58, 0.3, 0.55)


def facet_mark(b, key, r0, z0, r1, z1, k, su=0.5, sv=0.5, **kw):
    grow = 1.5 if key.startswith(("scorch", "pocks")) else 1.35 if kw.get("plate") else 1.0
    _r5_facet_mark(b, key, r0, z0, r1, z1, k, su=min(0.97, su * grow), sv=min(0.97, sv * grow), **kw)


def cloth(b, key, length, width, seed=1, amp=0.25, tatter=0.4, ns=16, nt=7, taper=0.12, curl=0.1, waves=6.5):
    """As round 4b; the red banner also gets a hole burnt through it where its paint shows the burn."""
    rng = _rnd.Random(seed)
    p1, p2 = rng.random() * 6, rng.random() * 6
    body = 1.0 - tatter
    if key == "banner_red":
        ns, nt = 28, 12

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
            u, v = np.array(body * (i + 0.5) / ns), np.array((j + 0.5) / nt)
            if key == "banner_red" and BURN(u, v) < -0.05:
                continue
            a = i * (nt + 1) + j
            faces.append((a, a + nt + 1, a + nt + 2, a + 1))
    thicken(b, name, outer, inner, faces)
    strips = 7 if key == "banner_red" else nt
    for j in range(strips):
        reach = tatter * (0.35 + 0.65 * rng.random())
        t0, t1, steps = j / strips, (j + 1) / strips, 4
        tm = (t0 + t1) / 2 + 0.3 * (rng.random() - 0.5) / strips
        outer, inner = [], []
        for i in range(steps + 1):
            f = i / steps
            w = (1 - f) ** 0.8
            for t in (tm + (t0 - tm) * w, tm + (t1 - tm) * w):
                outer.append(pt(body + reach * f, t, 0.03))
                inner.append(pt(body + reach * f, t, -0.03))
        thicken(b, name, outer, inner, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(steps)])


def spike4(b, d, length, r):
    """One spike in three is bare steel; one in three is snapped short, its stub scorched."""
    _spike_count[0] += 1
    state = _spike_count[0] % 3
    root, band, tip = ("steel", "steeldk", "ivorydk") if state == 0 else ("red", "ivory", "ivory")
    d = Vector(d).normalized()
    can(b, "steeldk", d * 0.3, d * 0.58, [(r * 1.15, 0), (r * 1.15, 0.28)], sides=4, phase=0.5)
    can(b, root, d * 0.58, d * (0.58 + length * 0.42), [(r, 0), (r * 0.7, length * 0.42)], sides=4, phase=0.5)
    if state == 1:
        can(b, "slate", d * (0.58 + length * 0.42), d * (0.58 + length * 0.56), [(r * 0.72, 0), (r * 0.5, length * 0.08),
                                                                                (r * 0.2, length * 0.14)], sides=4, phase=0.5)
        return
    can(b, band, d * (0.58 + length * 0.42), d * (0.58 + length * 0.56), [(r * 0.72, 0), (r * 0.62, length * 0.14)],
        sides=4, phase=0.5)
    can(b, root, d * (0.58 + length * 0.56), d * (0.58 + length * 0.68), [(r * 0.6, 0), (r * 0.5, length * 0.12)],
        sides=4, phase=0.5)
    can(b, tip, d * (0.58 + length * 0.68), d * (0.58 + length), [(r * 0.5, 0), (0.03, length * 0.32)], sides=4,
        phase=0.5)


_r5b_half_slab, _r5b_generator, _r5b_relay, _r5b_conduit = half_slab, generator, relay, conduit_run


def half_slab(b, rocks=None):
    """Half slab, bold: a big crooked steel plate over the front, a bone one behind, large scorches, chipped blocks."""
    _r5b_half_slab(b)
    b.begin("Armour plates")
    patch(b, "steel", (0.1, -0.7, 0.3), (0.95, 0, 0), (0, 0, 0.62), turn=6)
    patch(b, "ivory", (-0.9, 0.71, 0.1), (-1.2, 0, 0), (0, 0, 0.85), turn=-7)
    b.begin("End blocks")
    _r5_mark(b, "scorch_bone", (2.45, -0.812, -0.3), (0.85, 0, 0), (0, 0, 0.95))


def generator(b, rocks=None):
    """Generator, bold: worn, burnt and bare plates, large scorches, big crooked patches."""
    _r5b_generator(b)
    b.begin("Generator")
    facet_mark(b, "patch:ivory", 1.45, 0.6, 0.72, 1.45, 3, su=0.62, sv=0.6, proud=0.062, turn=-9, plate=True)


def conduit_run(b, rocks=None):
    """Conduit, bold: worn, burnt and bare shells, large scorch, big crooked patches."""
    _r5b_conduit(b)


def relay(b, rocks=None):
    """Relay, bold: scorch and pocks on the armoured arc, three crooked patches, a chipped bone block, a lantern."""
    _r5b_relay(b)
    b.begin("Relay ring")
    with b.push(R("X", 14)):
        r, t = polar(1, 185), polar(1, 275)
        _r5_mark(b, "scorch_red2", polar(1.88, 185, 0.447), r * 0.46, t * 0.6)


for _tag, _fn in (("half-slab", half_slab), ("generator", generator), ("conduit-run", conduit_run), ("relay", relay)):
    PIECES[_tag] = (_fn, PIECES[_tag][1], PIECES[_tag][2], _fn.__doc__)
PIECES["clan-standard"] = PIECES["clan-standard"][:3] + (
    "Standard, bold: a hole burnt through the banner, a stain and a stitched patch in its paint; patches on the spar.",)
PIECES["caltrops"] = PIECES["caltrops"][:3] + (
    "Caltrops, bold: one spike in three bare steel, one in three snapped to a scorched stub; patches on the cores.",)
SPEC["vignette"] = dict(ink=0.08)


def prop_set(tag, scene):
    """Build and bake one prop at the origin, hide it, and return the parts an instance needs."""
    b, root, _ = build(tag, scene, MATS)
    baked, _ = bake(tag, root, scene)
    bpy.context.view_layer.update()
    inv = root.matrix_world.inverted()
    lights = [ob for ob in root.children_recursive
              if ob.type == "MESH" and ob.data.materials and ob.data.materials[0].name in LIGHTS]
    parts = [(ob, Matrix.Identity(4)) for ob in baked] + [(ob, inv @ ob.matrix_world) for ob in lights]
    for ob in root.children_recursive:
        ob.hide_render = True
    return parts


def vignette(scene, path):
    """Concept scene p8. The eight props are instances of their baked meshes and atlases; the round 2 gun buoy,
    dock, tanks and the feed conduit are the unbaked kit."""
    global INK
    clear_scene()
    scene.render.resolution_x, scene.render.resolution_y = 1536, 1024
    scene.camera.data.ortho_scale = 50
    v = Builder(1.0)
    rocks = Rocks()
    spot = lambda x, y, z=0.0, turn=0.0, tip=(0, 0): T(x, y, z) @ R("Z", turn) @ R("X", tip[0]) @ R("Y", tip[1])
    for fn, m in ((turret_float, spot(5, 5, 0, -20, (-8, 6))), (garrison_dock_float, spot(14, -9, -1.0, 160, (6, 8))),
                  (fuel_tanks, spot(20.5, -3.5, -0.5, 60, (20, 10))), (fuel_tanks, spot(21, -14, -1.5, 15, (-15, 25)))):
        with v.push(m):
            fn(v, None)
    conduit(v, "Feed", [(16.2, 13.0, 1.6), (13.0, 10.5, -1.0), (10.5, 8.5, -1.6), (8.3, 6.8, -1.9)])
    for shape, x, y, z, size in (("Asteroid5", -22, -3, -7, 8), ("Asteroid3", 22, 22, -7, 7), ("Asteroid9", 9, -24, -8, 9),
                                 ("Asteroid8", -3, 24, -6, 4), ("Asteroid2", -23, 24, -8, 5), ("Asteroid7", 23, -24, -6, 5)):
        rocks.add(v, shape, (x, y, z), size, (x * 7 % 60, y * 5 % 60, x * y % 180))
    INK = 0.08
    root, _ = v.finish("Vignette", MATS, scene)
    rocks.make(root, MATS, scene)
    INK = STATION_INK
    root.rotation_mode = "QUATERNION"
    bind_paints(v, root)

    placed = {"generator": [spot(18, 14, 2.0, 30, (12, -10))],
              "half-slab": [spot(2, -14, 0.5, 18, (-30, 8)), spot(-6, 8, -0.5, -25, (-20, -12))],
              "relay": [spot(7, 19, 1.0, 10, (-35, 10))], "clan-standard": [spot(-21, 12, 1.0, -10, (-40, -8))],
              "buoy-a": [spot(x - 1.4, y + 2.4, 0.4 * i, 40 * i, (-20, 12)) for i, (x, y) in enumerate(((-19, -13), (-12.5, -9), (-6, -5)))],
              "buoy-b": [spot(x + 1.4, y - 2.4, -0.3 * i, 70 * i, (-25, -10)) for i, (x, y) in enumerate(((-19, -13), (-12.5, -9), (-6, -5)))],
              "caltrops": [T(-12, 18, 0.5) @ R("Z", 30) @ R("X", -20), T(-6, -21, -0.5) @ R("Z", 200) @ R("X", 25) @ Matrix.Scale(0.9, 4)]}
    for tag, spots in placed.items():
        parts = prop_set(tag, scene)
        for m in spots:
            holder = bpy.data.objects.new(f"{tag} placed", None)
            scene.collection.objects.link(holder)
            holder.parent = root
            holder.matrix_basis = m
            for ob, rel in parts:
                c = ob.copy()
                scene.collection.objects.link(c)
                c.parent = holder
                c.matrix_basis = rel
                c.hide_render = False
    sh = ship(scene, (0.8, -12.2, 1.2), heading=-70)
    sh.parent = root
    root.rotation_quaternion = Quaternion((1, 0, 0), radians(-50))
    aim_sun(SUN_CONCEPT)
    render(scene, path)

main()
