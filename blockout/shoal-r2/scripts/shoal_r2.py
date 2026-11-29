"""Shoal wreck field, massing round 2: wrecks that read as torn ship parts rather than boxes.

The hull is a shell of plates (sides converging to a bow-ish taper, keel, deck plates) round a dark interior, so a
missing deck plate shows ribs from above. Real cuts are made with a bisect after the build: the hull's diagonal
end and the engine's cracked bell. Runs on top of shoal_r1.py.

Run: blender -b --factory-startup --python shoal_r2.py -- <outdir> <src dir with .blend copies> [tag ...]
"""
from pathlib import Path

_s1 = (Path(__file__).resolve().parent / "shoal_r1.py").read_text(encoding="utf-8").rsplit("\nmain()", 1)[0]
exec(compile(_s1, "shoal_r1.py", "exec"), globals())

CUTS = []          # (part, world point, world normal): keep the side the normal points away from
_build_piece = build_piece


def cut(b, part, point, normal):
    m = b.stack[-1]
    CUTS.append((part, m @ Vector(point), (m.to_3x3() @ Vector(normal)).normalized()))


def build_piece(tag, scene, mats, extra=None):
    CUTS.clear()
    b, root, tris = _build_piece(tag, scene, mats, extra)
    bpy.context.view_layer.update()
    done = set()
    for part, co, no in CUTS:
        pivot = bpy.data.objects[part]
        inv = pivot.matrix_world.inverted()
        lco, lno = inv @ co, (inv.to_3x3() @ no).normalized()
        for ob in pivot.children:
            if ob.type != "MESH" or (ob.data.name, part) in done:
                continue
            done.add((ob.data.name, part))
            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=lco, plane_no=lno,
                                   clear_outer=True)
            bm.to_mesh(ob.data)
            bm.free()
    return b, root, tris


def teeth(b, p0, p1, outward, n, seed, mat="bone", depth=(0.3, 0.9)):
    """Jagged torn-plate teeth along an edge from p0 to p1, pointing `outward` in the plane."""
    rng = _random.Random(seed)
    p0, p1, out = Vector(p0), Vector(p1), Vector(outward).normalized()
    for k in range(n):
        t = (k + rng.uniform(0.2, 0.8)) / n
        base = p0.lerp(p1, t)
        d = rng.uniform(*depth)
        b.prism(mat, base - out * 0.25, base + out * d, rng.uniform(0.5, 1.0), 0.2, 0.04, up=(0, 0, 1), taper=0.15,
                tlen=d * 0.8)


