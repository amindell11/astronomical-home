"""Bastion props, round 8, step 1: build each prop as a source the station paint tools accept.

The round 6 props with every projected paint replaced by what the recipe wants:
- hull parts are plain palette regions (../bastion-prop-palette.json), each mesh tagged with the station tool's key;
- chevrons, tally marks, stripes and banner paint become thin mark meshes for a livery region mask ("bone", "red");
- patch bolts and the dark tally on a bone fin become mark meshes for the Ink mask ("ink");
- scorches, pocks, scratches, chips, worn edges and dents are dropped; a burnt plate is a dark steel plate.

  blender -b --factory-startup --python painted_build.py -- <work dir> <dir with Vanguard + Asteroid blends> [tag ...]
Writes <work dir>/<tag>/<tag>.blend and <work dir>/outpost-colour.json (the palette in the station tool's terms).
"""
from pathlib import Path

_p8me = Path(__file__).resolve()
_r6_path = _p8me.parents[2] / "bastion-fable-r6-wear" / "scripts" / "bastion_fable_r6.py"
_r6_text = _r6_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r6_path)
exec(compile(_r6_text, str(_r6_path), "exec"), globals())
__file__ = str(_p8me)

PAL = json.loads((_p8me.parents[1] / "bastion-prop-palette.json").read_text())
KEYS = {r["material"]: r["station_key"] for r in PAL["regions"]}
KEYS["slate"] = KEYS["steeldk"]
LIFT, THICK = 0.035, 0.03   # station marks float 0.035 u off the plate and are 0.03 u thick


def note(b, group, shape, data):
    b.__dict__.setdefault("notes", []).append((group, shape, data))


def painted(b, key, quad, thick=0.1, ink=True):
    """A plain plate where round 6 had a painted one, and a note of any livery or ink to draw on it."""
    q = [Vector(p) for p in quad]
    world = [b.stack[-1] @ p for p in q]
    kind, _, mat = key.partition(":")
    plate = None
    if key in ("chev_red", "tally_red"):
        plate = "red"
        note(b, "bone", key[:-4], world)
    elif key == "stripe_red":
        plate = "red"
        note(b, "bone", "stripes", world)
    elif key == "tally_bone":
        note(b, "ink", "tally", world)
    elif kind in ("worna", "wornb", "wornc", "dent"):
        plate = mat
    elif kind == "burnt":
        plate = "steeldk"
    elif kind == "patch":
        plate = mat
        note(b, "ink", "bolts", world)
    elif not (key.startswith(("scorch", "pocks", "scratch")) or kind in ("chip", "chip2")):
        raise ValueError(f"no rule for paint {key}")
    if plate and ink:
        nl = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
        thicken(b, plate, q, [p - nl * thick for p in q], [(0, 1, 2, 3)])


def _fan(cx, cy, radii):
    n = len(radii)
    ring = [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i, r in enumerate(radii)]
    return [[(cx, cy), ring[i], ring[(i + 1) % n]] for i in range(n)]


def _bar(x0, y0, x1, y1, half):
    d = Vector((x1 - x0, y1 - y0)).normalized()
    n = Vector((-d.y, d.x)) * half
    return [(x0 - n.x, y0 - n.y), (x1 - n.x, y1 - n.y), (x1 + n.x, y1 + n.y), (x0 + n.x, y0 + n.y)]


SHAPES = {
    "chev": [[(0.14, 0.11), (0.5, 0.56), (0.5, 0.76), (0.14, 0.31)], [(0.5, 0.56), (0.86, 0.11), (0.86, 0.31), (0.5, 0.76)]],
    "tally": [_bar(u, 0.25, u, 0.75, 0.03) for u in (0.27, 0.42, 0.58, 0.73)] + [_bar(0.15, 0.35, 0.85, 0.65, 0.035)],
    "bolts": _fan(0.14, 0.16, [0.07] * 6) + _fan(0.86, 0.16, [0.07] * 6) + _fan(0.14, 0.84, [0.07] * 6) + _fan(0.86, 0.84, [0.07] * 6),
    "stripes": [_bar(0.0, 0.05 + 0.33 * i, 1.0, 0.25 + 0.33 * i, 0.08) for i in range(3)],
}
# Cloth paint, in (fly, hoist) coordinates of the cloth: polygons to subdivide over its ripples.
CLOTH = {
    "banner_red": ("red", [("bone", [[(0.48, 0.5), (0.747, 0.5), (0.147, 0.86), (0.12, 0.86)],
                                      [(0.48, 0.5), (0.12, 0.14), (0.147, 0.14), (0.747, 0.5)],
                                      [(0.0, 0.0), (0.035, 0.0), (0.035, 1.0), (0.0, 1.0)]]
                             + [_bar(u, 0.1, u, 0.3, 0.012) for u in (0.72, 0.76, 0.8, 0.84)] + [_bar(0.7, 0.14, 0.86, 0.26, 0.012)])]),
    "pennant_red": ("red", [("bone", [[(0.305, 0.0), (0.375, 0.0), (0.475, 1.0), (0.405, 1.0)],
                                       [(0.435, 0.0), (0.505, 0.0), (0.605, 1.0), (0.535, 1.0)]])]),
    "banner_bone": ("ivory", [("red", [[(0.373, 0.5), (0.555, 0.5), (0.145, 0.86), (0.0, 0.86)],
                                       [(0.373, 0.5), (0.0, 0.14), (0.145, 0.14), (0.555, 0.5)],
                                       [(0.7, 0.0), (0.742, 0.0), (0.742, 1.0), (0.7, 1.0)],
                                       [(0.833, 0.0), (0.908, 0.0), (0.908, 1.0), (0.833, 1.0)]])]),
}


