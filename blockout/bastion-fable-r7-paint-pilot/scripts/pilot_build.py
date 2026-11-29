"""Paint pilot, step 1: build the generator pod as a source the station paint tools accept.

The round 6 generator, with every projected paint replaced by what the station recipe wants:
- hull plates are plain palette regions, each mesh tagged with a hull `key` (see KEYS);
- chevrons and tally marks become thin mark meshes in the set "region" (livery, baked to a region mask);
- patch bolts become the set "clean"; scorches, pocks and worn plate edges the set "worn" (baked into Ink).

  blender -b --factory-startup --python pilot_build.py -- <out dir> <dir with Vanguard + Asteroid blends>
Writes <out dir>/generator.blend. Then run station_uv on it, pilot_variants.py, station_paint, pilot_render.py.
"""
from pathlib import Path

_pilot = Path(__file__).resolve()
_r6_path = _pilot.parents[2] / "bastion-fable-r6-wear" / "scripts" / "bastion_fable_r6.py"
_r6_text = _r6_path.read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
__file__ = str(_r6_path)
exec(compile(_r6_text, str(_r6_path), "exec"), globals())
__file__ = str(_pilot)

# The station tools know six hull keys. For the pilot each stands for one of the prop's colours.
KEYS = {"red": "bone", "oxblood": "canvas", "ivory": "ochre", "ivorydk": "blue", "steeldk": "slate", "slate": "slate",
        "steel": "brick"}
LIFT, THICK = 0.035, 0.03   # station marks float 0.035 u off the plate and are 0.03 u thick


def painted(b, key, quad, thick=0.1, ink=True):
    """A plain plate where round 6 had a painted one, and a note of what to draw on it as a mark."""
    q = [Vector(p) for p in quad]
    world = [b.stack[-1] @ p for p in q]
    notes = b.__dict__.setdefault("notes", [])
    kind, _, mat = key.partition(":")
    plate = None
    if key in ("chev_red", "tally_red"):
        plate, note = "red", ("region", key[:-4])
    elif kind in ("worna", "wornb", "wornc"):
        plate, note = mat, ("worn", "edge")
    elif kind == "burnt":
        plate, note = mat, ("worn", "scorch")
    elif kind == "dent":
        plate, note = mat, None
    elif kind == "patch":
        plate, note = mat, ("clean", "bolts")
    elif key.startswith("scorch"):
        note = ("worn", "scorch")
    elif key.startswith("pocks") or kind in ("chip", "chip2"):
        note = ("worn", "pocks")
    elif key.startswith("scratch"):
        note = ("worn", "scratch")
    else:
        raise ValueError(f"no mark rule for paint {key}")
    if plate:
        nl = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
        thicken(b, plate, q, [p - nl * thick for p in q], [(0, 1, 2, 3)])
    if note:
        notes.append((*note, world))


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
    "scorch": _fan(0.5, 0.5, [0.4, 0.24, 0.36, 0.2, 0.42, 0.25, 0.34, 0.22, 0.38, 0.2]),
    "pocks": _fan(0.3, 0.62, [0.085] * 8) + _fan(0.62, 0.38, [0.11] * 8) + _fan(0.7, 0.72, [0.06] * 8),
    "scratch": [_bar(0.2, 0.2, 0.7, 0.55, 0.014), _bar(0.1, 0.4, 0.9, 0.9, 0.014), _bar(0.45, 0.2, 0.8, 0.42, 0.014)],
    "bolts": _fan(0.14, 0.16, [0.07] * 6) + _fan(0.86, 0.16, [0.07] * 6) + _fan(0.14, 0.84, [0.07] * 6) + _fan(0.86, 0.84, [0.07] * 6),
    "edge": [[(a, 0.0), (c, 0.0), (c, hc), (a, ha)] for (a, ha), (c, hc) in zip(
        ((0, 0.14), (0.14, 0.28), (0.3, 0.1), (0.46, 0.26), (0.62, 0.08), (0.8, 0.22)),
        ((0.14, 0.28), (0.3, 0.1), (0.46, 0.26), (0.62, 0.08), (0.8, 0.22), (1.0, 0.1)))],
}


def mark_object(name, group, notes, root):
    """One mesh of thin prisms for every note in a set, floating just off the plates."""
    bm = bmesh.new()
    for _, shape, quad in notes:
        bl, br, tr, tl = quad
        nrm = (br - bl).cross(tl - bl).normalized()
        at = lambda u, v: bl.lerp(br, u).lerp(tl.lerp(tr, u), v)
        for poly in SHAPES[shape]:
            lower = [bm.verts.new(at(u, v) + nrm * LIFT) for u, v in poly]
            upper = [bm.verts.new(at(u, v) + nrm * (LIFT + THICK)) for u, v in poly]
            bm.faces.new(upper)
            bm.faces.new(lower[::-1])
            for i in range(len(poly)):
                j = (i + 1) % len(poly)
                bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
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
    b, root, tris = build("generator", scene, MATS)
    notes = getattr(b, "notes", [])
    for ob in root.children_recursive:
        if ob.type != "MESH":
            continue
        mat = ob.data.materials[0].name
        if ob.name.endswith("/ ink"):
            ob["key"] = "ink"
        elif mat in KEYS:
            ob["key"] = KEYS[mat]
    for group in ("region", "clean", "worn"):
        mine = [n for n in notes if n[0] == group]
        print(f"MARKS {group}: {len(mine)}  ({sorted({n[1] for n in mine})})")
        mark_object(f"Marks, {group}", group, mine, root)
    Path(OUT).mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/generator.blend")
    print(f"PILOT tris={tris}")


main()