def hull_r2(b, x0=-7.5, x1=6.5, seed=40):
    """14 u hull: sides converge toward the bow end, keel underneath, deck plates with a punched hole."""
    b.begin("Hull section")
    wa, wb, H = 3.1, 1.8, 4.2           # half-widths aft and fore, side height

    def half(x):
        return wa + (wb - wa) * (x - x0) / (x1 - x0)

    for s in (1, -1):
        b.prism("bone", (x0, s * wa, 0), (x1, s * wb, 0), 0.6, H, 0.15)
    b.prism("slate", (x0 + 0.2, 0, 0.1), (x1 - 0.2, 0, 0.1), 2.6, H - 0.6, 0.4)
    b.prism("canvas", (x0, 0, -H / 2 - 0.1), (x1, 0, -H / 2 + 0.2), 2 * wa - 0.8, 0.9, 0.3, taper=0.75, tlen=2.0)
    b.prism("slate", (x0 + 1.0, 0, -H / 2 - 0.8), (x1 - 0.8, 0, -H / 2 - 0.4), 0.7, 0.9, 0.15, taper=0.5, tlen=2.0)
    hole = (-2.2, 1.6)
    edges = [x0, -4.6, hole[0], hole[1], 4.2, x1]
    for i in range(len(edges) - 1):
        a, c = edges[i], edges[i + 1]
        if (a, c) == hole:
            continue
        w = 2 * min(half(a), half(c)) - 0.3
        xbar(b, "bone" if i % 2 else "canvas", a + 0.08, c - 0.08, 0, H / 2 - 0.05, w, 0.3, 0.08)
    for x in (-1.6, -0.3, 1.0):
        with b.push(T(x, 0, 0) @ R("Y", 90)):
            b.arc("canvas", 1.7, -15, 195, 0.4, 0.45, 0.08, taper=1.0, step=15)
    teeth(b, (hole[0], -half(hole[0]) + 0.3, H / 2), (hole[0], half(hole[0]) - 0.3, H / 2), (1, 0, 0), 4, seed)
    teeth(b, (hole[1], -half(hole[1]) + 0.3, H / 2), (hole[1], half(hole[1]) - 0.3, H / 2), (-1, 0, 0), 4, seed + 1,
          mat="canvas")
    b.begin("Peeling plate", frame=T(2.6, half(2.6), H / 2), parent="Hull section")
    b.prism("blue", (0.9, half(0.9) + 0.1, H / 2 + 0.05), (3.6, half(3.6) + 1.6, H / 2 + 1.3), 2.2, 0.2, 0.06,
            up=(0, -0.5, 1), taper=0.6, tlen=0.6)
    b.begin("Hull section")
    for s, (a, c) in ((1, (x0 + 0.6, -3.2)), (-1, (-1.0, 3.4))):
        b.prism("canvas", (a, s * (half(a) + 0.25), -0.2), (c, s * (half(c) + 0.25), -0.2), 0.3, 2.6, 0.08)
    for s in (1, -1):
        teeth(b, (x0 + 1.0, s * half(x0 + 1.0), H / 2), (x1 - 1.0, s * half(x1 - 1.0), H / 2), (0, s, 0), 5,
              seed + 3 + s, mat="bone", depth=(0.2, 0.6))
    for a, c in ((x0 + 0.6, -4.8), (2.0, 3.8)):
        xbar(b, "ochre", a, c, -half(a) + 0.7, H / 2 + 0.12, 0.3, 0.12, 0.03)
    xbar(b, "blue", -6.6, -5.0, 0.6, H / 2 + 0.12, 1.6, 0.1, 0.03)
    box(b, "canvas", (-6.0, -0.6, H / 2 + 0.6), (2.0, 1.9, 0.9), 0.35)
    b.prism("slate", (-5.0, -0.6, H / 2 + 0.6), (-4.0, -0.4, H / 2 + 0.9), 0.4, 0.4, 0.08, taper=0.5, tlen=0.3)
    # The fore end is sliced on a diagonal; torn plating stands along the cut line.
    cx, ang = x1 - 1.6, 38.0
    nrm = (math.cos(radians(ang)), math.sin(radians(ang)), 0)
    cut(b, "Hull section", (cx, 0, 0), nrm)
    b.begin("Torn edge")
    tang = Vector((-nrm[1], nrm[0], 0))
    rng = _random.Random(seed + 9)
    for k in range(7):
        t = -2.6 + k * 0.85
        p = Vector((cx, 0, 0)) + tang * t
        z = rng.uniform(-1.6, 1.8)
        reach = rng.uniform(0.3, 1.2)
        b.prism(("bone", "canvas", "blue")[k % 3], p + Vector(nrm) * -0.3 + Vector((0, 0, z)),
                p + Vector(nrm) * reach + Vector((0, 0, z)), 0.9, 0.25, 0.05, taper=0.4, tlen=reach * 0.6)
    # The aft end is a square cut with bare ribs standing past it.
    b.begin("Bare ribs", frame=T(x0, 0, 0))
    ragged_end(b, x0, 2 * wa, H, -1, seed=seed + 5)
    for i, step in enumerate((0.9, 2.1)):
        with b.push(T(x0 - step, 0, 0) @ R("Y", 90)):
            b.arc("canvas", 2.6 - 0.2 * i, -40 + 30 * i, 220 - 50 * i, 0.45, 0.5, 0.08, taper=0.7, step=15)
    b.prism("slate", (x0 + 0.2, 0, -H / 2 - 0.5), (x0 - 2.6, 0, -H / 2 - 0.3), 0.7, 0.8, 0.12, taper=0.5, tlen=0.6)


def hull_rammed_r2(b, rocks):
    """Primary: the diagonal end driven into an asteroid, the aft ribs facing out."""
    rocks.add(b, "Asteroid5", (8.6, 0.8, -0.3), 9.0, (-10, 20, 140))
    with b.push(R("Z", 8) @ R("Y", 6)):
        hull_r2(b)


def hull_free_r2(b, rocks):
    hull_r2(b, seed=60)