def cloth(b, key, length, width, seed=1, amp=0.25, tatter=0.4, ns=16, nt=7, taper=0.12, curl=0.1, waves=6.5):
    """The round 6 cloth as a plain palette region, with its paint noted as marks that follow the ripples."""
    rng = _rnd.Random(seed)
    p1, p2 = rng.random() * 6, rng.random() * 6
    body = 1.0 - tatter
    mat, paints = CLOTH[key]
    if key == "banner_red":
        ns, nt = 28, 12

    def pt(s, t, off):
        x = s * length
        y = (t - 0.5) * width * (1 - taper * s) + curl * width * s * s * math.sin(3 * s + p1)
        z = amp * (0.3 + s) * math.sin(waves * s + 1.4 * t + p1) + 0.45 * amp * s * math.sin(2 * waves * s - 2 * t + p2)
        return Vector((x, y, z + off))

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
    thicken(b, mat, outer, inner, faces)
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
        thicken(b, mat, outer, inner, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(steps)])
    m, cells = b.stack[-1], 8
    for group, polys in paints:
        for a, c, d, e in polys:
            at = lambda f, g: Vector(a).lerp(Vector(c), f).lerp(Vector(e).lerp(Vector(d), f), g)
            for side in (1, -1):
                for i in range(cells):
                    for j in range(cells):
                        corners = [at(i / cells, j / cells), at((i + 1) / cells, j / cells), at((i + 1) / cells, (j + 1) / cells),
                                   at(i / cells, (j + 1) / cells)]
                        near = [m @ pt(u, v, side * (0.03 + LIFT)) for u, v in corners]
                        far = [m @ pt(u, v, side * (0.03 + LIFT + THICK)) for u, v in corners]
                        note(b, group, "raw", (near, far))


def mark_object(name, group, notes, root):
    """One mesh of thin prisms for every note in a set, floating just off the surface."""
    bm = bmesh.new()

    def prism(lower, upper):
        lower, upper = [bm.verts.new(p) for p in lower], [bm.verts.new(p) for p in upper]
        bm.faces.new(upper)
        bm.faces.new(lower[::-1])
        for i in range(len(lower)):
            j = (i + 1) % len(lower)
            bm.faces.new((lower[i], lower[j], upper[j], upper[i]))

    for _, shape, data in notes:
        if shape == "raw":
            prism(*data)
            continue
        bl, br, tr, tl = data
        nrm = (br - bl).cross(tl - bl).normalized()
        at = lambda u, v: bl.lerp(br, u).lerp(tl.lerp(tr, u), v)
        for poly in SHAPES[shape]:
            prism([at(u, v) + nrm * LIFT for u, v in poly], [at(u, v) + nrm * (LIFT + THICK) for u, v in poly])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    root.users_collection[0].objects.link(ob)
    ob.parent = root
    ob["set"] = group
    return ob


def main():
    scene = setup_scene()
    MATS.update(materials())
    for key in ("shield", "beam", "hot", "lamp"):
        MATS[key] = glow(key, GLOW[key])
    work = Path(OUT)
    work.mkdir(parents=True, exist_ok=True)
    tool = {"hull": {r["station_key"]: r["colour"] for r in PAL["regions"]}, "ink": PAL["ink"], "brush": PAL["brush"],
            "hatch": PAL["hatch"]}
    (work / "outpost-colour.json").write_text(json.dumps(tool, indent=1), encoding="utf-8")
    for tag in WANT or list(PIECES):
        clear_scene()
        b, root, tris = build(tag, scene, MATS)
        for ob in root.children_recursive:
            if ob.type != "MESH":
                continue
            mat = ob.data.materials[0].name
            if ob.name.endswith("/ ink"):
                ob["key"] = "ink"
            elif mat in KEYS:
                ob["key"] = KEYS[mat]
            elif mat not in LIGHTS:
                raise ValueError(f"{tag}: {ob.name} uses {mat}, which is not a palette region")
        notes = getattr(b, "notes", [])
        sets = []
        for group in ("ink", "bone", "red"):
            mine = [n for n in notes if n[0] == group]
            if mine:
                mark_object(f"Marks, {group}", group, mine, root)
                sets.append(f"{group}:{len(mine)}")
        (work / tag).mkdir(exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(work / tag / f"{tag}.blend"), copy=True)
        print(f"BUILT {tag} tris={tris} marks={' '.join(sets)}")


main()