def engine_r2(b, rocks):
    """Torn off: a ragged mounting face, torn stubs, a dangling conduit, and one bell cracked open."""
    b.begin("Engine block")
    box(b, "bone", (0.6, 0, 0), (5.0, 4.4, 3.0), 0.7)
    for s in (1, -1):
        xbar(b, "canvas", -1.6, 2.4, s * 2.32, 0, 0.28, 2.0, 0.08)
    xbar(b, "ochre", -1.4, 0.4, 1.2, 1.56, 0.4, 0.14, 0.04)
    xbar(b, "blue", 0.2, 2.2, -1.0, 1.56, 1.6, 0.14, 0.04)
    box(b, "slate", (3.05, 0, 0), (0.25, 3.6, 2.3), 0.4)
    ragged_end(b, 3.1, 4.4, 3.0, 1, seed=71)
    teeth(b, (3.0, -2.2, 1.5), (3.0, 2.2, 1.5), (1, 0, 0), 5, 72, depth=(0.4, 1.1))
    for y, z, length in ((1.3, 0.6, 1.4), (-1.2, 0.5, 0.7), (0.1, -0.8, 1.9)):
        b.prism("slate", (3.0, y, z), (3.0 + length, y, z), 0.6, 0.6, 0.12)
        b.prism("canvas", (3.0 + length - 0.1, y, z), (3.0 + length + 0.35, y + 0.15, z), 0.9, 0.25, 0.05,
                taper=0.5, tlen=0.2)
    b.begin("Dangling conduit")
    pts = [Vector((3.1, -0.6, 0.2)), Vector((4.2, -1.2, -0.1)), Vector((5.0, -2.3, -0.4)), Vector((5.2, -3.5, -0.3)),
           Vector((4.7, -4.4, -0.1))]
    for p0, p1 in zip(pts, pts[1:]):
        b.prism("slate", p0, p1, 0.32, 0.32, 0.06)
    box(b, "canvas", tuple(pts[-1]), (0.55, 0.55, 0.55), 0.12)
    b.begin("Bell A", frame=T(-1.9, 1.15, 0))
    with b.push(T(-1.9, 1.15, 0) @ R("Y", -90)):
        b.lathe("slate", [(0.6, 0), (0.85, 0.6), (1.2, 1.6), (1.25, 1.85)], sides=10)
        b.lathe("canvas", [(1.32, 1.55), (1.32, 1.85)], sides=10)
    b.begin("Bell B, cracked", frame=T(-1.9, -1.15, 0))
    with b.push(T(-1.9, -1.15, 0) @ R("Y", -90)):
        b.lathe("slate", [(0.6, 0), (0.85, 0.6), (1.2, 1.6), (1.25, 1.85)], sides=10)
        b.lathe("canvas", [(1.32, 1.55), (1.32, 1.85)], sides=10)
    cut(b, "Bell B, cracked", (-3.0, -1.6, 0.3), (-0.55, -0.75, 0.35))
    b.begin("Bell shard")
    b.prism("slate", (-4.4, -3.0, -0.2), (-3.6, -3.6, -0.3), 0.9, 0.18, 0.04, taper=0.4, tlen=0.4)


def pod_r2(b, rocks):
    """The lit work pod, a thick cable, and a lit anchor point at the harpoon in a free hull section's deck."""
    hull_r2(b, seed=80)
    b.begin("Salvage pod", frame=T(3.0, -8.0, 0.8))
    with b.push(T(3.0, -8.0, 0.8)):
        with b.push(R("Z", 25) @ R("Y", 90)):
            b.lathe("brick", [(0.45, -1.9), (1.05, -1.3), (1.05, 1.2), (0.55, 1.9)], sides=8)
            b.lathe("ochre", [(1.12, -0.3), (1.12, 0.3)], sides=8)
        box(b, "win", (0.8, -0.65, 0.65), (1.0, 0.04, 0.22), 0.01)
        box(b, "win", (-0.4, -1.0, 0.45), (0.5, 0.04, 0.22), 0.01)
        b.prism("slate", (1.4, 0.7, 0.2), (2.9, 1.9, 0.0), 0.2, 0.2, 0.04)
        box(b, "svc", (3.0, 2.0, 0.0), (0.3, 0.3, 0.3), 0.08)
        for k in range(6):
            a = radians(k * 60 + 15)
            box(b, "win", (3.0 + 0.6 * math.cos(a), 2.0 + 0.6 * math.sin(a), 0.2 * (k % 2)), (0.12, 0.12, 0.12), 0.03)
    b.begin("Harpoon cable")
    pts = [Vector((2.0, -6.9, 0.6)), Vector((1.7, -5.4, 1.8)), Vector((1.2, -4.0, 2.4)), Vector((0.8, -2.3, 2.45))]
    for p0, p1 in zip(pts, pts[1:]):
        b.prism("slate", p0, p1, 0.3, 0.3, 0.06)
    b.prism("ochre", (0.8, -2.3, 2.45), (0.6, -1.2, 2.1), 0.45, 0.45, 0.08, taper=0.2, tlen=0.8)
    box(b, "slate", (0.8, -2.3, 2.45), (0.8, 0.8, 0.35), 0.12)
    box(b, "win", (0.8, -2.3, 2.7), (0.45, 0.45, 0.15), 0.05)


PIECES = {
    "hull-rammed": (hull_rammed_r2, 24.0, "SHOAL WRECK  /  HULL SECTION RAMMED INTO AN ASTEROID (PRIMARY)",
                    "A 14 u hull slice (7 ship lengths), diagonal end driven into a 9 u asteroid. Keel, tapered plan, "
                    "a punched deck with ribs showing, a peeling plate, bare ribs aft. Dark."),
    "hull-free": (hull_free_r2, 20.0, "SHOAL WRECK  /  HULL SECTION, FREE (SECONDARY)",
                  "The same 14 u slice drifting free: diagonal cut fore, bare ribs aft."),
    "engine-block": (engine_r2, 13.0, "SHOAL WRECK  /  ENGINE BLOCK, TORN OFF",
                     "8 u twin-bell engine (4 ship lengths): ragged mounting face, torn stubs, a dangling conduit, "
                     "one bell cracked open. Dark."),
    "pod-harpoon": (pod_r2, 24.0, "SHOAL WRECK  /  SALVAGE POD HARPOONED INTO A HULL SECTION",
                    "A 4 u lit work pod with a cutting light, a thick cable, and a lit anchor where the harpoon bites."),
}

NO_COVER = ("Salvage pod", "Harpoon cable", "Dangling conduit")

main()
